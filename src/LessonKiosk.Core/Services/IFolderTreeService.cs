using LessonKiosk.Core.Models;

namespace LessonKiosk.Core.Services;

/// <summary>
/// שירות סריקה ובנייה של עץ התיקיות ההיררכי בעומק משתנה עבור שיעורי השמע.
/// אוכף הרשאות גישה לתוכן תיקיות מוגנות בסיסמה כחלק משכבת ה-Core.
/// </summary>
public interface IFolderTreeService
{
    /// <summary>
    /// אירוע המופעל כאשר מזוהה שינוי במערכת הקבצים של ספריית השיעורים (הוספה/מחיקה/שינוי שם של שיעורים ותיקיות).
    /// </summary>
    event EventHandler? FolderTreeChanged;

    /// <summary>
    /// בונה את עץ כל התיקיות בעומק משתנה.
    /// מסמן תיקיות מוגנות בסיסמה (IsPasswordProtected = true).
    /// עבור תיקיות מוגנות, תוכן הקבצים (Files) אינו נחשף ונשאר ריק מטעמי אבטחה (Backend Invariant).
    /// </summary>
    /// <param name="cancellationToken">אסימון ביטול</param>
    /// <returns>שורש עץ התיקיות</returns>
    Task<FolderNode> GetTreeAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// בונה את עץ כל התיקיות בעומק משתנה עם שליטה על טעינת קבצים (includeFiles).
    /// כאשר includeFiles = false, רשימת ה-Files תהיה ריקה ורק כמות הקבצים (FileCount) תחושב, לביצועים מרביים.
    /// </summary>
    Task<FolderNode> GetTreeAsync(bool includeFiles, CancellationToken cancellationToken = default);

    /// <summary>
    /// מחזיר צומת תיקייה ספציפית כולל רשימת הקבצים המלאה שבה.
    /// אוכף בדיקת סיסמה (EnsureAuthorizedAsync) לפני שליפת הקבצים אם התיקייה מוגנת.
    /// </summary>
    /// <param name="folderPath">נתיב התיקייה (יחסי או מלא)</param>
    /// <param name="password">הסיסמה שהוזנה לצורך גישה (אם נדרשת)</param>
    /// <param name="cancellationToken">אסימון ביטול</param>
    /// <exception cref="Exceptions.UnauthorizedFolderAccessException">נזרקת אם התיקייה מוגנת והסיסמה שגויה/חסרה</exception>
    Task<FolderNode> GetFolderAsync(string folderPath, string? password = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// מחזיר צומת תיקייה ספציפית כולל רשימת הקבצים המלאה שבה, עם אפשרות עקיפת סיסמה עבור מצב מנהל.
    /// </summary>
    Task<FolderNode> GetFolderAsync(string folderPath, string? password, bool bypassPassword, CancellationToken cancellationToken = default);

    /// <summary>
    /// מחזיר את רשימת קובצי השיעורים בתיקייה מסוימת.
    /// אוכף בדיקת סיסמה (EnsureAuthorizedAsync) לפני שליפת הקבצים.
    /// </summary>
    /// <param name="folderPath">נתיב התיקייה (יחסי או מלא)</param>
    /// <param name="password">הסיסמה שהוזנה לצורך גישה (אם נדרשת)</param>
    /// <param name="cancellationToken">אסימון ביטול</param>
    /// <exception cref="Exceptions.UnauthorizedFolderAccessException">נזרקת אם התיקייה מוגנת והסיסמה שגויה/חסרה</exception>
    Task<IReadOnlyList<LessonFile>> GetFilesAsync(string folderPath, string? password = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// מחזיר את רשימת קובצי השיעורים בתיקייה מסוימת עם אפשרות חילוץ רקורסיבי של כל תתי-התיקיות (לצורך העתקה ל-USB).
    /// </summary>
    Task<IReadOnlyList<LessonFile>> GetFilesAsync(string folderPath, string? password, bool recursive, CancellationToken cancellationToken = default);

    /// <summary>
    /// מחזיר מידע על קובץ שיעור ספציפי לפי נתיבו היחסי.
    /// אוכף בדיקת סיסמה של תיקיית האב של הקובץ לפני השליפה.
    /// </summary>
    /// <param name="relativeFilePath">נתיב יחסי לקובץ</param>
    /// <param name="folderPassword">סיסמת התיקייה במידה והיא מוגנת</param>
    /// <param name="cancellationToken">אסימון ביטול</param>
    /// <exception cref="Exceptions.UnauthorizedFolderAccessException">נזרקת אם התיקייה מוגנת והסיסמה שגויה/חסרה</exception>
    Task<LessonFile?> GetFileAsync(string relativeFilePath, string? folderPassword = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// מחפש קובצי שיעור ותיקיות לפי מחרוזת חיפוש, תוך דילוג מלא על תיקיות מוגנות בסיסמה.
    /// </summary>
    Task<SearchTreeResult> SearchAllAsync(string query, CancellationToken cancellationToken = default);

    /// <summary>
    /// מחפש קובצי שיעור לפי מחרוזת חיפוש (סעיף 6.1 בעדכון ארכיטקטורה).
    /// </summary>
    Task<IReadOnlyList<LessonFile>> SearchAsync(string query, CancellationToken cancellationToken = default);

    /// <summary>
    /// יוצר תיקייה חדשה עם אכיפת גבולות מורשים (סעיף 6.2 בעדכון ארכיטקטורה).
    /// </summary>
    Task CreateFolderAsync(string parentPath, string folderName, bool isAdmin, string? allowedUsbRoot = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// משנה שם של קובץ או תיקייה עם אכיפת גבולות מורשים (סעיף 6.2 בעדכון ארכיטקטורה).
    /// </summary>
    Task RenameEntryAsync(string targetPath, string newName, bool isAdmin, string? allowedUsbRoot = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// מוחק קובץ או תיקייה עם אכיפת גבולות מורשים.
    /// </summary>
    Task DeleteEntryAsync(string targetPath, bool isAdmin, string? allowedUsbRoot = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// מאפס את מטמון החיפוש בזיכרון (In-Memory Cache).
    /// </summary>
    void InvalidateSearchCache();
}
