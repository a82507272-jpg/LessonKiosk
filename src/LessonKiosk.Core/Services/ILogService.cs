using LessonKiosk.Core.Models;

namespace LessonKiosk.Core.Services;

/// <summary>
/// שירות רישום יומן פעילות מקומי (Log) בתיקיית data/logs/.
/// </summary>
public interface ILogService
{
    /// <summary>
    /// כותב רשומת אירוע כללית ליומן.
    /// </summary>
    Task WriteLogAsync(LogEntry entry, CancellationToken cancellationToken = default);

    /// <summary>
    /// רושם אירוע העתקת שיעורים (קבצים, כונן יעד, סטטוס סיום).
    /// </summary>
    Task RecordCopyAsync(CopyJob job, CancellationToken cancellationToken = default);

    /// <summary>
    /// רושם אירוע הגשת בקשת הוספת שיעור ע"י תלמיד.
    /// </summary>
    Task RecordRequestSubmittedAsync(PendingRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// רושם אירוע הכרעה של מנהל על בקשה (אישור או דחייה).
    /// </summary>
    Task RecordRequestReviewedAsync(PendingRequest request, bool approved, CancellationToken cancellationToken = default);

    /// <summary>
    /// רושם אירוע כניסה או יציאה של מנהל ממצב הניהול.
    /// </summary>
    Task RecordAdminSessionAsync(string action, string? details = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// רושם אירוע ניסיון פריצה / חריגת אבטחה (למשל קליק ימני, שילוב מקשים אסור).
    /// </summary>
    Task RecordSecurityEventAsync(string action, string details, CancellationToken cancellationToken = default);

    /// <summary>
    /// שולף רשומות לוג לצפייה בממשק הניהול עם אפשרויות סינון ודפדוף (Pagination).
    /// </summary>
    Task<IReadOnlyList<LogEntry>> GetLogsAsync(
        LogCategory? category = null,
        DateTimeOffset? from = null,
        DateTimeOffset? to = null,
        int limit = 100,
        int skip = 0,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// מבצע ניקוי תקופתי של קובצי לוג ישנים (מעל retentionDays ימים) או צמצום אם הנפח הכולל חורג מ-maxTotalBytes.
    /// </summary>
    Task PruneOldLogsAsync(int retentionDays = 30, long maxTotalBytes = 50 * 1024 * 1024, CancellationToken cancellationToken = default);
}
