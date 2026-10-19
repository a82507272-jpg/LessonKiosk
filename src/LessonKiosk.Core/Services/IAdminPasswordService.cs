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
}
