using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using LessonKiosk.Core;
using LessonKiosk.Core.Models;
using LessonKiosk.Core.Services;
using LessonKiosk.Enforcement;
using LessonKiosk.Presentation;
using LessonKiosk.App.Services;

namespace LessonKiosk.App;

public partial class App : Application
{
    private ServiceProvider? _serviceProvider;
    private System.Threading.Timer? _maintenanceTimer;
    private int _lastMaintenanceDay = -1;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // הגדרת תרבות ברירת מחדל לפעולות תהליך פנימיות (קבצים, שמות לוגים, המרות מספרים וזמנים)
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;

        string logsDir = AppDataPaths.GetDefaultLogsDirectory();
        try { Directory.CreateDirectory(logsDir); } catch { }
        string traceLogPath = Path.Combine(logsDir, "startup_trace.log");

        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        DispatcherUnhandledException += (s, args) =>
        {
            try
            {
                File.AppendAllText(traceLogPath, $"[DispatcherUnhandledException] {DateTime.Now}: {args.Exception}\n");
                _ = _serviceProvider?.GetService<ILogService>()?.WriteLogAsync(new LogEntry
                {
                    Category = LogCategory.System,
                    Severity = LogSeverity.Error,
                    Action = "DispatcherUnhandledException",
                    Message = $"שגיאת ממשק משתמש קריטית: {args.Exception.Message}",
                    Details = new Dictionary<string, string>
                    {
                        ["error"] = args.Exception.ToString()
                    }
                });
            }
            catch { }
        };

        AppDomain.CurrentDomain.UnhandledException += (s, args) =>
        {
            try
            {
                File.AppendAllText(traceLogPath, $"[UnhandledException] {DateTime.Now}: {args.ExceptionObject}\n");
                _ = _serviceProvider?.GetService<ILogService>()?.WriteLogAsync(new LogEntry
                {
                    Category = LogCategory.System,
                    Severity = LogSeverity.Error,
                    Action = "AppDomainUnhandledException",
                    Message = $"שגיאת תהליך קריטית (AppDomain): {args.ExceptionObject}",
                    Details = new Dictionary<string, string>
                    {
                        ["error"] = args.ExceptionObject?.ToString() ?? string.Empty
                    }
                });
            }
            catch { }
        };

        TaskScheduler.UnobservedTaskException += (s, args) =>
        {
            try
            {
                File.AppendAllText(traceLogPath, $"[UnobservedTaskException] {DateTime.Now}: {args.Exception}\n");
                _ = _serviceProvider?.GetService<ILogService>()?.WriteLogAsync(new LogEntry
                {
                    Category = LogCategory.System,
                    Severity = LogSeverity.Error,
                    Action = "UnobservedTaskException",
                    Message = $"חריגת משימת רקע שלא נצפתה: {args.Exception.Message}",
                    Details = new Dictionary<string, string>
                    {
                        ["error"] = args.Exception.ToString()
                    }
                });
            }
            catch { }
        };

