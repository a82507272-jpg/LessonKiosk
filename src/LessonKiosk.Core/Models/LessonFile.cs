namespace LessonKiosk.Core.Models;

/// <summary>
/// מייצג קובץ שיעור שמע בודד במערכת.
/// </summary>
public class LessonFile
{
    /// <summary>
    /// שם הקובץ כולל סיומת (לדוגמה: "01-שיעור-ראשון.mp3").
    /// </summary>
    public string FileName { get; set; } = string.Empty;

    /// <summary>
    /// נתיב יחסי מתיקיית השורש של השיעורים (לדוגמה: "גיטרה/2026/01-שיעור-ראשון.mp3").
    /// </summary>
    public string RelativePath { get; set; } = string.Empty;

    /// <summary>
    /// נתיב מוחלט לקובץ במערכת הקבצים.
    /// </summary>
    public string FullPath { get; set; } = string.Empty;

    /// <summary>
    /// גודל הקובץ בבתים (Bytes).
    /// </summary>
    public long SizeBytes { get; set; }

    /// <summary>
    /// סיומת הקובץ (לדוגמה: ".mp3", ".wav").
    /// </summary>
    public string FileExtension { get; set; } = string.Empty;

    /// <summary>
    /// מועד שינוי אחרון של הקובץ בדיסק.
    /// </summary>
    public DateTimeOffset LastModified { get; set; }

    /// <summary>
    /// משך זמן השמע (אופציונלי).
    /// </summary>
    public TimeSpan? Duration { get; set; }

    /// <summary>
    /// מחרוזת מעוצבת וקריאה של משך זמן השמע (לדוגמה: "05:42" או "--").
    /// </summary>
    public string FormattedDuration => Duration.HasValue ? LessonKiosk.Core.Utilities.AudioDurationHelper.FormatDuration(Duration.Value) : "--";

    /// <summary>
    /// מחרוזת מעוצבת וקריאה של גודל הקובץ (לדוגמה: "15.4 MB").
    /// </summary>
    public string FormattedSize => FormatBytes(SizeBytes);

    private static string FormatBytes(long bytes)
    {
        string[] suffixes = ["B", "KB", "MB", "GB", "TB"];
        int counter = 0;
        decimal number = bytes;
        while (Math.Round(number / 1024) >= 1 && counter < suffixes.Length - 1)
        {
            number /= 1024;
            counter++;
        }
        return $"{number:n1} {suffixes[counter]}";
    }
}
