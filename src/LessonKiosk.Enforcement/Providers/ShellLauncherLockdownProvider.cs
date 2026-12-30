using System.Diagnostics;
using LessonKiosk.Enforcement.Models;

namespace LessonKiosk.Enforcement.Providers;

/// <summary>
/// מימוש הנעילה הראשי לפרודקשן מבוסס Windows Shell Launcher (Enterprise / Education).
/// מפעיל את ה-InputGuard ומחזיר קודי יציאה מדויקים שמוגדרים ב-WMI של ה-Shell Launcher.
/// </summary>
public class ShellLauncherLockdownProvider : ILockdownProvider
{
    public const int ExitCodeKioskRestart = 0;
    public const int ExitCodeAdminMaintenance = 100;
    public const int ExitCodeSoftwareUpdate = 101;
    public const int ExitCodeSystemReboot = 102;

    private readonly InputGuard _inputGuard;
    private readonly SystemPolicyGuard _policyGuard;
    private bool _isDisposed;

    public event EventHandler<IntrusionAttemptEventArgs>? IntrusionAttemptDetected;

    public ShellLauncherLockdownProvider(InputGuard? inputGuard = null, SystemPolicyGuard? policyGuard = null)
    {
        _inputGuard = inputGuard ?? new InputGuard();
        _policyGuard = policyGuard ?? new SystemPolicyGuard();
        _inputGuard.IntrusionAttemptDetected += (s, e) => IntrusionAttemptDetected?.Invoke(s, e);
    }

    /// <inheritdoc />
    public Task InitializeAsync()
    {
        // התקנת ה-Hooks של מקלדת ועכבר למניעת בריחה
        _inputGuard.InstallHooks();
        // החלת מדיניות רג'יסטרי לחסימת מחוות משטח מגע ומנהל המשימות
        _policyGuard.ApplyPolicies();
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task ExitToMaintenanceAsync(MaintenanceExitReason reason)
    {
        int exitCode = reason switch
        {
            MaintenanceExitReason.AdminRequested   => ExitCodeAdminMaintenance,
            MaintenanceExitReason.SoftwareUpdate   => ExitCodeSoftwareUpdate,
            MaintenanceExitReason.SystemMaintenance => ExitCodeSystemReboot,
            _                                      => ExitCodeAdminMaintenance
        };

        // שחזור הגדרות הרג'יסטרי והסרת ה-Hooks לפני יציאה
        _policyGuard.RestorePolicies();
        _inputGuard.UninstallHooks();

        // עבור יציאה לתחזוקה (100/101): Shell Launcher מוגדר עם action=DoNothing,
        // כך שהתהליך עצמו חייב להפעיל את Explorer לפני הסגירה כדי לא לאבד את שולחן העבודה.
        // עבור אתחול מערכת (102): Shell Launcher מוגדר עם action=RestartDevice, אין צורך ב-Explorer.
        if (reason is MaintenanceExitReason.AdminRequested or MaintenanceExitReason.SoftwareUpdate)
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    UseShellExecute = false
                });
            }
            catch
            {
                // Explorer הופעל כבר או שגיאה לא קריטית — ממשיכים ביציאה
            }
        }

        // סגירת התהליך עם קוד היציאה הייעודי עבור ה-Shell Launcher
        LessonKiosk.Core.MaintenanceSignal.CreateSignal(exitCode, reason.ToString());
        Environment.Exit(exitCode);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public LockdownStatus GetStatus()
    {
        bool isShell = CheckIfRunningAsShell();

        return new LockdownStatus
        {
            IsActive = true,
            ProviderName = "Windows Shell Launcher",
            IsRunningAsShell = isShell,
            AreHooksActive = _inputGuard.IsActive,
            Details = isShell
                ? "האפליקציה רצה כ-Shell ראשי. נעילה מלאה פעילה."
                : "האפליקציה רצה בסביבת Windows רגילה (Shell Launcher אינו מוגדר כ-Primary Shell בתהליך זה)."
        };
    }

    private static bool CheckIfRunningAsShell()
    {
        try
        {
            // בדיקה האם explorer.exe רץ בתהליכי המערכת של המשתמש הנוכחי
            var explorerProcesses = Process.GetProcessesByName("explorer");
            try
            {
                return explorerProcesses.Length == 0;
            }
            finally
            {
                foreach (var p in explorerProcesses)
                {
                    p.Dispose();
                }
            }
        }
        catch
        {
            return false;
        }
    }

    public void Dispose()
    {
        if (!_isDisposed)
        {
            _isDisposed = true;
            _policyGuard.Dispose();
            _inputGuard.Dispose();
        }
        GC.SuppressFinalize(this);
    }
}