        try
        {
            // מחיקת כל שארית של קובץ סיגנל מהרצה קודמת בכל הפעלה של האפליקציה
            MaintenanceSignal.ClearSignal();

            // בדיקה האם מופעל במצב פיתוח / בדיקה (חלון רגיל ללא נעילה)
            // תומך בהעברת פרמטר --dev, -dev, /dev, dev (כולל בריצת Release) וכן קובץ dev.flag
            var allArgs = Environment.GetCommandLineArgs().Concat(e.Args ?? []).ToArray();
            bool hasDevArg = allArgs.Any(a =>
                a.Equals("--dev", StringComparison.OrdinalIgnoreCase) ||
                a.Equals("-dev", StringComparison.OrdinalIgnoreCase) ||
                a.Equals("/dev", StringComparison.OrdinalIgnoreCase) ||
                a.Equals("dev", StringComparison.OrdinalIgnoreCase) ||
                a.Equals("--windowed", StringComparison.OrdinalIgnoreCase) ||
                a.Equals("-windowed", StringComparison.OrdinalIgnoreCase) ||
                a.Equals("/windowed", StringComparison.OrdinalIgnoreCase) ||
                a.Equals("windowed", StringComparison.OrdinalIgnoreCase));

            bool devFlagFileExists = File.Exists(Path.Combine(AppContext.BaseDirectory, "dev.flag")) ||
                                     File.Exists(Path.Combine(AppDataPaths.GetAppBaseDirectory(), "dev.flag"));

            bool isDevMode = hasDevArg || devFlagFileExists
#if DEBUG
                             || true // ב-Debug ברירת המחדל היא מצב חלון בטוח לבדיקה
#else
                             || System.Diagnostics.Debugger.IsAttached
#endif
                             ;

            File.AppendAllText(traceLogPath, $"[Startup] {DateTime.Now}: Step 1 - Building service provider (isDevMode={isDevMode})\n");
            // 1. בניית שרשרת התלויות
            _serviceProvider = AppBootstrapper.BuildServiceProvider(null, isDevMode);

            File.AppendAllText(traceLogPath, $"[Startup] {DateTime.Now}: Step 1.5 - Validating license\n");
            // 1.5 אימות רישיון חומרה (מדולג במצב פיתוח)
            if (!isDevMode)
            {
                var licenseService = _serviceProvider.GetRequiredService<ILicenseService>();
                var licenseResult = await licenseService.ValidateAsync();

                switch (licenseResult.Status)
                {
                    case LicenseStatus.Valid:
                        // רישיון תקין — ממשיך רגיל
                        break;

                    case LicenseStatus.TrialActive:
                        // תקופת ניסיון פעילה — ממשיך עם הודעה בלוג
                        File.AppendAllText(traceLogPath,
                            $"[License] Trial active — {licenseResult.TrialDaysRemaining} days remaining\n");
                        break;

                    case LicenseStatus.TrialExpired:
                        MessageBox.Show(
                            $"תקופת הניסיון של התוכנה הסתיימה.\n\n" +
                            $"על מנת להמשיך, יש להפעיל רישיון על מחשב זה.\n" +
                            $"הרץ את הסקריפט: deploy\\GenerateLicense.ps1\n\n" +
                            $"מזהה מחשב:\n{licenseService.GetCurrentMachineId()}",
                            "נדרש רישיון",
                            MessageBoxButton.OK,
                            MessageBoxImage.Warning);
                        Shutdown(2);
                        return;

                    case LicenseStatus.InvalidMachine:
                        MessageBox.Show(
                            $"קובץ הרישיון אינו תואם למחשב זה.\n\n" +
                            $"יש ליצור רישיון חדש עבור מחשב זה:\n" +
                            $"הרץ את הסקריפט: deploy\\GenerateLicense.ps1\n\n" +
                            $"מזהה מחשב:\n{licenseService.GetCurrentMachineId()}",
                            "רישיון לא תקין",
                            MessageBoxButton.OK,
                            MessageBoxImage.Error);
                        Shutdown(3);
                        return;
                }
            }

            File.AppendAllText(traceLogPath, $"[Startup] {DateTime.Now}: Step 2 - Setting up lockdown and input guard\n");
            // 2. הפעלת מנגנון הנעילה של מערכת ההפעלה ומערך ה-Hooks לקלט
            var lockdown = _serviceProvider.GetRequiredService<ILockdownProvider>();
            var inputGuard = _serviceProvider.GetRequiredService<InputGuard>();
            var logService = _serviceProvider.GetRequiredService<ILogService>();

            // קישור אירועי ניסיון בריחה ליומן האבטחה
            lockdown.IntrusionAttemptDetected += async (_, args) =>
            {
                await logService.RecordSecurityEventAsync(args.Action, args.Details);
            };

            inputGuard.IntrusionAttemptDetected += async (_, args) =>
            {
                await logService.RecordSecurityEventAsync(args.Action, args.Details);
            };

            // הפעלת ה-Hooks לקלט: המקלדת מוגנת בהתאם למצב הרצה אך שילובי החירום והמנהל פעילים תמיד
            inputGuard.BlockDangerousKeys = !isDevMode;
            inputGuard.IsDevMode = isDevMode;
            inputGuard.InstallHooks();

            File.AppendAllText(traceLogPath, $"[Startup] {DateTime.Now}: Step 3 - Initializing lockdown\n");
            await lockdown.InitializeAsync();

            File.AppendAllText(traceLogPath, $"[Startup] {DateTime.Now}: Step 4 - Running recovery\n");
            // 3. ניקוי שאריות קבצים זמניים מתקלות קודמות (סעיף 9 בארכיטקטורה)
            var recovery = _serviceProvider.GetRequiredService<ICopyRecoveryService>();
            await recovery.RunStartupRecoveryAsync();

            // 3.5 ניקוי תקופתי של לוגים ישנים בעת הפעלה
            _ = logService.PruneOldLogsAsync();

            File.AppendAllText(traceLogPath, $"[Startup] {DateTime.Now}: Step 5 - Resolving MainWindow\n");
            // 4. הצגת החלון הראשי
            var mainWindow = _serviceProvider.GetRequiredService<MainWindow>();
            mainWindow.IsDevMode = isDevMode;
            MainWindow = mainWindow;

            inputGuard.DevToggleInternalDrivesRequested += (_, _) =>
            {
                mainWindow.Dispatcher.InvokeAsync(mainWindow.ToggleInternalDrives);
            };

            if (isDevMode)
            {
                // במצב פיתוח/בדיקה: חלון רגיל עם כפתור סגירה X, ניתן למזעור ולהזזה
                mainWindow.WindowState = WindowState.Normal;
                mainWindow.WindowStyle = WindowStyle.SingleBorderWindow;
                mainWindow.ResizeMode = ResizeMode.CanResize;
                mainWindow.Topmost = false;
                mainWindow.ShowInTaskbar = true;
                mainWindow.Width = 1280;
                mainWindow.Height = 820;
                mainWindow.WindowStartupLocation = WindowStartupLocation.CenterScreen;
                mainWindow.Title = "שמעתא - מצב פיתוח ובדיקה [Ctrl+Shift+D: הפעלת כוננים פנימיים]";
            }

            File.AppendAllText(traceLogPath, $"[Startup] {DateTime.Now}: Step 6 - Calling mainWindow.Show()\n");
            mainWindow.Show();
            File.AppendAllText(traceLogPath, $"[Startup] {DateTime.Now}: Step 7 - mainWindow.Show() called successfully\n");

            // 5. הפעלת שירות ה-Heartbeat ומעקב Watchdog ברקע
            var heartbeatService = _serviceProvider.GetRequiredService<HeartbeatService>();
            heartbeatService.Start();

            // 5.5 הפעלת טיימר תחזוקה לילי שקט (סביב 04:00 לפנות בוקר)
            SetupNightlyMaintenanceTimer();

            if (!isDevMode)
            {
                EnsureCompanionWatchdogRunning();
            }

            mainWindow.Closed += (_, _) =>
            {
                Shutdown();
            };
        }
        catch (Exception ex)
        {
            try
            {
                File.AppendAllText(traceLogPath, $"[Startup Exception] {DateTime.Now}: {ex}\n");
            }
            catch { }
            MessageBox.Show($"שגיאה קריטית באתחול עמדת הקיוסק:\n{ex.Message}", "שגיאת מערכת", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            var heartbeatService = _serviceProvider?.GetService<HeartbeatService>();
            heartbeatService?.Stop();
        }
        catch { }

        try
        {
            var inputGuard = _serviceProvider?.GetService<InputGuard>();
            inputGuard?.UninstallHooks();
        }
        catch
        {
            // התעלמות בשלב סגירה
        }

        try
        {
            _maintenanceTimer?.Dispose();
            _maintenanceTimer = null;
        }
        catch { }

        _serviceProvider?.Dispose();
        base.OnExit(e);
    }

