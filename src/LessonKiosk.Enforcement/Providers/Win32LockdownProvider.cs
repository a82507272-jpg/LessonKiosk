using LessonKiosk.Enforcement.Models;

namespace LessonKiosk.Enforcement.Providers;

/// <summary>
/// מימוש נעילה מורחב מבוסס Win32 API ו-System Policies.
/// אינו דורש Windows Enterprise / Shell Launcher ומתאים לכל גרסת Windows.
/// חוסם מחוות משטח מגע, משיכות מקצוות המסך, משבית את מנהל המשימות, מסתיר את שורת המשימות
/// ומפעיל Watchdog לסגירת תהליכים לא מורשים.
/// </summary>
public class Win32LockdownProvider : ILockdownProvider
{
    private readonly InputGuard _inputGuard;
    private readonly SystemPolicyGuard _policyGuard;
    private readonly TaskbarController _taskbarController;
    private readonly ProcessWatchdog _processWatchdog;
    private bool _isDisposed;

    public event EventHandler<IntrusionAttemptEventArgs>? IntrusionAttemptDetected;

    public InputGuard InputGuard => _inputGuard;
    public SystemPolicyGuard PolicyGuard => _policyGuard;
    public TaskbarController TaskbarController => _taskbarController;
    public ProcessWatchdog ProcessWatchdog => _processWatchdog;

    public Win32LockdownProvider(
        InputGuard? inputGuard = null,
        SystemPolicyGuard? policyGuard = null,
        TaskbarController? taskbarController = null,
        ProcessWatchdog? processWatchdog = null)
    {
        _inputGuard = inputGuard ?? new InputGuard();
        _policyGuard = policyGuard ?? new SystemPolicyGuard();
        _taskbarController = taskbarController ?? new TaskbarController();
        _processWatchdog = processWatchdog ?? new ProcessWatchdog();

        _inputGuard.IntrusionAttemptDetected += (s, e) => IntrusionAttemptDetected?.Invoke(s, e);
        _processWatchdog.IntrusionAttemptDetected += (s, e) => IntrusionAttemptDetected?.Invoke(s, e);
    }

    /// <inheritdoc />
    public Task InitializeAsync()
    {
        // 1. התקנת Hooks של מקלדת ועכבר
        _inputGuard.InstallHooks();

        // 2. החלת מדיניות רג'יסטרי (מחוות מגע, מנהל משימות, משיכות מסך)
        _policyGuard.ApplyPolicies();

        // 3. הסתרת שורת המשימות ב-Win32
        _taskbarController.HideTaskbar();

        // 4. הפעלת ניטור תהליכים אסורים
        _processWatchdog.Start();

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task ExitToMaintenanceAsync(MaintenanceExitReason reason)
    {
        // ביטול והחזרת המערכת למצב רגיל
        _processWatchdog.Stop();
        _taskbarController.ShowTaskbar();
        _policyGuard.RestorePolicies();
        _inputGuard.UninstallHooks();

        // יציאה מסודרת מהתהליך עם קוד תחזוקה תואם (100 למנהל, 101 לעדכון, 102 לאתחול)
        int exitCode = reason switch
        {
            MaintenanceExitReason.AdminRequested => ShellLauncherLockdownProvider.ExitCodeAdminMaintenance,
            MaintenanceExitReason.SoftwareUpdate => ShellLauncherLockdownProvider.ExitCodeSoftwareUpdate,
            MaintenanceExitReason.SystemMaintenance => ShellLauncherLockdownProvider.ExitCodeSystemReboot,
            _ => ShellLauncherLockdownProvider.ExitCodeAdminMaintenance
        };

        LessonKiosk.Core.MaintenanceSignal.CreateSignal(exitCode, reason.ToString());
        Environment.Exit(exitCode);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public LockdownStatus GetStatus()
    {
        return new LockdownStatus
        {
            IsActive = true,
            ProviderName = "Win32 API Lockdown",
            IsRunningAsShell = false,
            AreHooksActive = _inputGuard.IsActive,
            Details = "נעילת Win32 פעילה: שורת משימות מוסתרת, מחוות משטח מגע ומנהל המשימות מושבתים, ו-Watchdog פעיל."
        };
    }

    public void Dispose()
    {
        if (!_isDisposed)
        {
            _isDisposed = true;
            _processWatchdog.Dispose();
            _taskbarController.Dispose();
            _policyGuard.Dispose();
            _inputGuard.Dispose();
        }
        GC.SuppressFinalize(this);
    }
}
