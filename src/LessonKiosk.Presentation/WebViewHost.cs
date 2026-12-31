using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using LessonKiosk.Core;
using LessonKiosk.Core.Models;
using LessonKiosk.Core.Services;
using LessonKiosk.Enforcement;
using LessonKiosk.Presentation.WebBridge;

namespace LessonKiosk.Presentation;

/// <summary>
/// מארח ומנהל את פקד ה-WebView2, שולט בניווט בין Kiosk ל-Admin,
/// חוסם תפריטי הקשר ומקשר בין אירועי C# ל-JS.
/// </summary>
public class WebViewHost : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly WebView2 _webView;
    private readonly WebMessageRouter _router;
    private readonly AdminExitGate _adminExitGate;
    private readonly IUsbWatcherService _usbWatcher;
    private readonly IFileCopyService _copyService;
    private readonly ILogService? _logService;
    private readonly IFolderTreeService? _folderTreeService;
    private readonly IPriEtzChaimService? _priEtzChaimService;
    private readonly string _uiRootPath;
    private readonly string _pendingDirectory;

    private bool _isInitialized;
    private bool _isDisposed;

    // Whitelist of allowed URL prefixes (set after CoreWebView2 init)
    private string _allowedKioskUrl = string.Empty;
    private string _allowedAdminUrl = string.Empty;

    // One-shot token: set to true only by NavigateToAdmin() just before calling Navigate().
    // OnNavigationStarting consumes it immediately, so any swipe/history navigation
    // to the admin URL that was NOT initiated by our code will be blocked.
    private volatile bool _adminNavigationAuthorized;

    private readonly Action? _onEmergencyExit;
    private readonly Action? _onDevToggleDrives;
    private readonly Action? _onFatalProcessExit;

    public WebViewHost(
        WebView2 webView,
        WebMessageRouter router,
        AdminExitGate adminExitGate,
        IUsbWatcherService usbWatcher,
        IFileCopyService copyService,
        string? uiRootPath = null,
        ILogService? logService = null,
        IFolderTreeService? folderTreeService = null,
        string? pendingDirectory = null,
        Action? onEmergencyExit = null,
        Action? onDevToggleDrives = null,
        Action? onFatalProcessExit = null,
        IPriEtzChaimService? priEtzChaimService = null)
    {
        _webView = webView ?? throw new ArgumentNullException(nameof(webView));
        _router = router ?? throw new ArgumentNullException(nameof(router));
        _adminExitGate = adminExitGate ?? throw new ArgumentNullException(nameof(adminExitGate));
        _usbWatcher = usbWatcher ?? throw new ArgumentNullException(nameof(usbWatcher));
        _copyService = copyService ?? throw new ArgumentNullException(nameof(copyService));
        _logService = logService;
        _folderTreeService = folderTreeService;
        _priEtzChaimService = priEtzChaimService;
        _onEmergencyExit = onEmergencyExit;
        _onDevToggleDrives = onDevToggleDrives;
        _onFatalProcessExit = onFatalProcessExit;

        _uiRootPath = uiRootPath ?? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ui");
        _pendingDirectory = pendingDirectory ?? AppDataPaths.GetDefaultPendingDirectory();
    }

    /// <summary>
    /// מאתחל את ה-CoreWebView2, מכבה תפריטי הקשר ומנווט למסך הפתיחה של הקיוסק.
    /// </summary>
    public async Task InitializeAsync()
    {
        if (_isInitialized)
            return;

        // אתחול סביבת WebView2 עם תיקיית נתונים מקומית תחת AppData
        string userDataFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LessonKiosk", "WebView2Data");

        // ארגומנטים מותאמים לטעינה מיידית ללא תקיעות רשת / Telemetry / GPU Watchdog
        string[] cmdArgs = Environment.GetCommandLineArgs();
        bool disableGpu = cmdArgs.Any(a => a.Equals("--disable-gpu", StringComparison.OrdinalIgnoreCase));

        var browserArgs = new List<string>
        {
            "--disable-features=msSmartScreenProtection,msEdgeVariations,msAppSuspension",
            "--disable-backgrounding-occluded-windows",
            "--disable-renderer-backgrounding",
            "--disable-http-cache",
            "--disable-component-update"
        };

        if (disableGpu)
        {
            browserArgs.Add("--disable-gpu");
            browserArgs.Add("--disable-gpu-compositing");
        }

        var options = new CoreWebView2EnvironmentOptions
        {
            AdditionalBrowserArguments = string.Join(" ", browserArgs)
        };

        var environment = await CoreWebView2Environment.CreateAsync(userDataFolder: userDataFolder, options: options);
        await _webView.EnsureCoreWebView2Async(environment);

        // כיבוי מוחלט של תפריט ההקשר המובנה (קליק ימני) של הדפדפן (סעיף 3 באפיון)
        bool isDevMode = cmdArgs.Any(a => a.Equals("--dev", StringComparison.OrdinalIgnoreCase) || a.Equals("--windowed", StringComparison.OrdinalIgnoreCase))
#if DEBUG
            || true
#endif
            ;
        _webView.CoreWebView2.Settings.AreDevToolsEnabled = isDevMode;
        _webView.CoreWebView2.Settings.IsStatusBarEnabled = false;
        _webView.CoreWebView2.Settings.AreDefaultScriptDialogsEnabled = true;
        _webView.CoreWebView2.Settings.IsGeneralAutofillEnabled = false;
        _webView.CoreWebView2.Settings.IsPasswordAutosaveEnabled = false;

        try
        {
            if (_webView.CoreWebView2.Profile != null)
            {
                _webView.CoreWebView2.Profile.IsGeneralAutofillEnabled = false;
                _webView.CoreWebView2.Profile.IsPasswordAutosaveEnabled = false;
                await _webView.CoreWebView2.Profile.ClearBrowsingDataAsync(
                    CoreWebView2BrowsingDataKinds.DiskCache | CoreWebView2BrowsingDataKinds.CacheStorage);
            }
        }
        catch
        {
            // Ignore if profile settings not available in specific runtime version
        }

        // ========== SECURITY: Navigation Lockdown ==========
        // (1) Disable Alt+Left / Backspace / browser keyboard shortcuts that allow history navigation
        _webView.CoreWebView2.Settings.AreBrowserAcceleratorKeysEnabled = false;

        // (2) Disable two-finger touchpad swipe-to-navigate gesture (the reported exploit vector)
        _webView.CoreWebView2.Settings.IsSwipeNavigationEnabled = false;

        // (3) Pre-compute the allowed URL prefixes for whitelist enforcement
        _allowedKioskUrl = "https://ui.kiosk/kiosk/index.html";
        _allowedAdminUrl = "https://ui.kiosk/admin/index.html";

        // (4) Intercept every navigation — cancel anything not on the whitelist,
        //     and block unauthorized navigation to admin (e.g. swipe-back after admin session)
        _webView.CoreWebView2.NavigationStarting += OnNavigationStarting;

        // (5) After each navigation push a new history entry so there is nothing to go "back" to
        _webView.CoreWebView2.NavigationCompleted += OnNavigationCompleted;

        // (6) האזנה לקיצורי מקשים ברמת פקד ה-WPF
        _webView.KeyDown += OnWebViewKeyDown;
        // ===================================================

        // רישום לקבלת הודעות מ-JS (window.chrome.webview.postMessage)
        _webView.CoreWebView2.WebMessageReceived += OnWebMessageReceived;

        // רישום ללכידת קריסות תהליך במנוע ה-Chromium/WebView2
        _webView.CoreWebView2.ProcessFailed += OnProcessFailed;

        // חיבור אירועי מערכת לדחיפה (Push) ל-JS
        AttachSystemEvents();

        // מיפוי Virtual Host עבור ממשק המשתמש (חובה עבור ES Modules ב-Vite)
        try
        {
            if (Directory.Exists(_uiRootPath))
            {
                _webView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                    "ui.kiosk",
                    _uiRootPath,
                    CoreWebView2HostResourceAccessKind.Allow);
            }
        }
        catch (Exception ex)
        {
            _ = _logService?.WriteLogAsync(new LogEntry
            {
                Category = LogCategory.System,
                Severity = LogSeverity.Warning,
                Action = "SetVirtualHostFailed",
                Message = $"שגיאה במיפוי Virtual Host עבור ממשק משתמש: {ex.Message}"
            });
        }

        // מיפוי Virtual Host עבור הזרמת קובצי שמע מתיקיית ה-Pending ב-Admin
        try
        {
            if (!Directory.Exists(_pendingDirectory))
            {
                Directory.CreateDirectory(_pendingDirectory);
            }
            _webView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                "media.kiosk",
                _pendingDirectory,
                CoreWebView2HostResourceAccessKind.Allow);
        }
        catch (Exception ex)
        {
            _ = _logService?.WriteLogAsync(new LogEntry
            {
                Category = LogCategory.System,
                Severity = LogSeverity.Warning,
                Action = "SetVirtualHostFailed",
                Message = $"שגיאה במיפוי Virtual Host עבור קובצי מדיה: {ex.Message}"
            });
        }

        _isInitialized = true;

        // ניווט ברירת מחדל למסך הקיוסק הראשי
        NavigateToKiosk();
    }

    /// <summary>
    /// מנווט למסך הקיוסק (ui/kiosk/index.html).
    /// </summary>
    public void NavigateToKiosk()
    {
        string kioskPath = Path.Combine(_uiRootPath, "kiosk", "index.html");
        Action nav = () =>
        {
            if (_isDisposed) return;
            try
            {
                if (File.Exists(kioskPath))
                {
                    _webView.CoreWebView2?.Navigate(_allowedKioskUrl);
                }
                else
                {
                    // דף חלופי במידה ונכסי ה-Web טרם הועתקו
                    string fallbackHtml = "<html><body style='background:#0F172A;color:white;font-family:sans-serif;text-align:center;padding:50px;'><h1>עמדת שיעורים - שמעתא</h1><p>טוען ממשק משתמש...</p></body></html>";
                    _webView.CoreWebView2?.NavigateToString(fallbackHtml);
                }
            }
            catch
            {
                // התעלמות אם הפקד נסגר
            }
        };

        if (_webView.Dispatcher.CheckAccess())
        {
            nav();
        }
        else
        {
            _webView.Dispatcher.BeginInvoke(nav);
        }
    }

    /// <summary>
    /// מנווט למסך הניהול (ui/admin/index.html) - באותו תהליך!
    /// </summary>
    public void NavigateToAdmin()
    {
        string adminPath = Path.Combine(_uiRootPath, "admin", "index.html");
        Action nav = () =>
        {
            if (_isDisposed) return;
            try
            {
                if (File.Exists(adminPath))
                {
                    // Authorize this specific programmatic navigation before calling Navigate().
                    // OnNavigationStarting will consume the token and reset it to false.
                    _adminNavigationAuthorized = true;
                    _webView.CoreWebView2?.Navigate(_allowedAdminUrl);
                }
            }
            catch
            {
                _adminNavigationAuthorized = false; // reset on error
                // התעלמות אם הפקד נסגר
            }
        };

        if (_webView.Dispatcher.CheckAccess())
        {
            nav();
        }
        else
        {
            _webView.Dispatcher.BeginInvoke(nav);
        }
    }

    /// <summary>
    /// שולח אירוע יזום מ-C# ל-JS בפורמט { event: string, data: any }.
    /// </summary>
    public void PostEventToWeb(string eventName, object? data = null)
    {
        if (!_isInitialized || _isDisposed)
            return;

        var message = new
        {
            @event = eventName,
            data
        };

        string json = JsonSerializer.Serialize(message, JsonOptions);

        try
        {
            if (_webView.Dispatcher.HasShutdownStarted || _webView.Dispatcher.HasShutdownFinished)
                return;

            if (_webView.Dispatcher.CheckAccess())
            {
                try
                {
                    _webView.CoreWebView2?.PostWebMessageAsJson(json);
                }
                catch
                {
                    // התעלמות אם הפקד נסגר
                }
            }
            else
            {
                _webView.Dispatcher.BeginInvoke(() =>
                {
                    try
                    {
                        if (!_isDisposed)
                        {
                            _webView.CoreWebView2?.PostWebMessageAsJson(json);
                        }
                    }
                    catch
                    {
                        // התעלמות אם הפקד נסגר
                    }
                });
            }
        }
        catch
        {
            // התעלמות אם ה-Dispatcher אינו זמין
        }
    }

    public enum NavigationTarget
    {
        Blocked,
        Internal,
        Kiosk,
        Admin
    }

    /// <summary>
    /// Whitelist classification: verifies if a URL is permitted under kiosk security policy.
    /// Only allows internal schemes (about:, data:) and HTTPS requests directly to ui.kiosk
    /// under designated kiosk or admin routes. Blocks arbitrary external domains.
    /// </summary>
    public static NavigationTarget ClassifyNavigation(string? uriString)
    {
        if (string.IsNullOrWhiteSpace(uriString))
            return NavigationTarget.Blocked;

        if (!Uri.TryCreate(uriString, UriKind.Absolute, out Uri? uri))
            return NavigationTarget.Blocked;

        // Allow internal schemes (about:blank, data:...)
        if (uri.Scheme.Equals("about", StringComparison.OrdinalIgnoreCase) ||
            uri.Scheme.Equals("data", StringComparison.OrdinalIgnoreCase))
        {
            return NavigationTarget.Internal;
        }

        // Only HTTPS requests directly to the virtual host "ui.kiosk" are permissible
        if (!uri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase) ||
            !uri.Host.Equals("ui.kiosk", StringComparison.OrdinalIgnoreCase))
        {
            return NavigationTarget.Blocked;
        }

        string path = uri.AbsolutePath;
        if (path.Equals("/kiosk", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/kiosk/", StringComparison.OrdinalIgnoreCase) ||
            path.Equals("/") ||
            path.Equals(string.Empty))
        {
            return NavigationTarget.Kiosk;
        }

        if (path.Equals("/admin", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/admin/", StringComparison.OrdinalIgnoreCase))
        {
            return NavigationTarget.Admin;
        }

        return NavigationTarget.Blocked;
    }

    /// <summary>
    /// Whitelist enforcement: cancels any navigation to a URL that is not the
    /// kiosk page or the admin page. Prevents back-gesture, address-bar, and
    /// any other mechanism from escaping to an arbitrary URL.
    /// </summary>
    private void OnNavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
    {
        var target = ClassifyNavigation(e.Uri);

        if (target == NavigationTarget.Admin)
        {
            // Admin page is allowed if either explicitly authorized by code token OR if currently authenticated (FullAdmin or PriEtzChaim)
            if (_adminNavigationAuthorized || _adminExitGate.IsAuthenticated)
            {
                _adminNavigationAuthorized = false; // consume the token if set
            }
            else
            {
                e.Cancel = true;
                System.Diagnostics.Debug.WriteLine("[WebViewHost][SECURITY] Blocked unauthorized navigation to admin page.");
            }
            return;
        }

        if (target != NavigationTarget.Kiosk && target != NavigationTarget.Internal)
        {
            e.Cancel = true;
            System.Diagnostics.Debug.WriteLine($"[WebViewHost][SECURITY] Blocked navigation to: {e.Uri}");
        }
    }

    /// <summary>
    /// Clears the browser's back/forward history after each successful navigation
    /// so that mouse swipe-back and Alt+Left have no history entry to return to.
    /// </summary>
    private void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        if (e.IsSuccess)
        {
            try
            {
                // ClearVirtualHostNameToFolderMapping is not what we need;
                // ExecuteScriptAsync clears the session history via the History API.
                _webView.CoreWebView2?.ExecuteScriptAsync("history.pushState(null, '', location.href); window.onpopstate = function() { history.pushState(null, '', location.href); };");
            }
            catch { /* ignore if webview is disposed */ }
        }
    }

    private async void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        try
        {
            string rawJson = e.WebMessageAsJson;
            // בידוד מלא: העברת הניתוב, ה-I/O והחישוב ל-ThreadPool ברקע כדי שה-UI Thread יישאר 100% פנוי בכל מצב
            string responseJson = await Task.Run(() => _router.RouteMessageAsync(rawJson));

            Action sendResponse = () =>
            {
                try
                {
                    if (!_isDisposed)
                    {
                        _webView.CoreWebView2?.PostWebMessageAsJson(responseJson);
                    }
                }
                catch (Exception postEx)
                {
                    _ = _logService?.WriteLogAsync(new LogEntry
                    {
                        Category = LogCategory.System,
                        Severity = LogSeverity.Error,
                        Action = "PostWebMessageAsJsonFailed",
                        Message = $"שגיאה בשליחת הודעה ל-WebView2: {postEx.Message}"
                    });

                    // שליחת הודעת שגיאה קצרה חזרה לדפדפן כדי שה-WebBridge לא ייתקע בפסק זמן
                    try
                    {
                        var fallbackErr = new
                        {
                            success = false,
                            error = $"שגיאת תקשורת פנימית: {postEx.Message}"
                        };
                        _webView.CoreWebView2?.PostWebMessageAsJson(JsonSerializer.Serialize(fallbackErr, JsonOptions));
                    }
                    catch { }
                }
            };

            if (_webView.Dispatcher.CheckAccess())
            {
                sendResponse();
            }
            else
            {
                await _webView.Dispatcher.InvokeAsync(sendResponse);
            }
        }
        catch (Exception ex)
        {
            var errorResponse = new
            {
                success = false,
                error = ex.Message
            };
            string errJson = JsonSerializer.Serialize(errorResponse, JsonOptions);

            Action sendError = () =>
            {
                try
                {
                    if (!_isDisposed)
                    {
                        _webView.CoreWebView2?.PostWebMessageAsJson(errJson);
                    }
                }
                catch
                {
                    // התעלמות
                }
            };

            if (_webView.Dispatcher.CheckAccess())
            {
                sendError();
            }
            else
            {
                await _webView.Dispatcher.InvokeAsync(sendError);
            }
        }
    }

    private void AttachSystemEvents()
    {
        _usbWatcher.DriveConnected += OnUsbDriveConnected;
        _usbWatcher.DriveDisconnected += OnUsbDriveDisconnected;
        _usbWatcher.DrivesChanged += OnUsbDrivesChanged;

        _copyService.ProgressChanged += OnCopyProgressChanged;
        _copyService.JobCompleted += OnCopyJobCompleted;

        if (_folderTreeService != null)
        {
            _folderTreeService.FolderTreeChanged += OnFolderTreeChanged;
        }

        if (_priEtzChaimService != null)
        {
            _priEtzChaimService.ImportProgressChanged += OnPriEtzChaimImportProgressChanged;
        }

        _adminExitGate.SecretComboTriggered += OnAdminSecretComboTriggered;
        _adminExitGate.AdminAccessGranted += OnAdminAccessGranted;
        _adminExitGate.AdminAccessDenied += OnAdminAccessDenied;
        _adminExitGate.ReturnedToKiosk += OnAdminReturnedToKiosk;
    }

    private void DetachSystemEvents()
    {
        _usbWatcher.DriveConnected -= OnUsbDriveConnected;
        _usbWatcher.DriveDisconnected -= OnUsbDriveDisconnected;
        _usbWatcher.DrivesChanged -= OnUsbDrivesChanged;

        _copyService.ProgressChanged -= OnCopyProgressChanged;
        _copyService.JobCompleted -= OnCopyJobCompleted;

        if (_folderTreeService != null)
        {
            _folderTreeService.FolderTreeChanged -= OnFolderTreeChanged;
        }

        if (_priEtzChaimService != null)
        {
            _priEtzChaimService.ImportProgressChanged -= OnPriEtzChaimImportProgressChanged;
        }

        _adminExitGate.SecretComboTriggered -= OnAdminSecretComboTriggered;
        _adminExitGate.AdminAccessGranted -= OnAdminAccessGranted;
        _adminExitGate.AdminAccessDenied -= OnAdminAccessDenied;
        _adminExitGate.ReturnedToKiosk -= OnAdminReturnedToKiosk;
    }

    private void OnUsbDriveConnected(object? sender, UsbDriveInfo drive) => PostEventToWeb("usbConnected", drive);
    private void OnUsbDriveDisconnected(object? sender, string letter) => PostEventToWeb("usbDisconnected", new { driveLetter = letter });
    private void OnUsbDrivesChanged(object? sender, IReadOnlyList<UsbDriveInfo> drives) => PostEventToWeb("drivesChanged", drives);

    private void OnCopyProgressChanged(object? sender, CopyProgress progress) => PostEventToWeb("copyProgress", progress);
    private void OnCopyJobCompleted(object? sender, CopyJob job) => PostEventToWeb("copyJobCompleted", job);

    private void OnFolderTreeChanged(object? sender, EventArgs e) => PostEventToWeb("folderTreeChanged");
    private void OnPriEtzChaimImportProgressChanged(object? sender, PriEtzChaimImportProgress progress) =>
        PostEventToWeb("priEtzChaimImportProgress", progress);

    private void OnAdminSecretComboTriggered(object? sender, EventArgs e) => PostEventToWeb("adminSecretComboTriggered");
    private void OnAdminAccessGranted(object? sender, EventArgs e)
    {
        PostEventToWeb("adminAccessGranted");
        NavigateToAdmin();
    }
    private void OnAdminAccessDenied(object? sender, string reason) => PostEventToWeb("adminAccessDenied", new { reason });
    private void OnAdminReturnedToKiosk(object? sender, EventArgs e)
    {
        PostEventToWeb("returnedToKiosk");
        NavigateToKiosk();
    }

    public enum ProcessRecoveryAction
    {
        Reload,
        RestartApplication,
        AbortTooManyCrashes
    }

    /// <summary>
    /// Pure decision logic for handling WebView2 process crashes.
    /// Extracted for deterministic unit testing.
    /// </summary>
    public static ProcessRecoveryAction DetermineRecoveryAction(CoreWebView2ProcessFailedKind kind, int crashCountWithinWindow)
    {
        if (kind == CoreWebView2ProcessFailedKind.BrowserProcessExited)
        {
            return ProcessRecoveryAction.RestartApplication;
        }

        if (crashCountWithinWindow > 5)
        {
            return ProcessRecoveryAction.AbortTooManyCrashes;
        }

        return ProcessRecoveryAction.Reload;
    }

    private DateTimeOffset _lastProcessFailedRecovery = DateTimeOffset.MinValue;
    private int _processFailedCount = 0;

    private void OnProcessFailed(object? sender, CoreWebView2ProcessFailedEventArgs e)
    {
        string traceLogPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "startup_trace.log");
        string details = $"ProcessFailedKind={e.ProcessFailedKind}, Reason={e.Reason}, ExitCode={e.ExitCode}";

        try
        {
            File.AppendAllText(traceLogPath, $"[WebViewProcessFailed] {DateTime.Now}: {details}\n");
        }
        catch { }

        _ = _logService?.WriteLogAsync(new LogEntry
        {
            Category = LogCategory.System,
            Severity = LogSeverity.Error,
            Action = "WebViewProcessFailed",
            Message = $"קריסת תהליך מנוע דפדפן (WebView2): {e.ProcessFailedKind} ({e.Reason})",
            Details = new Dictionary<string, string>
            {
                ["processFailedKind"] = e.ProcessFailedKind.ToString(),
                ["reason"] = e.Reason.ToString(),
                ["exitCode"] = e.ExitCode.ToString()
            }
        });

        // שחזור והתאוששות אוטומטית מקריסות מנוע הדפדפן
        if (_isDisposed)
            return;

        var now = DateTimeOffset.UtcNow;
        if ((now - _lastProcessFailedRecovery).TotalSeconds < 10)
        {
            _processFailedCount++;
        }
        else
        {
            _processFailedCount = 1;
        }
        _lastProcessFailedRecovery = now;

        var recoveryAction = DetermineRecoveryAction(e.ProcessFailedKind, _processFailedCount);

        if (recoveryAction == ProcessRecoveryAction.RestartApplication)
        {
            try
            {
                File.AppendAllText(traceLogPath, $"[WebViewProcessFailed] Fatal browser process exit detected. Triggering recovery...\n");
            }
            catch { }

            _onFatalProcessExit?.Invoke();

            _webView.Dispatcher.InvokeAsync(() =>
            {
                try
                {
                    // אם קיים Watchdog מפקח - יציאה בקוד 1 תגרום לו להפעיל את העמדה מחדש מיידית.
                    // אם רץ עצמאית ללא Watchdog - ננסה להפעיל תהליך חדש לפני היציאה.
                    string? exePath = Environment.ProcessPath;
                    if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
                    {
                        var procList = Process.GetProcessesByName("LessonKiosk.Watchdog");
                        if (procList.Length == 0)
                        {
                            Process.Start(new ProcessStartInfo
                            {
                                FileName = exePath,
                                Arguments = string.Join(" ", Environment.GetCommandLineArgs().Skip(1)),
                                UseShellExecute = true
                            });
                        }
                    }
                }
                catch { }
                finally
                {
                    Environment.Exit(1);
                }
            });
            return;
        }

        if (recoveryAction == ProcessRecoveryAction.AbortTooManyCrashes)
        {
            try
            {
                File.AppendAllText(traceLogPath, $"[WebViewProcessFailed] Too many crashes ({_processFailedCount}), aborting reload loop.\n");
            }
            catch { }
            return;
        }

        // recoveryAction == ProcessRecoveryAction.Reload
        _webView.Dispatcher.InvokeAsync(async () =>
        {
            try
            {
                await Task.Delay(500); // המתנה קצרה למערכת ההפעלה לניקוי התהליך שקרס
                if (!_isDisposed)
                {
                    _webView.Reload();
                }
            }
            catch
            {
                try
                {
                    NavigateToKiosk();
                }
                catch { }
            }
        });
    }

    public void Dispose()
    {
        if (!_isDisposed)
        {
            _isDisposed = true;
            try
            {
                DetachSystemEvents();

                Action unregister = () =>
                {
                    try
                    {
                        _webView.KeyDown -= OnWebViewKeyDown;
                        _webView.CoreWebView2.WebMessageReceived -= OnWebMessageReceived;
                        _webView.CoreWebView2.ProcessFailed      -= OnProcessFailed;
                        _webView.CoreWebView2.NavigationStarting  -= OnNavigationStarting;
                        _webView.CoreWebView2.NavigationCompleted -= OnNavigationCompleted;
                    }
                    catch { }
                };

                if (_webView.Dispatcher.CheckAccess())
                {
                    unregister();
                }
                else
                {
                    _webView.Dispatcher.Invoke(unregister);
                }
            }
            catch { }
        }
    }

    private void OnWebViewKeyDown(object? sender, System.Windows.Input.KeyEventArgs e)
    {
        bool isCtrl = System.Windows.Input.Keyboard.Modifiers.HasFlag(System.Windows.Input.ModifierKeys.Control);
        bool isAlt = System.Windows.Input.Keyboard.Modifiers.HasFlag(System.Windows.Input.ModifierKeys.Alt);
        bool isShift = System.Windows.Input.Keyboard.Modifiers.HasFlag(System.Windows.Input.ModifierKeys.Shift);

        // 1. Ctrl + Alt + Shift + F12: Emergency Exit (Native WPF Dialog)
        if (e.Key == System.Windows.Input.Key.F12 && isCtrl && isAlt && isShift)
        {
            e.Handled = true;
            _onEmergencyExit?.Invoke();
            return;
        }

        // 2. Ctrl + Alt + Shift + X or Ctrl + Shift + A: Admin Secret Combo
        if ((e.Key == System.Windows.Input.Key.X && isCtrl && isAlt && isShift) ||
            (e.Key == System.Windows.Input.Key.A && isCtrl && isShift && !isAlt))
        {
            e.Handled = true;
            PostEventToWeb("adminSecretComboTriggered");
            return;
        }

        // 3. Ctrl + Shift + D: Dev toggle internal drives
        if (e.Key == System.Windows.Input.Key.D && isCtrl && (isShift || isAlt))
        {
            e.Handled = true;
            _onDevToggleDrives?.Invoke();
            return;
        }
    }
}
