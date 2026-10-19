namespace LessonKiosk.Core.Extensibility;

/// <summary>
/// נקודת הרחבה (Hook) עתידית עבור מנוע סינון רעשים מבוסס AI מקומי.
/// </summary>
public interface INoiseReductionEngine
{
    /// <summary>
    /// בודק האם סינון רעשים אוטומטי מופעל עבור תיקיית היעד.
    /// </summary>
    bool IsEnabledForFolder(string folderPath);

    /// <summary>
    /// מעבד קובץ שמע ומחזיר את נתיב הקובץ המעובד (הנקי מרעשים).
    /// </summary>
    Task<string> ProcessAsync(string sourceFilePath);
}

/// <summary>
/// מימוש ברירת מחדל ריק (Null Object Pattern) עבור נקודת ההרחבה.
/// מחזיר את קובץ המקור ללא שינוי וללא תלות בספריות חיצוניות.
/// </summary>
public class NullNoiseReductionEngine : INoiseReductionEngine
{
    public bool IsEnabledForFolder(string folderPath) => false;

    public Task<string> ProcessAsync(string sourceFilePath) => Task.FromResult(sourceFilePath);
}