    private void SetupNightlyMaintenanceTimer()
    {
        // בדיקה אחת ל-20 דקות לתחזוקה לילית שקטה בחלון שעות 04:00-06:00
        _maintenanceTimer = new System.Threading.Timer(async _ =>
        {
            try
            {
                var now = DateTime.Now;
                if (now.Hour >= 4 && now.Hour < 6 && _lastMaintenanceDay != now.Day)
                {
                    // ביצוע תחזוקה רק אם אין משימת העתקה פעילה
                    var copyService = _serviceProvider?.GetService<IFileCopyService>();
                    if (copyService != null && copyService.GetActiveJobs().Count > 0)
                    {
                        return; // ננסה שוב בסבב הבא באותו חלון שעות
                    }

                    var logService = _serviceProvider?.GetService<ILogService>();
                    if (logService != null)
                    {
                        await logService.PruneOldLogsAsync();
                    }

                    var recovery = _serviceProvider?.GetService<ICopyRecoveryService>();
                    if (recovery != null)
                    {
                        await recovery.RunStartupRecoveryAsync();
                    }

                    var treeService = _serviceProvider?.GetService<IFolderTreeService>();
                    treeService?.InvalidateSearchCache();

                    // עדכון שבוצעה תחזוקה להיום מתבצע אך ורק בסיום מוצלח של פעולות התחזוקה
                    _lastMaintenanceDay = now.Day;
                }
            }
            catch { }
        }, null, TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(20));
    }

    private static void EnsureCompanionWatchdogRunning()
    {
        try
        {
            const string mutexName = @"Global\LessonKiosk_Watchdog_Mutex";
            if (Mutex.TryOpenExisting(mutexName, out var existingMutex))
            {
                existingMutex.Dispose();
                return; // Watchdog is already running
            }

            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string watchdogExe = Path.Combine(baseDir, "LessonKiosk.Watchdog.exe");
            if (File.Exists(watchdogExe))
            {
                int currentPid = Environment.ProcessId;
                var startInfo = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = watchdogExe,
                    Arguments = $"--monitor-pid {currentPid}",
                    WorkingDirectory = baseDir,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                System.Diagnostics.Process.Start(startInfo);
            }
        }
        catch
        {
            // Fail safely if watchdog cannot be spawned
        }
    }
}
