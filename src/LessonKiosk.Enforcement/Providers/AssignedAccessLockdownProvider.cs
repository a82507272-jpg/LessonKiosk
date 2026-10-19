using LessonKiosk.Enforcement.Models;

namespace LessonKiosk.Enforcement.Providers;

/// <summary>
/// שלד (Stub) שומר מקום ארכיטקטוני לנעילת Assigned Access (עבור גרסאות Windows ללא רישיון Enterprise).
/// </summary>
public class AssignedAccessLockdownProvider : ILockdownProvider
{
    public event EventHandler<IntrusionAttemptEventArgs>? IntrusionAttemptDetected
    {
        add { }
        remove { }
    }

    public Task InitializeAsync()
    {
        // Stub: ימומש בעתיד אם יוחלט להשתמש ב-Assigned Access
        return Task.CompletedTask;
    }

    public Task ExitToMaintenanceAsync(MaintenanceExitReason reason)
    {
        LessonKiosk.Core.MaintenanceSignal.CreateSignal(ShellLauncherLockdownProvider.ExitCodeAdminMaintenance, reason.ToString());
        Environment.Exit(0);
        return Task.CompletedTask;
    }

    public LockdownStatus GetStatus()
    {
        return new LockdownStatus
        {
            IsActive = false,
            ProviderName = "Assigned Access (Stub)",
            IsRunningAsShell = false,
            AreHooksActive = false,
            Details = "מימוש Stub בלבד - אינו פעיל בפרודקשן כרגע."
        };
    }

    public void Dispose()
    {
    }
}
