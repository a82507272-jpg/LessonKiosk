using System.IO;

namespace LessonKiosk.Core;

/// <summary>
/// מנהל את קובץ האיתות ליציאה לתחזוקה (maintenance_exit.signal)
/// לצורך סנכרון מסודר בין תהליך האפליקציה (LessonKiosk.App) לבין תהליך הניטור (LessonKiosk.Watchdog).
/// </summary>
public static class MaintenanceSignal
{
    public const string SignalFileName = "maintenance_exit.signal";
    internal static string? CustomDirectoryOverride { get; set; }

    /// <summary>
    /// מחזיר את הנתיב המלא לקובץ האיתות.
    /// </summary>
    public static string GetSignalFilePath()
    {
        string logsDir = CustomDirectoryOverride ?? AppDataPaths.GetDefaultLogsDirectory();
        return Path.Combine(logsDir, SignalFileName);
    }

    /// <summary>
    /// יוצר את קובץ האיתות עם קוד היציאה וסיבת היציאה.
    /// נקרא לפני סגירת התוכנה לצורך תחזוקה.
    /// </summary>
    public static void CreateSignal(int exitCode = 100, string? reason = null)
    {
        try
        {
            string filePath = GetSignalFilePath();
            string dir = Path.GetDirectoryName(filePath)!;
            Directory.CreateDirectory(dir);
            File.WriteAllText(filePath, $"ExitCode={exitCode};Reason={reason};Timestamp={DateTime.UtcNow:O}");
        }
        catch
        {
            // Fail safely: אין להכשיל את הסגירה במקרה של שגיאת קובץ
        }
    }

    /// <summary>
    /// בודק האם קיים קובץ איתות, ואם כן - קורא את קוד היציאה ומוחק את הקובץ.
    /// נקרא ע"י ה-Watchdog בעת זיהוי סיום תהליך.
    /// </summary>
    public static bool CheckAndClearSignal(out int exitCode)
    {
        exitCode = 100;
        try
        {
            string filePath = GetSignalFilePath();
            if (File.Exists(filePath))
            {
                try
                {
                    string content = File.ReadAllText(filePath);
                    foreach (var part in content.Split(';'))
                    {
                        if (part.StartsWith("ExitCode=", StringComparison.OrdinalIgnoreCase) &&
                            int.TryParse(part["ExitCode=".Length..], out int code))
                        {
                            exitCode = code;
                        }
                    }
                }
                catch { }

                try
                {
                    File.Delete(filePath);
                }
                catch { }

                return true;
            }
        }
        catch { }

        return false;
    }

    /// <summary>
    /// מוחק את קובץ האיתות אם הוא קיים.
    /// נקרא בכל עלייה/הפעלה של האפליקציה או ה-Watchdog כדי למנוע השפעה של קובץ ישן.
    /// </summary>
    public static void ClearSignal()
    {
        try
        {
            string filePath = GetSignalFilePath();
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }
        }
        catch
        {
            // Fail safely
        }
    }
}
