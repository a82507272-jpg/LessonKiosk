using System.Text.Json;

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
    /// האם הפקודה דורשת הרשאת מנהל (נחסמת אם המערכת במצב קיוסק).
    /// </summary>
    bool RequiresAdmin { get; }

    /// <summary>
    /// ביצוע הפקודה.
    /// </summary>
    Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default);
}
