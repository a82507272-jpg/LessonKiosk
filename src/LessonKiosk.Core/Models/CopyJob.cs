namespace LessonKiosk.Core.Models;

/// <summary>
/// סטטוס ריצת עבודת העתקה.
/// </summary>
public enum CopyJobStatus
{
    Queued,
    Running,
    Completed,
    CompletedWithErrors,
    Cancelled,
    Faulted
}

/// <summary>
/// סטטוס העתקה עבור קובץ בודד בתוך עבודת ההעתקה.
/// </summary>
public enum CopyFileStatus
{
    Pending,
    Copying,
    Completed,
    Skipped,
    Failed
}

/// <summary>
/// מייצג פריט קובץ בודד המיועד להעתקה במסגרת עבודת העתקה.
/// </summary>
public class CopyFileItem
{
    /// <summary>
    /// נתיב מקור מלא של הקובץ בדיסק העמדה.
    /// </summary>
    public string SourcePath { get; set; } = string.Empty;

    /// <summary>
    /// נתיב יחסי בכונן היעד (כולל מבנה תיקיות).
    /// </summary>
    public string RelativeDestinationPath { get; set; } = string.Empty;

    /// <summary>
    /// נתיב יעד סופי מלא בכונן ה-USB.
    /// </summary>
    public string DestinationPath { get; set; } = string.Empty;

    /// <summary>
    /// גודל הקובץ בבתים.
    /// </summary>
    public long SizeBytes { get; set; }

    /// <summary>
    /// כמות הבתים שהועתקו בפועל עבור קובץ זה.
    /// </summary>
    public long BytesTransferred { get; set; }

    /// <summary>
    /// סטטוס העתקת הקובץ הבודד.
    /// </summary>
    public CopyFileStatus Status { get; set; } = CopyFileStatus.Pending;

    /// <summary>
    /// הודעת שגיאה במידה וההעתקה נכשלה.
    /// </summary>
    public string? ErrorMessage { get; set; }
}

/// <summary>
/// מייצג יחידת עבודת העתקה שלמה (קובץ בודד, מספר קבצים או תיקייה שלמה) לכונן יעד ספציפי.
/// </summary>
public class CopyJob
{
    /// <summary>
    /// מזהה ייחודי של העבודה (משמש גם לתיקיית העבודה האטומית .tmp/{Id}/).
    /// </summary>
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>
    /// אות הכונן או נתיב השורש של כונן ה-USB היעד (לדוגמה: "E:\\").
    /// </summary>
    public string TargetDrive { get; set; } = string.Empty;

    /// <summary>
    /// תיקיית היעד המוגדרת עבור עבודה זו בכונן ה-USB.
    /// </summary>
    public string? DestinationFolder { get; set; }

    private readonly object _itemsLock = new();

    /// <summary>
    /// אובייקט נעילה לסנכרון גישה בטוחה לרשימת הפריטים.
    /// </summary>
    public object SyncRoot => _itemsLock;

    /// <summary>
    /// רשימת כל הקבצים המיועדים להעתקה בעבודה זו.
    /// </summary>
    public List<CopyFileItem> Items { get; set; } = [];

    /// <summary>
    /// סטטוס העבודה הכולל.
    /// </summary>
    public CopyJobStatus Status { get; set; } = CopyJobStatus.Queued;

    /// <summary>
    /// סך כל גודל הקבצים בעבודה זו בבתים.
    /// </summary>
    public long TotalBytes
    {
        get
        {
            lock (_itemsLock)
            {
                return Items.Sum(i => i.SizeBytes);
            }
        }
    }

    /// <summary>
    /// סך כל הבתים שהועתקו עד כה בכל הקבצים בעבודה.
    /// </summary>
    public long BytesTransferred
    {
        get
        {
            lock (_itemsLock)
            {
                return Items.Sum(i => i.BytesTransferred);
            }
        }
    }

    /// <summary>
    /// סך כל הקבצים בעבודה זו.
    /// </summary>
    public int TotalFiles
    {
        get
        {
            lock (_itemsLock)
            {
                return Items.Count;
            }
        }
    }

    /// <summary>
    /// מספר הקבצים שהעתקתם הושלמה בהצלחה.
    /// </summary>
    public int FilesCompleted
    {
        get
        {
            lock (_itemsLock)
            {
                return Items.Count(i => i.Status == CopyFileStatus.Completed);
            }
        }
    }

    /// <summary>
    /// מספר הקבצים שנכשלו בהעתקה.
    /// </summary>
    public int FilesFailed
    {
        get
        {
            lock (_itemsLock)
            {
                return Items.Count(i => i.Status == CopyFileStatus.Failed);
            }
        }
    }

    /// <summary>
    /// מספר הקבצים שדולגו (למשל עקב קובץ קיים והחלטת Skip).
    /// </summary>
    public int FilesSkipped
    {
        get
        {
            lock (_itemsLock)
            {
                return Items.Count(i => i.Status == CopyFileStatus.Skipped);
            }
        }
    }

    /// <summary>
    /// מוסיף פריטים חדשים לעבודה באופן מסונכרן.
    /// </summary>
    public void AddItems(IEnumerable<CopyFileItem> newItems)
    {
        lock (_itemsLock)
        {
            Items.AddRange(newItems);
        }
    }

    /// <summary>
    /// שולף פריט במיקום מסוים באופן מסונכרן.
    /// </summary>
    public CopyFileItem? GetItem(int index)
    {
        lock (_itemsLock)
        {
            return (index >= 0 && index < Items.Count) ? Items[index] : null;
        }
    }

    /// <summary>
    /// מחזיר תמונת מצב של פריטי העבודה.
    /// </summary>
    public List<CopyFileItem> GetItemsSnapshot()
    {
        lock (_itemsLock)
        {
            return [.. Items];
        }
    }

    /// <summary>
    /// מחזיר סך כל בתים של פריטים שטרם הושלמו (Pending) באופן מסונכרן וללא שכפול רשימה.
    /// </summary>
    public long GetRemainingPendingBytes()
    {
        lock (_itemsLock)
        {
            return Items
                .Where(it => it.Status == CopyFileStatus.Pending)
                .Sum(it => it.SizeBytes);
        }
    }

    /// <summary>
    /// מועד יצירת העבודה.
    /// </summary>
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// מועד תחילת ביצוע ההעתקה בפועל.
    /// </summary>
    public DateTimeOffset? StartedAt { get; set; }

    /// <summary>
    /// מועד סיום העבודה (הצלחה, ביטול או שגיאה).
    /// </summary>
    public DateTimeOffset? CompletedAt { get; set; }

    /// <summary>
    /// הודעת שגיאה כללית במידה והעבודה עברה ל-Faulted.
    /// </summary>
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// האם העבודה עדיין פעילה (בתור או בריצה).
    /// </summary>
    public bool IsActive => Status is CopyJobStatus.Queued or CopyJobStatus.Running;
}
