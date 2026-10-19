namespace LessonKiosk.Core.Services;

/// <summary>
/// מרשם נעילות נתיב יעד (per-drive / per-file).
/// מבטיח ששתי עבודות העתקה מקבילות לא יכתבו לאותו קובץ יעד בו-זמנית.
/// שאר הקבצים בעבודות השונות ממשיכים לרוץ במקביל ללא המתנה.
/// </summary>
public interface IDestinationLockRegistry
{
    /// <summary>
    /// מבקש נעילה בלעדית עבור נתיב קובץ יעד.
    /// במידה והקובץ כבר נעול ע"י עבודה אחרת, ממתין עד לשחרורו (או לביטול).
    /// </summary>
    /// <param name="targetFilePath">נתיב קובץ היעד המלא</param>
    /// <param name="cancellationToken">אסימון ביטול</param>
    /// <returns>אובייקט IDisposable אשר עם סגירתו (Dispose) משחרר את הנעילה על הקובץ</returns>
    Task<IDisposable> AcquireLockAsync(string targetFilePath, CancellationToken cancellationToken = default);

    /// <summary>
    /// בודק האם נתיב קובץ יעד נעול כרגע.
    /// </summary>
    bool IsLocked(string targetFilePath);
}
