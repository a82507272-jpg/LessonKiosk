using LessonKiosk.Core.Exceptions;

namespace LessonKiosk.Core.Services;

/// <summary>
/// שירות ניהול סיסמאות לתיקיות ואימות הרשאות גישה (שכבת ה-Core).
/// </summary>
public interface IFolderPasswordService
{
    /// <summary>
    /// אירוע המופעל כאשר חל שינוי בהגדרות הסיסמה או בנעילת תיקיות.
    /// </summary>
    event Action? PasswordSettingsChanged;

    /// <summary>
    /// מאמת הרשאת גישה לתיקייה.
    /// אם התיקייה מוגנת בסיסמה והסיסמה שסופקה שגויה או חסרה - נזרקת UnauthorizedFolderAccessException.
    /// אם התיקייה אינה מוגנת - הפעולה מסתיימת בהצלחה.
    /// </summary>
    /// <param name="folderPath">נתיב התיקייה (מלא או יחסי)</param>
    /// <param name="providedPassword">הסיסמה שהזין המשתמש (או null/ריק)</param>
    /// <param name="cancellationToken">אסימון ביטול</param>
    /// <exception cref="UnauthorizedFolderAccessException">נזרקת כאשר הסיסמה אינה תקינה</exception>
    Task EnsureAuthorizedAsync(string folderPath, string? providedPassword, CancellationToken cancellationToken = default);

    /// <summary>
    /// בודק האם תיקייה מוגדרת כמוגנת בסיסמה (או תיקיית אב שלה).
    /// </summary>
    Task<bool> IsFolderProtectedAsync(string folderPath, CancellationToken cancellationToken = default);

    /// <summary>
    /// מאמת האם הסיסמה שסופקה תואמת לסיסמת התיקייה המוגנת.
    /// מחזיר true אם התיקייה אינה מוגנת, או אם הוגדרה סיסמה והסיסמה נכונה.
    /// מחזיר false אם התיקייה מוגנת והסיסמה שגויה/חסרה.
    /// </summary>
    Task<bool> VerifyPasswordAsync(string folderPath, string? password, CancellationToken cancellationToken = default);

    /// <summary>
    /// מגדיר סיסמה חדשה לתיקייה. הסיסמה נשמרת בגיבוב מאובטח (PBKDF2-SHA256) ולא בטקסט גלוי.
    /// </summary>
    Task SetFolderPasswordAsync(string folderPath, string password, CancellationToken cancellationToken = default);

    /// <summary>
    /// מסיר הגנת סיסמה מתיקייה.
    /// </summary>
    Task RemoveFolderPasswordAsync(string folderPath, CancellationToken cancellationToken = default);

    /// <summary>
    /// מחזיר רשימה של כל הנתיבים המוגנים בסיסמה במערכת.
    /// </summary>
    Task<IReadOnlyList<string>> GetProtectedFolderPathsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// מעדכן את נתיב השורש של ספריית השיעורים.
    /// מבצע התאמה אוטומטית (Remap) של תיקיות מוגנות הנמצאות בנתיב החדש,
    /// ומוחק הפניות לתיקיות שכבר אינן רלוונטיות או שאינן קיימות בנתיב החדש.
    /// </summary>
    /// <returns>סטטיסטיקה של מספר הסיסמאות שנשמרו, הותאמו והוסרו</returns>
    Task<(int preserved, int remapped, int removed)> UpdateLessonsRootAsync(string oldRootPath, string newRootPath, CancellationToken cancellationToken = default);

    /// <summary>
    /// מגדיר או מעדכן את סיסמת/קוד התוכן והבקשות המאוחד (Unified Content & Requests PIN).
    /// </summary>
    Task SetUnifiedContentPasswordAsync(string newPassword, CancellationToken cancellationToken = default);

    /// <summary>
    /// מאמת האם הסיסמה שסופקה תואמת לסיסמת התוכן והבקשות המאוחדת.
    /// </summary>
    Task<bool> VerifyContentPasswordAsync(string password, CancellationToken cancellationToken = default);

    /// <summary>
    /// נועל תיקייה תחת סיסמת התוכן המאוחדת של העמדה ללא צורך בהזנת סיסמה נפרדת.
    /// </summary>
    Task ProtectFolderAsync(string folderPath, CancellationToken cancellationToken = default);
}
