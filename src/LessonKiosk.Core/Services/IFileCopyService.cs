using LessonKiosk.Core.Models;

namespace LessonKiosk.Core.Services;

/// <summary>
/// שירות הרצת עבודות העתקה עצמאיות ומקבילות (Non-blocking) לכונני USB.
/// מממש כתיבה אטומית, נעילת קבצים יעד, ספר החזקות (Ledger), מניעת כפילויות ואכיפת הרשאות סיסמה.
/// </summary>
public interface IFileCopyService
{
    /// <summary>
    /// אירוע עדכון התקדמות שוטף בריצת עבודות העתקה.
    /// </summary>
    event EventHandler<CopyProgress>? ProgressChanged;

    /// <summary>
    /// אירוע סיום עבודת העתקה (הצלחה, סיום עם שגיאות, ביטול או כשל).
    /// </summary>
    event EventHandler<CopyJob>? JobCompleted;

    /// <summary>
    /// מתחיל עבודת העתקה של רשימת קבצים לכונן יעד באופן א-סינכרוני שאינו חוסם.
    /// </summary>
    /// <param name="targetDrive">אות/נתיב שורש של כונן היעד (לדוגמה: "E:\\")</param>
    /// <param name="files">רשימת זוגות (נתיב מקור מלא, נתיב יעד יחסי בכונן ה-USB)</param>
    /// <param name="folderPassword">סיסמת התיקייה/תיקיות המקור (במידה ומוגנות)</param>
    /// <param name="duplicateAction">פעולת ברירת מחדל במידה וקובץ קיים ביעד</param>
    /// <param name="folderPasswords">מילון סיסמאות אופציונלי (נתיב תיקייה יחסי -> סיסמה) עבור העתקה מרובת תיקיות מוגנות</param>
    /// <param name="destinationFolder">תיקיית יעד ספציפית בתוך תיקיית השיעורים שהועתקו בכונן ה-USB</param>
    /// <returns>אובייקט CopyJob המייצג את העבודה שנוצרה</returns>
    Task<CopyJob> StartCopyJobAsync(
        string targetDrive,
        IReadOnlyList<(string SourcePath, string RelativeDestinationPath)> files,
        string? folderPassword = null,
        DuplicateAction duplicateAction = DuplicateAction.Overwrite,
        IProgress<CopyProgress>? progress = null,
        IReadOnlyDictionary<string, string>? folderPasswords = null,
        string? destinationFolder = null,
        string? allowedSourceRoot = null,
        string? overrideManagedDestFolderName = null);

    /// <summary>
    /// מתחיל עבודת העתקה של תיקייה שלמה על כל תוכנה ותתי-תיקיותיה לכונן יעד.
    /// </summary>
    /// <param name="sourceFolderPath">נתיב מלא או יחסי של תיקיית המקור</param>
    /// <param name="targetDrive">אות/נתיב שורש של כונן היעד</param>
    /// <param name="relativeTargetRoot">נתיב יעד יחסי בכונן ה-USB</param>
    /// <param name="folderPassword">סיסמת התיקייה המקורית (במידה ומוגנת)</param>
    /// <param name="duplicateAction">פעולת ברירת מחדל לקבצים קיימים</param>
    /// <param name="progress">ערוץ דיווח התקדמות אופציונלי</param>
    Task<CopyJob> StartCopyFolderJobAsync(
        string sourceFolderPath,
        string targetDrive,
        string relativeTargetRoot = "",
        string? folderPassword = null,
        DuplicateAction duplicateAction = DuplicateAction.Overwrite,
        IProgress<CopyProgress>? progress = null);

