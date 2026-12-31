using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using LessonKiosk.Core.Services;
using LessonKiosk.Enforcement;
using LessonKiosk.Presentation.WebBridge;

namespace LessonKiosk.Presentation;

/// <summary>
/// חלון ה-WPF היחיד באפליקציה. פועל בפריסת Fullscreen ללא שוליים או תפריטים,
/// מארח את ה-WebView2 ומעביר הודעות WM_DEVICECHANGE ל-UsbWatcherService.
/// </summary>
public partial class MainWindow : Window, IDisposable
{
    private readonly WebViewHost _webViewHost;
    private readonly IUsbWatcherService _usbWatcher;
    private readonly AdminExitGate _adminExitGate;
    private readonly ILockdownProvider? _lockdownProvider;
    private readonly IAdminPasswordService _adminPasswordService;
    private EmergencyExitDialog? _currentEmergencyDialog;
    private bool _disposed;

    public MainWindow(
        WebMessageRouter router,
        AdminExitGate adminExitGate,
        IUsbWatcherService usbWatcher,
        IFileCopyService copyService,
        string? uiRootPath = null,
        ILogService? logService = null,
        ILockdownProvider? lockdownProvider = null,
        IAdminPasswordService? adminPasswordService = null,
        IFolderTreeService? folderTreeService = null,
        string? pendingDirectory = null,
        IPriEtzChaimService? priEtzChaimService = null)
    {
        InitializeComponent();

        _adminExitGate = adminExitGate ?? throw new ArgumentNullException(nameof(adminExitGate));
        _usbWatcher = usbWatcher ?? throw new ArgumentNullException(nameof(usbWatcher));
        _adminPasswordService = adminPasswordService ?? throw new ArgumentNullException(nameof(adminPasswordService));
        _lockdownProvider = lockdownProvider;

        _webViewHost = new WebViewHost(
            WebViewControl,
            router,
            adminExitGate,
            usbWatcher,
            copyService,
            uiRootPath,
            logService,
            folderTreeService,
            pendingDirectory,
            onEmergencyExit: OpenEmergencyExitDialog,
            onDevToggleDrives: ToggleInternalDrives,
            priEtzChaimService: priEtzChaimService);

        _adminExitGate.EmergencyExitTriggered += (_, _) => OpenEmergencyExitDialog();

        Loaded += MainWindow_Loaded;
        PreviewKeyDown += MainWindow_PreviewKeyDown;
    }

