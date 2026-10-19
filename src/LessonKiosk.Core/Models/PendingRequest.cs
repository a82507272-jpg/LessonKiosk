namespace LessonKiosk.Core.Models;

/// <summary>
/// סטטוס בקשת הוספת שיעור ע"י תלמיד/נגן.
/// </summary>
public enum RequestStatus
{
    Pending,
    Approved,
    Rejected
}

/// <summary>
/// מייצג בקשה של תלמיד להוספת שיעור חדש מה-USB האישי שלו למערכת.
/// </summary>
public class PendingRequest
{
    /// <summary>
    /// מזהה ייחודי של הבקשה.
    /// </summary>
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>
    /// שם התלמיד/הנגן שהגיש את הבקשה.
    /// </summary>
    public string StudentName { get; set; } = string.Empty;

    /// <summary>
    /// שם השיעור כפי שהוזן ע"י התלמיד/מגיש הבקשה.
    /// </summary>
    public string LessonName { get; set; } = string.Empty;

    /// <summary>
    /// הערה חופשית שצורפה לבקשה (אופציונלי).
    /// </summary>
    public string? Note { get; set; }

    /// <summary>
    /// נתיב תיקיית יעד שהתלמיד ביקש להכניס אליה את השיעור (אופציונלי).
    /// </summary>
    public string? RequestedTargetFolderPath { get; set; }

    /// <summary>
    /// שם קובץ השמע המקורי כפי שהיה ב-USB של התלמיד.
    /// </summary>
    public string OriginalFileName { get; set; } = string.Empty;

    /// <summary>
    /// נתיב הקובץ שנשמר זמנית בתיקיית Pending הפנימית של העמדה עד להכרעת המנהל.
    /// </summary>
    public string PendingFilePath { get; set; } = string.Empty;

    /// <summary>
    /// גודל הקובץ בבתים.
    /// </summary>
    public long FileSizeBytes { get; set; }

    /// <summary>
    /// מועד הגשת הבקשה.
    /// </summary>
    public DateTimeOffset SubmittedAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// סטטוס הבקשה הנוכחי (ממתין / אושר / נדחה).
    /// </summary>
    public RequestStatus Status { get; set; } = RequestStatus.Pending;

    /// <summary>
    /// מועד ההכרעה של המנהל (אישור או דחייה).
    /// </summary>
    public DateTimeOffset? ReviewedAt { get; set; }

    /// <summary>
    /// נתיב היעד הסופי שאושר ע"י המנהל (במידה ואושר).
    /// </summary>
    public string? FinalTargetPath { get; set; }

    /// <summary>
    /// כתובת URL להשמעת השיעור ב-WebView2 דרך ה-Virtual Host הייעודי.
    /// </summary>
    public string AudioUrl => !string.IsNullOrEmpty(PendingFilePath)
        ? $"https://media.kiosk/{Uri.EscapeDataString(System.IO.Path.GetFileName(PendingFilePath))}"
        : string.Empty;
}
