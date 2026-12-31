using System.Text.Json;
using LessonKiosk.Enforcement;

namespace LessonKiosk.Presentation.WebBridge;

/// <summary>
/// ממשק פקודת תקשורת מ-Web (JS) ל-C#.
/// </summary>
public interface IWebCommand
{
    /// <summary>
    /// שם הפעולה (Action) המזוהה מה-JS (למשל "getFolderTree", "startCopy").
    /// </summary>
    string Action { get; }

    /// <summary>
    /// האם הפקודה דורשת הרשאת מנהל מלא (נחסמת אם המערכת אינה במצב FullAdmin).
    /// </summary>
    bool RequiresAdmin { get; }

    /// <summary>
    /// רמת התפקיד המינימלית הנדרשת להרצת הפקודה (ברירת מחדל נגזרת מ-RequiresAdmin).
    /// </summary>
    AdminRole RequiredRole => RequiresAdmin ? AdminRole.FullAdmin : AdminRole.None;

    /// <summary>
    /// ביצוע הפקודה.
    /// </summary>
    Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default);
}
