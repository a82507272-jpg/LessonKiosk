namespace LessonKiosk.Core.Services;

/// <summary>
/// ממשק שירות לניהול ואספקת נתיב ספריית השיעורים הראשית במערכת.
/// מאפשר הגדרה דינמית של השורש, עדכון הגדרות הסיסמה ואכיפת גבולות גישה.
/// </summary>
public interface ILessonsPathProvider
{
    /// <summary>
    /// נתיב ספריית השיעורים הנוכחי במערכת (ברירת מחדל: data/lessons).
    /// </summary>
    string CurrentLessonsRoot { get; }

    /// <summary>
    /// מעדכן את נתיב ספריית השיעורים לנתיב חדש.
    /// הפעולה מאמתת את הנתיב, יוצרת את התיקייה במידת הצורך, מעדכנת את סיסמאות התיקיות
    /// (התאמת תיקיות קיימות והסרת תיקיות שאינן רלוונטיות עוד), שומרת את התצורה ומפעילה אירוע עדכון.
    /// </summary>
    Task<LessonsRootUpdateResult> UpdateLessonsRootAsync(string newRootPath, CancellationToken cancellationToken = default);

    /// <summary>
    /// אירוע המופעל כאשר נתיב ספריית השיעורים משתנה.
    /// </summary>
    event Action<string>? LessonsRootChanged;
}

/// <summary>
/// תוצאת עדכון נתיב ספריית השיעורים הראשית.
/// </summary>
public class LessonsRootUpdateResult
{
    public bool Success { get; set; }
    public string PreviousRoot { get; set; } = string.Empty;
    public string NewRoot { get; set; } = string.Empty;
    public int PasswordsPreserved { get; set; }
    public int PasswordsRemapped { get; set; }
    public int PasswordsRemoved { get; set; }
    public string? ErrorMessage { get; set; }
}

/// <summary>
/// מימוש פשוט של ILessonsPathProvider המיועד לבדיקות יחידה או סביבות ללא קובץ תצורה מלא.
/// </summary>
public class SimpleLessonsPathProvider : ILessonsPathProvider
{
    private string _root;
    public string CurrentLessonsRoot => _root;
    public event Action<string>? LessonsRootChanged;

    public SimpleLessonsPathProvider(string root)
    {
        _root = Path.GetFullPath(root);
    }

    public Task<LessonsRootUpdateResult> UpdateLessonsRootAsync(string newRootPath, CancellationToken cancellationToken = default)
    {
        string old = _root;
        _root = Path.GetFullPath(newRootPath);
        LessonsRootChanged?.Invoke(_root);
        return Task.FromResult(new LessonsRootUpdateResult
        {
            Success = true,
            PreviousRoot = old,
            NewRoot = _root
        });
    }
}
