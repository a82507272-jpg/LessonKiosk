namespace LessonKiosk.Enforcement.Models;

/// <summary>
/// סיבת יציאה למצב תחזוקה של מערכת ההפעלה (יציאה מה-Lockdown).
/// </summary>
public enum MaintenanceExitReason
{
    /// <summary>
    /// יציאה יזומה ע"י המנהל לצורך תחזוקה ידנית של Windows.
    /// </summary>
    AdminRequested,

    /// <summary>
    /// יציאה לצורך עדכון גרסה של תוכנת העמדה.
    /// </summary>
    SoftwareUpdate,

    /// <summary>
    /// יציאה לצורך תחזוקת מערכת תקופתית או אתחול.
    /// </summary>
    SystemMaintenance
}

/// <summary>
/// מצב וסטטוס הנעילה של המערכת (למסך אבחון פנימי בממשק הניהול).
/// </summary>
public class LockdownStatus
{
    /// <summary>
    /// האם מנגנון הנעילה פעיל כרגע.
    /// </summary>
    public bool IsActive { get; set; }

    /// <summary>
    /// שם ה-Provider הפעיל (למשל "ShellLauncher", "DevNull").
    /// </summary>
    public string ProviderName { get; set; } = string.Empty;

    /// <summary>
    /// האם האפליקציה רצה כ-Windows Shell הראשי.
    /// </summary>
    public bool IsRunningAsShell { get; set; }

    /// <summary>
    /// האם מנגנון בליעת המקשים/עכבר (InputGuard) פעיל.
    /// </summary>
    public bool AreHooksActive { get; set; }

    /// <summary>
    /// פרטי אבחון נוספים.
    /// </summary>
    public string Details { get; set; } = string.Empty;
}

/// <summary>
/// ארגומנטים עבור אירוע זיהוי ניסיון פריצה או בריחה ממצב הקיוסק.
/// </summary>
public class IntrusionAttemptEventArgs : EventArgs
{
    /// <summary>
    /// סוג הפעולה שנחסמה (לדוגמה: "RightClickBlocked", "BlockedKeyCombination").
    /// </summary>
    public string Action { get; }

    /// <summary>
    /// פרטים טכניים על ניסיון הבריחה.
    /// </summary>
    public string Details { get; }

    /// <summary>
    /// מועד התרחשות האירוע.
    /// </summary>
    public DateTimeOffset Timestamp { get; }

    public IntrusionAttemptEventArgs(string action, string details)
    {
        Action = action;
        Details = details;
        Timestamp = DateTimeOffset.UtcNow;
    }
}
