using LessonKiosk.Enforcement.Models;

namespace LessonKiosk.Enforcement;

/// <summary>
/// ממשק אסטרטגיית נעילת המערכת (שכבת Enforcement).
/// מאפשר החלפה שקופה בין Shell Launcher, Assigned Access ומצב פיתוח (DevNull).
/// </summary>
public interface ILockdownProvider : IDisposable
{
    /// <summary>
    /// מאתחל ומפעיל את מנגנון הנעילה הרלוונטי בעליית המערכת.
    /// </summary>
    Task InitializeAsync();

    /// <summary>
    /// סוגר את הנעילה בכוונה (יוזמת מנהל בלבד) ומעביר קוד יציאה מתאים ל-Windows.
    /// </summary>
    Task ExitToMaintenanceAsync(MaintenanceExitReason reason);

    /// <summary>
    /// מחזיר את מצב הנעילה העדכני לצורך מסך אבחון פנימי בממשק הניהול.
    /// </summary>
    LockdownStatus GetStatus();

    /// <summary>
    /// אירוע לניסיון בריחה (קליק ימני שנחסם, קיצור מקלדת חשוד שנבלע).
    /// מדווח ל-LogService דרך שכבת האפליקציה.
    /// </summary>
    event EventHandler<IntrusionAttemptEventArgs>? IntrusionAttemptDetected;
}