    /// <summary>
    /// פותח את חלונית יציאת החירום המקורית של WPF לאימות סיסמה ויציאה מהירה לתחזוקה.
    /// </summary>
    public void OpenEmergencyExitDialog()
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.InvokeAsync(OpenEmergencyExitDialog);
            return;
        }

        // מנעול Re-entrancy: אם החלונית כבר פתוחה, מחזירים אותה לפוקוס ומונעים חלון כפול
        if (_currentEmergencyDialog != null && _currentEmergencyDialog.IsLoaded)
        {
            try
            {
                _currentEmergencyDialog.Activate();
                _currentEmergencyDialog.Focus();
            }
            catch { }
            return;
        }

        Func<string, Task<bool>> verifier = pwd => _adminPasswordService.VerifyAdminPasswordAsync(pwd);

        try
        {
            var dialog = new EmergencyExitDialog(verifier, _lockdownProvider)
            {
                Owner = this
            };
            _currentEmergencyDialog = dialog;
            dialog.Closed += (_, _) =>
            {
                if (_currentEmergencyDialog == dialog)
                {
                    _currentEmergencyDialog = null;
                }
            };
            dialog.ShowDialog();
        }
        catch
        {
            // במקרה של תקלה בפתיחה עם Owner, פותחים ללא Owner
            var dialog = new EmergencyExitDialog(verifier, _lockdownProvider);
            _currentEmergencyDialog = dialog;
            dialog.Closed += (_, _) =>
            {
                if (_currentEmergencyDialog == dialog)
                {
                    _currentEmergencyDialog = null;
                }
            };
            dialog.Show();
        }
    }

    /// <summary>
    /// האם החלון פועל במצב פיתוח (Dev Mode).
    /// </summary>
    public bool IsDevMode { get; set; }

    /// <summary>
    /// מחליף את מצב הכללת הכוננים הפנימיים לצורכי בדיקות (פעיל במצב Dev בלבד).
    /// </summary>
    public void ToggleInternalDrives()
    {
        if (!IsDevMode)
            return;

        _usbWatcher.IncludeInternalDrives = !_usbWatcher.IncludeInternalDrives;
        _webViewHost.PostEventToWeb("devInternalDrivesToggled", new { enabled = _usbWatcher.IncludeInternalDrives });

        string status = _usbWatcher.IncludeInternalDrives ? "מופעל (כולל כוננים פנימיים)" : "כבוי (רק כונני USB)";
        Title = $"שמעתא - מצב פיתוח ובדיקה | זיהוי כוננים פנימיים: {status} [Ctrl+Shift+D]";
    }

    private void MainWindow_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        // 1. קיצור חירום ישיר ברמת ה-WPF: Ctrl + Alt + Shift + F12
        if (System.Windows.Input.Keyboard.Modifiers.HasFlag(System.Windows.Input.ModifierKeys.Control | System.Windows.Input.ModifierKeys.Alt | System.Windows.Input.ModifierKeys.Shift)
            && e.Key == System.Windows.Input.Key.F12)
        {
            OpenEmergencyExitDialog();
            e.Handled = true;
            return;
        }

        // 2. קיצור כניסה לממשק ניהול הרגיל: Ctrl + Alt + Shift + X או Ctrl + Shift + A
        bool isClassicAdmin = System.Windows.Input.Keyboard.Modifiers.HasFlag(System.Windows.Input.ModifierKeys.Control | System.Windows.Input.ModifierKeys.Alt | System.Windows.Input.ModifierKeys.Shift)
            && e.Key == System.Windows.Input.Key.X;
        bool isEasyAdmin = (System.Windows.Input.Keyboard.Modifiers == (System.Windows.Input.ModifierKeys.Control | System.Windows.Input.ModifierKeys.Shift))
            && e.Key == System.Windows.Input.Key.A;

        if (isClassicAdmin || isEasyAdmin)
        {
            _webViewHost.PostEventToWeb("adminSecretComboTriggered");
            e.Handled = true;
            return;
        }

        // 3. קיצור דרך למצב פיתוח: Ctrl + Shift + D או Ctrl + Alt + D
        if (IsDevMode && e.Key == System.Windows.Input.Key.D
            && System.Windows.Input.Keyboard.Modifiers.HasFlag(System.Windows.Input.ModifierKeys.Control)
            && (System.Windows.Input.Keyboard.Modifiers.HasFlag(System.Windows.Input.ModifierKeys.Shift) || System.Windows.Input.Keyboard.Modifiers.HasFlag(System.Windows.Input.ModifierKeys.Alt)))
        {
            ToggleInternalDrives();
            e.Handled = true;
        }
    }

    private IntPtr _deviceNotifyHandle = IntPtr.Zero;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        var source = PresentationSource.FromVisual(this) as HwndSource;
        if (source != null)
        {
            source.AddHook(WndProc);
            RegisterUsbDeviceNotification(source.Handle);

            if (!IsDevMode)
            {
                DisableWindowGestures(source.Handle);
            }
        }
    }

    protected override void OnDeactivated(EventArgs e)
    {
        base.OnDeactivated(e);

        // במצב פרודקשן/נעילה: החזרת פוקוס ו-Topmost באופן מיידי אם חלון חיצוני מנסה לקחת פוקוס
        if (!IsDevMode)
        {
            // אם דיאלוג חירום פתוח או קיים חלון בן גלוי, אין לגנוב את הפוקוס
            if (_currentEmergencyDialog != null && _currentEmergencyDialog.IsLoaded)
            {
                return;
            }

            try
            {
                if (OwnedWindows.OfType<Window>().Any(w => w.IsVisible))
                {
                    return;
                }
            }
            catch { }

            Dispatcher.BeginInvoke(new Action(() =>
            {
                try
                {
                    if (_currentEmergencyDialog != null && _currentEmergencyDialog.IsLoaded)
                    {
                        return;
                    }

                    if (OwnedWindows.OfType<Window>().Any(w => w.IsVisible))
                    {
                        return;
                    }

                    if (!Topmost)
                    {
                        Topmost = true;
                    }
                    Activate();
                    var helper = new WindowInteropHelper(this);
                    if (helper.Handle != nint.Zero)
                    {
                        SetForegroundWindow(helper.Handle);
                    }
                }
                catch { }
            }), System.Windows.Threading.DispatcherPriority.Input);
        }
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        string traceLogPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "startup_trace.log");
        try
        {
            try { File.AppendAllText(traceLogPath, $"[MainWindow_Loaded] {DateTime.Now}: Initializing WebViewHost\n"); } catch { }
            // אתחול ה-WebViewHost וטעינת ה-UI
            await _webViewHost.InitializeAsync();
            try { File.AppendAllText(traceLogPath, $"[MainWindow_Loaded] {DateTime.Now}: WebViewHost initialized successfully!\n"); } catch { }
        }
        catch (Exception ex)
        {
            try
            {
                File.AppendAllText(traceLogPath, $"[MainWindow_Loaded Error] {DateTime.Now}: {ex}\n");
            }
            catch { }

            MessageBox.Show($"שגיאה באתחול רכיב התצוגה (WebView2):\n{ex.Message}\n\n{ex.StackTrace}", "שגיאת אתחול תצוגה", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private nint WndProc(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        // העברת הודעות התקנים ל-UsbWatcherService
        if (msg == UsbWatcherService.WM_DEVICECHANGE)
        {
            _usbWatcher.HandleDeviceChangeMessage(msg, wParam, lParam);
        }

        return nint.Zero;
    }

    private void RegisterUsbDeviceNotification(IntPtr windowHandle)
    {
        try
        {
            var dbi = new DEV_BROADCAST_DEVICEINTERFACE
            {
                dbcc_size = System.Runtime.InteropServices.Marshal.SizeOf<DEV_BROADCAST_DEVICEINTERFACE>(),
                dbcc_devicetype = 5 // DBT_DEVTYP_DEVICEINTERFACE
            };

            IntPtr buffer = System.Runtime.InteropServices.Marshal.AllocHGlobal(dbi.dbcc_size);
            try
            {
                System.Runtime.InteropServices.Marshal.StructureToPtr(dbi, buffer, false);
                _deviceNotifyHandle = RegisterDeviceNotification(
                    windowHandle,
                    buffer,
                    0x00000000 | 0x00000004); // DEVICE_NOTIFY_WINDOW_HANDLE | DEVICE_NOTIFY_ALL_INTERFACE_CLASSES
            }
            finally
            {
                System.Runtime.InteropServices.Marshal.FreeHGlobal(buffer);
            }
        }
        catch
        {
            // התעלמות משגיאות ברישום (סריקת ה-Polling תשמש כגיבוי)
        }
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct DEV_BROADCAST_DEVICEINTERFACE
    {
        public int dbcc_size;
        public int dbcc_devicetype;
        public int dbcc_reserved;
        public Guid dbcc_classguid;
        public short dbcc_name;
    }

    private void DisableWindowGestures(IntPtr hwnd)
    {
        try
        {
            var gc = new GESTURECONFIG
            {
                dwID = 0, // כל המחוות
                dwWant = 0,
                dwBlock = 0xFFFFFFFF // חסימת כל המחוות בחלון
            };
            SetGestureConfig(hwnd, 0, 1, ref gc, (uint)System.Runtime.InteropServices.Marshal.SizeOf<GESTURECONFIG>());
        }
        catch
        {
            // התעלמות משגיאות במערכות שאינן תומכות
        }
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct GESTURECONFIG
    {
        public uint dwID;
        public uint dwWant;
        public uint dwBlock;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetGestureConfig(
        IntPtr hwnd,
        uint dwReserved,
        uint cIDs,
        ref GESTURECONFIG pGestureConfig,
        uint cbSize);

    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr RegisterDeviceNotification(IntPtr hRecipient, IntPtr notificationFilter, uint flags);

    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterDeviceNotification(IntPtr handle);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (_disposed)
            return;

        if (disposing)
        {
            if (_deviceNotifyHandle != IntPtr.Zero)
            {
                UnregisterDeviceNotification(_deviceNotifyHandle);
                _deviceNotifyHandle = IntPtr.Zero;
            }

            _webViewHost?.Dispose();
        }

        _disposed = true;
    }

    protected override void OnClosed(EventArgs e)
    {
        Dispose();
        base.OnClosed(e);
    }
}
