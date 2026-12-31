using System.IO;

namespace LessonKiosk.Core;

/// <summary>
/// מגדיר ומנהל את נתיבי ברירת המחדל של נתוני האפליקציה ב-LocalAppData.
/// מרכז את כל נתיבי ה-Data (קונפיג, יומנים, בקשות ושיעורים) כך שלא יהיו תלויים במיקום קובץ ההרצה של התוכנה.
/// </summary>
public static class AppDataPaths
{
    public const string AppFolderName = "LessonKiosk";
    public const string DataFolderName = "data";

    /// <summary>
    /// מחזיר את נתיב הבסיס של התוכנה ב-LocalAppData.
    /// למשל: C:\Users\<User>\AppData\Local\LessonKiosk
    /// </summary>
    public static string GetAppBaseDirectory()
    {
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(localAppData, AppFolderName);
    }

    /// <summary>
    /// מחזיר את נתיב ספריית הנתונים הראשית (data).
    /// למשל: C:\Users\<User>\AppData\Local\LessonKiosk\data
    /// </summary>
    public static string GetDefaultDataDirectory()
    {
        return Path.Combine(GetAppBaseDirectory(), DataFolderName);
    }

    /// <summary>
    /// מחזיר את נתיב תיקיית ההגדרות (config).
    /// </summary>
    public static string GetDefaultConfigDirectory()
    {
        return Path.Combine(GetDefaultDataDirectory(), "config");
    }

    /// <summary>
    /// מחזיר את נתיב תיקיית השיעורים ברירת המחדל (lessons).
    /// </summary>
    public static string GetDefaultLessonsDirectory()
    {
        return Path.Combine(GetDefaultDataDirectory(), "lessons");
    }

    /// <summary>
    /// מחזיר את נתיב תיקיית "פרי עץ חיים" ברירת המחדל (pri-etz-chaim).
    /// </summary>
    public static string GetDefaultPriEtzChaimDirectory()
    {
        return Path.Combine(GetDefaultDataDirectory(), "pri-etz-chaim");
    }

    /// <summary>
    /// מחזיר את נתיב תיקיית הבקשות הממתינות (pending).
    /// </summary>
    public static string GetDefaultPendingDirectory()
    {
        return Path.Combine(GetDefaultDataDirectory(), "pending");
    }

    /// <summary>
    /// מחזיר את נתיב תיקיית היומנים (logs).
    /// </summary>
    public static string GetDefaultLogsDirectory()
    {
        return Path.Combine(GetDefaultDataDirectory(), "logs");
    }

    /// <summary>
    /// מחזיר נתיב מלא לקובץ תצורה ספציפי תחת תיקיית ה-config.
    /// </summary>
    public static string GetDefaultConfigPath(string fileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        return Path.Combine(GetDefaultConfigDirectory(), fileName);
    }
}
