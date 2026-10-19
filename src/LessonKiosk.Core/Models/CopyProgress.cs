namespace LessonKiosk.Core.Models;

/// <summary>
/// דיווח התקדמות עבור עבודת העתקה פעילה, מועבר דרך IProgress ומדווח לממשק ה-Web.
/// </summary>
public class CopyProgress
{
    /// <summary>
    /// מזהה עבודת ההעתקה.
    /// </summary>
    public string JobId { get; set; } = string.Empty;

    /// <summary>
    /// סטטוס העבודה הנוכחי.
    /// </summary>
    public CopyJobStatus Status { get; set; }

    /// <summary>
    /// סוג הפעולה: "download" (הורדה ל-USB) או "upload" (העלאה מקיוסק).
    /// </summary>
    public string CopyMode { get; set; } = "download";

    /// <summary>
    /// שם הקובץ שמועתק כרגע.
    /// </summary>
    public string CurrentFileName { get; set; } = string.Empty;

    /// <summary>
    /// אינדקס הקובץ הנוכחי שמועתק (מבוסס 1, לדוגמה 3 מתוך 10).
    /// </summary>
    public int CurrentFileIndex { get; set; }

    /// <summary>
    /// סך כל הקבצים בעבודה.
    /// </summary>
    public int TotalFiles { get; set; }

    /// <summary>
    /// כמות הבתים שהועתקו מתוך הקובץ הנוכחי.
    /// </summary>
    public long CurrentFileBytesTransferred { get; set; }

    /// <summary>
    /// גודל הקובץ הנוכחי בבתים.
    /// </summary>
    public long CurrentFileTotalBytes { get; set; }

    /// <summary>
    /// סך כל הבתים שהועתקו בכלל העבודה עד כה.
    /// </summary>
    public long TotalBytesTransferred { get; set; }

    /// <summary>
    /// סך כל הבתים המיועדים להעתקה בעבודה.
    /// </summary>
    public long TotalBytes { get; set; }

    /// <summary>
    /// אחוז התקדמות כולל בעבודה (0.0 עד 100.0).
    /// </summary>
    public double PercentOverall => TotalBytes > 0
        ? Math.Clamp(Math.Round((double)TotalBytesTransferred / TotalBytes * 100.0, 1), 0.0, 100.0)
        : 0.0;

    /// <summary>
    /// אחוז התקדמות עבור הקובץ הנוכחי (0.0 עד 100.0).
    /// </summary>
    public double PercentCurrentFile => CurrentFileTotalBytes > 0
        ? Math.Clamp(Math.Round((double)CurrentFileBytesTransferred / CurrentFileTotalBytes * 100.0, 1), 0.0, 100.0)
        : 0.0;

    /// <summary>
    /// מהירות העתקה נוכחית בבתים לשנייה.
    /// </summary>
    public long BytesPerSecond { get; set; }

    /// <summary>
    /// זמן משוער שנותר לסיום כל העבודה בשניות (או null אם המהירות אינה ידועה או 0).
    /// </summary>
    public long? EstimatedSecondsRemaining => (BytesPerSecond > 0 && TotalBytes > TotalBytesTransferred)
        ? (long)Math.Ceiling((double)(TotalBytes - TotalBytesTransferred) / BytesPerSecond)
        : null;

    /// <summary>
    /// הודעה או תיאור טקסטואלי נלווה (אופציונלי).
    /// </summary>
    public string? Message { get; set; }
}
