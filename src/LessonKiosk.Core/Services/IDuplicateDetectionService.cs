namespace LessonKiosk.Core.Services;

/// <summary>
/// החלטת טיפול בקובץ כפול ביעד.
/// </summary>
public enum DuplicateAction
{
    /// <summary>
    /// דילוג על הקובץ (לא מועתק).
    /// </summary>
    Skip,

    /// <summary>
    /// דריסת הקובץ הקיים ביעד.
    /// </summary>
    Overwrite,

    /// <summary>
    /// שמירת הקובץ כעותק נוסף עם שם ייחודי (לדוגמה: "שיעור (1).mp3").
    /// </summary>
    KeepBoth
}

/// <summary>
/// תוצאת בדיקת כפילות קובץ ביעד.
/// </summary>
public class DuplicateCheckResult
{
    /// <summary>
    /// האם הקובץ קיים כבר ביעד.
    /// </summary>
    public bool Exists { get; set; }

    /// <summary>
    /// האם גודל הקובץ ביעד זהה לחלוטין לגודל קובץ המקור.
    /// </summary>
    public bool HasSameSize { get; set; }

    /// <summary>
    /// האם ה-Hash (SHA256) של שני הקבצים זהה (אותו תוכן מדויק).
    /// </summary>
    public bool HasSameContent { get; set; }

    /// <summary>
    /// נתיב היעד המוצע במקרה של שמירה כעותק נוסף (KeepBoth).
    /// </summary>
    public string SuggestedAlternativePath { get; set; } = string.Empty;
}

/// <summary>
/// שירות זיהוי והשוואת קבצים כפולים בכונן היעד.
/// </summary>
public interface IDuplicateDetectionService
{
    /// <summary>
    /// בודק האם קובץ היעד כבר קיים, ומשווה גדלים ותוכן.
    /// </summary>
    Task<DuplicateCheckResult> CheckDuplicateAsync(string sourceFilePath, string targetFilePath, CancellationToken cancellationToken = default);

    /// <summary>
    /// מחשב נתיב קובץ ייחודי שאינו קיים בדיסק על ידי הוספת מונה (1), (2) וכו'.
    /// </summary>
    string GenerateUniqueFilePath(string targetFilePath);
}
