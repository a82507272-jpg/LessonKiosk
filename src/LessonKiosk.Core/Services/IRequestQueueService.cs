using LessonKiosk.Core.Models;

namespace LessonKiosk.Core.Services;

/// <summary>
/// שירות ניהול תור הבקשות להוספת שיעור חדש ע"י תלמידים/נגנים (Pending Queue).
/// מנהל שמירת קבצים ב-data/pending/, אישור והעברה לתיקיית היעד, דחייה ומחיקה,
/// ורישום האירועים ב-LogService.
/// </summary>
public interface IRequestQueueService
{
    /// <summary>
    /// מגיש בקשה חדשה להוספת שיעור: מאמת שזהו קובץ שמע, מעתיק אותו לתיקיית data/pending/ הפנימית
    /// ורושם את הבקשה.
    /// </summary>
    /// <param name="sourceFilePath">נתיב קובץ המקור ב-USB של התלמיד</param>
    /// <param name="studentName">שם התלמיד/הנגן</param>
    /// <param name="note">הערה חופשית (אופציונלי)</param>
    /// <param name="requestedTargetFolderPath">תיקיית יעד מבוקשת (אופציונלי)</param>
    /// <param name="lessonName">שם השיעור כפי שהוזן ע"י התלמיד (אופציונלי)</param>
    /// <param name="cancellationToken">אסימון ביטול</param>
    /// <returns>אובייקט PendingRequest שנוצר</returns>
    Task<PendingRequest> SubmitRequestAsync(
        string sourceFilePath,
        string studentName,
        string? note = null,
        string? requestedTargetFolderPath = null,
        string? lessonName = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// מאשר בקשה: מפעיל סינון רעשים (אם מוגדר לתיקייה), מעביר את הקובץ לתיקיית היעד הסופית,
    /// ואוכף בדיקת הרשאת סיסמה (EnsureAuthorizedAsync) במידה ותיקיית היעד מוגנת.
    /// </summary>
    /// <param name="requestId">מזהה הבקשה</param>
    /// <param name="overrideTargetFolderPath">תיקיית יעד חלופית שנבחרה ע"י המנהל (אם null, משתמש במבוקשת)</param>
    /// <param name="adminPassword">סיסמת התיקייה במידה והיא מוגנת בסיסמה</param>
    /// <param name="cancellationToken">אסימון ביטול</param>
    /// <returns>הבקשה המעודכנת בסטטוס Approved</returns>
    Task<PendingRequest> ApproveRequestAsync(
        string requestId,
        string? overrideTargetFolderPath = null,
        string? adminPassword = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// דוחה בקשה: מוחק את קובץ השמע מתיקיית ה-pending ומסמן את הבקשה כ-Rejected.
    /// </summary>
    /// <param name="requestId">מזהה הבקשה</param>
    /// <param name="cancellationToken">אסימון ביטול</param>
    /// <returns>הבקשה המעודכנת בסטטוס Rejected</returns>
    Task<PendingRequest> RejectRequestAsync(string requestId, CancellationToken cancellationToken = default);

    /// <summary>
    /// מחזיר את כל הבקשות הממתינות לאישור (סטטוס Pending).
    /// </summary>
    Task<IReadOnlyList<PendingRequest>> GetPendingRequestsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// מחזיר את כל הבקשות בהיסטוריה (כולל Approved ו-Rejected).
    /// </summary>
    Task<IReadOnlyList<PendingRequest>> GetAllRequestsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// מחזיר בקשה בודדת לפי מזהה.
    /// </summary>
    Task<PendingRequest?> GetRequestAsync(string requestId, CancellationToken cancellationToken = default);
}
