using System.Text.Json.Serialization;

namespace LessonKiosk.Core.Models;

/// <summary>
/// מייצג צומת תיקייה בעץ התיקיות ההיררכי בעומק משתנה.
/// </summary>
public class FolderNode
{
    /// <summary>
    /// שם התיקייה בלבד (לדוגמה: "2026").
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// נתיב יחסי מתיקיית השורש של השיעורים (לדוגמה: "גיטרה/2026").
    /// </summary>
    public string RelativePath { get; set; } = string.Empty;

    /// <summary>
    /// נתיב מלא במערכת הקבצים.
    /// </summary>
    public string FullPath { get; set; } = string.Empty;

    /// <summary>
    /// האם התיקייה מוגנת בסיסמה.
    /// שים לב: לפי אפיון הארכיטקטורה, הגנת סיסמה היא Invariant של ה-Backend.
    /// אם תיקייה מוגנת, רשימת ה-Files שלה תוחזר רק לאחר אימות סיסמה תקין.
    /// </summary>
    public bool IsPasswordProtected { get; set; }

    /// <summary>
    /// תתי-תיקיות המוכלות בתיקייה זו.
    /// </summary>
    public List<FolderNode> SubFolders { get; set; } = [];

    /// <summary>
    /// קובצי השיעורים הנמצאים ישירות בתיקייה זו.
    /// </summary>
    public List<LessonFile> Files { get; set; } = [];

    /// <summary>
    /// כמות קבצים ישירה בתיקייה זו בלבד (ללא רקורסיה, לתצוגה מהירה ב-UI).
    /// </summary>
    public int FileCount { get; set; }

    /// <summary>
    /// גודל מצטבר (בבתים) מתוך אינדקס הרקע עבור תיקייה לא מוגנת, או null אם טרם אונדקס / תיקייה מוגנת.
    /// </summary>
    public long? IndexedSizeBytes { get; set; }

    /// <summary>
    /// כמות קבצים מצטברת מתוך אינדקס הרקע עבור תיקייה לא מוגנת, או null אם טרם אונדקס / תיקייה מוגנת.
    /// </summary>
    public int? IndexedFileCount { get; set; }

    /// <summary>
    /// כמות כוללת של קבצים בתיקייה זו ובתתי-התיקיות שלה באופן רקורסיבי.
    /// שים לב: מסומן ב-JsonIgnore כדי למנוע רקורסיית ענק בריצת סיריאליזציה ל-Web.
    /// </summary>
    [JsonIgnore]
    public int TotalFileCount => Files.Count + SubFolders.Sum(f => f.TotalFileCount);

    /// <summary>
    /// סך כל גודל הקבצים (בבתים) בתיקייה זו ובתתי-התיקיות שלה באופן רקורסיבי.
    /// שים לב: מסומן ב-JsonIgnore כדי למנוע רקורסיית ענק בריצת סיריאליזציה ל-Web.
    /// </summary>
    [JsonIgnore]
    public long TotalSizeBytes => Files.Sum(f => f.SizeBytes) + SubFolders.Sum(f => f.TotalSizeBytes);
}
