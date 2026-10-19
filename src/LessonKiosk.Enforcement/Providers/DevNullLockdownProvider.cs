using LessonKiosk.Enforcement.Models;

namespace LessonKiosk.Enforcement.Providers;

/// <summary>
/// מימוש Lockdown לסביבת פיתוח מקומית (Debug).
/// אינו נועל דבר ומאפשר פיתוח ובדיקות נוחות ללא חסימת מקשים או מערכת הפעלה.
/// </summary>
public class DevNullLockdownProvider : ILockdownProvider
{
    public event EventHandler<IntrusionAttemptEventArgs>? IntrusionAttemptDetected
    {
        add { }
        remove { }
    }

    public Task InitializeAsync()
    {
        // בסביבת פיתוח אין הפעלת נעילה
        return Task.CompletedTask;
    }

    public Task ExitToMaintenanceAsync(MaintenanceExitReason reason)
    {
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

    public LockdownStatus GetStatus()
    {
        return new LockdownStatus
        {
            IsActive = false,
            ProviderName = "DevNull (Development)",
            IsRunningAsShell = false,
            AreHooksActive = false,
            Details = "סביבת פיתוח מקומית - מנגנון הנעילה כבוי במכוון."
        };
    }

    public void Dispose()
    {
        // אין משאבים לסגירה
    }
}