    /// <summary>
    /// מצרף רשימת קבצים נוספת לעבודת העתקה פעילה קיימת באופן Thread-Safe.
    /// במידה והעבודה המבוקשת כבר הסתיימה או לא נמצאה, מתחילה עבודת העתקה חדשה לכונן היעד.
    /// </summary>
    /// <param name="jobId">מזהה העבודה הפעילה (אופציונלי)</param>
    /// <param name="targetDrive">אות/נתיב כונן היעד</param>
    /// <param name="files">רשימת זוגות (נתיב מקור, נתיב יעד יחסי)</param>
    /// <param name="folderPassword">סיסמת תיקייה אופציונלית</param>
    /// <param name="folderPasswords">מילון סיסמאות תיקיות מוגנות</param>
    /// <param name="destinationFolder">תיקיית יעד ספציפית בתוך כונן ה-USB</param>
    /// <param name="duplicateAction">פעולת ברירת מחדל לקבצים קיימים</param>
    /// <returns>אובייקט CopyJob המעודכן</returns>
    Task<CopyJob> AppendFilesToJobAsync(
        string? jobId,
        string targetDrive,
        IReadOnlyList<(string SourcePath, string RelativeDestinationPath)> files,
        string? folderPassword = null,
        IReadOnlyDictionary<string, string>? folderPasswords = null,
        string? destinationFolder = null,
        DuplicateAction duplicateAction = DuplicateAction.Overwrite,
        string? allowedSourceRoot = null,
        string? overrideManagedDestFolderName = null);

    /// <summary>
    /// מבטל עבודת העתקה פעילה. מוחק את הקובץ החלקי הפעיל ומשחרר את השטח השמור ב-Ledger.
    /// </summary>
    /// <param name="jobId">מזהה העבודה</param>
    /// <returns>true אם העבודה בוטלה, false אם לא נמצאה או שכבר הסתיימה</returns>
    bool CancelJob(string jobId);

    /// <summary>
    /// מחזיר את רשימת כל העבודות הפעילות כרגע.
    /// </summary>
    IReadOnlyList<CopyJob> GetActiveJobs();

    /// <summary>
    /// מחזיר עבודה לפי המזהה שלה.
    /// </summary>
    CopyJob? GetJob(string jobId);

    /// <summary>
    /// מחזיר (ויוצר אם אינה קיימת) את תיקיית היעד המוגדרת ב-USB עבור שיעורים שהועתקו (סעיף 7 בעדכון ארכיטקטורה).
    /// </summary>
    /// <param name="targetDrive">אות הכונן או נתיב השורש של כונן היעד (למשל: "E:\\")</param>
    /// <param name="cancellationToken">טוקן ביטול</param>
    /// <returns>הנתיב המוחלט של התיקייה המנוהלת ב-USB</returns>
    Task<string> ResolveDestinationFolderAsync(string targetDrive, CancellationToken cancellationToken = default);

    /// <summary>
    /// מחזיר (ויוצר אם אינה קיימת) תיקיית יעד מנוהלת ב-USB עם שם תיקייה חלופי (למשל "פרי עץ חיים").
    /// </summary>
    Task<string> ResolveDestinationFolderAsync(string targetDrive, string? overrideDestFolderName, CancellationToken cancellationToken = default);

    /// <summary>
    /// מחזיר (ויוצר אם אינה קיימת) את תיקיית היעד המוגדרת ב-USB עבור שיעורים שהועתקו.
    /// </summary>
    Task<string> ResolveDestinationFolderAsync(UsbDriveInfo driveInfo, CancellationToken cancellationToken = default);

    /// <summary>
    /// מעתיק קובץ יחיד באופן א-סינכרוני עם דיווח התקדמות שוטף, מהירות וזמן נותר דרך אירוע ProgressChanged.
    /// משמש להעלאת קבצים מכונן USB למערכת (Request Upload) ללא שכפול קוד.
    /// </summary>
    /// <param name="sourceFilePath">נתיב קובץ המקור</param>
    /// <param name="destinationFilePath">נתיב קובץ היעד</param>
    /// <param name="displayFileName">שם הקובץ לתצוגה</param>
    /// <param name="cancellationToken">טוקן ביטול</param>
    Task CopySingleFileAsync(
        string sourceFilePath,
        string destinationFilePath,
        string? displayFileName = null,
        CancellationToken cancellationToken = default);
}
