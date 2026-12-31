namespace LessonKiosk.Core.Services;

/// <summary>
/// ממשק שירות ניהול סיסמת מנהל המערכת עם גיבוב PBKDF2.
/// </summary>
public interface IAdminPasswordService
{
    /// <summary>
    /// אימות סיסמת המנהל מול הגיבוב המאובטח בקובץ התצורה.
    /// </summary>
    Task<bool> VerifyAdminPasswordAsync(string password, CancellationToken cancellationToken = default);

    /// <summary>
    /// עדכון סיסמת המנהל (נשמרת מגובבת).
    /// </summary>
    Task SetAdminPasswordAsync(string newPassword, CancellationToken cancellationToken = default);

    /// <summary>
    /// בדיקה האם סיסמת המנהל עדיין מוגדרת כסיסמת ברירת המחדל ("admin").
    /// </summary>
    Task<bool> IsDefaultPasswordInUseAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// אימות סיסמת אחראי "פרי עץ חיים" (מחזיר false אם הסיסמה מושבתת/לא מוגדרת).
    /// </summary>
    Task<bool> VerifyPriEtzChaimPasswordAsync(string password, CancellationToken cancellationToken = default);

    /// <summary>
    /// בדיקה האם הוגדרה סיסמת אחראי "פרי עץ חיים".
    /// </summary>
    Task<bool> HasPriEtzChaimPasswordAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// הגדרת או עדכון סיסמת אחראי "פרי עץ חיים". העברת null או מחרוזת ריקה משביתה את הסיסמה.
    /// </summary>
    Task SetPriEtzChaimPasswordAsync(string? newPassword, CancellationToken cancellationToken = default);
}
