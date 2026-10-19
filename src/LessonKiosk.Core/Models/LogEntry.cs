namespace LessonKiosk.Core.Models;

/// <summary>
/// קטגוריית אירוע בלוג המערכת.
/// </summary>
public enum LogCategory
{
    Copy,
    Request,
    Admin,
    Security,
    System
}

/// <summary>
/// רמת חומרת אירוע בלוג.
/// </summary>
public enum LogSeverity
{
    Info,
    Warning,
    Error
}

/// <summary>
/// מייצג רשומת אירוע ביומן הפעילות המקומי (Log).
/// </summary>
public class LogEntry
{
    /// <summary>
    /// מזהה ייחודי של הרשומה.
    /// </summary>
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>
    /// מועד התרחשות האירוע.
    /// </summary>
    public DateTimeOffset Timestamp { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// קטגוריית האירוע (העתקות, בקשות, מנהל, אבטחה, מערכת).
    /// </summary>
    public LogCategory Category { get; set; } = LogCategory.System;

    /// <summary>
    /// רמת חומרה (מידע, אזהרה, שגיאה).
    /// </summary>
    public LogSeverity Severity { get; set; } = LogSeverity.Info;

    /// <summary>
    /// קוד פעולה ספציפי (לדוגמה: "CopyCompleted", "RequestApproved", "AdminLoginSuccess").
    /// </summary>
    public string Action { get; set; } = string.Empty;

    /// <summary>
    /// הודעה תמציתית בשפה חופשית.
    /// </summary>
    public string Message { get; set; } = string.Empty;

    /// <summary>
    /// פרטים מובנים נוספים (כגון שמות קבצים, כונן יעד, שם תלמיד וכו').
    /// </summary>
    public Dictionary<string, string> Details { get; set; } = [];
}
