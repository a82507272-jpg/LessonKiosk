namespace LessonKiosk.Core.Models;

/// <summary>
/// תצורת עיצוב וטקסטים של האפליקציה (ניתנת לעריכה מממשק הניהול ללא צורך בהידור מחדש - סעיף 11 באפיון).
/// </summary>
public class AppDesignConfig
{
    /// <summary>
    /// שם המוסד/סטודיו (מוצג במסך הפתיחה ובכותרות).
    /// </summary>
    public string StudioName { get; set; } = "שמעתא - עמדת שיעורים";

    /// <summary>
    /// טקסט הנחיה במסך הפתיחה (כשאין כונן מחובר).
    /// </summary>
    public string IdlePromptText { get; set; } = "חבר כונן USB כדי להתחיל";

    /// <summary>
    /// כיתוב כפתור העתקת שיעור.
    /// </summary>
    public string CopyButtonText { get; set; } = "העתקת שיעור";

    /// <summary>
    /// כיתוב כפתור בקשת הוספת שיעור.
    /// </summary>
    public string RequestButtonText { get; set; } = "בקשת הוספת שיעור";

    /// <summary>
    /// צבע ראשי (HEX/CSS).
    /// </summary>
    public string PrimaryColor { get; set; } = "#2563EB";

    /// <summary>
    /// צבע רקע ראשי (HEX/CSS).
    /// </summary>
    public string BackgroundColor { get; set; } = "#F8FAFC";

    /// <summary>
    /// צבע טקסט ראשי (HEX/CSS).
    /// </summary>
    public string TextColor { get; set; } = "#0F172A";

    /// <summary>
    /// נתיב לקובץ הלוגו.
    /// </summary>
    public string LogoPath { get; set; } = "/assets/crest.png";

    /// <summary>
    /// נתיב לתמונת רקע (אופציונלי).
    /// </summary>
    public string BackgroundImagePath { get; set; } = string.Empty;

    /// <summary>
    /// האם להפעיל אנימציות ומעברים בממשק.
    /// </summary>
    public bool EnableAnimations { get; set; } = true;

    /// <summary>
    /// רשימת נתיבי תיקיות שעבורן תופעל הסרת רעשים אוטומטית (סעיף 10 באפיון).
    /// </summary>
    public List<string> NoiseReductionFolders { get; set; } = [];

    /// <summary>
    /// רשימת אותיות כוננים פנימיים/קבועים שיש להחריג מסריקת USB (למשל כונני גיבוי ייעודיים).
    /// ברירת מחדל: I:\ ו-W:\.
    /// </summary>
    public List<string> ExcludedDrives { get; set; } = ["I:\\", "W:\\"];

    /// <summary>
    /// שם תיקיית היעד ב-USB עבור שיעורים שהועתקו (ברירת מחדל: "שיעורים שהועתקו").
    /// </summary>
    public string DestinationFolderName { get; set; } = "שיעורים שהועתקו";

    /// <summary>
    /// שם תיקיית היעד ב-USB עבור קבצי "פרי עץ חיים" (ברירת מחדל: "פרי עץ חיים").
    /// </summary>
    public string PriEtzChaimDestinationFolderName { get; set; } = "פרי עץ חיים";

    /// <summary>
    /// נתיב מותאם אישית של ספריית השיעורים הראשית במחשב (אם ריק - ברירת המחדל data/lessons).
    /// </summary>
    public string LessonsRootPath { get; set; } = string.Empty;

    /// <summary>
    /// טקסטים מותאמים אישית נוספים.
    /// </summary>
    public Dictionary<string, string> CustomTexts { get; set; } = [];

    /// <summary>
    /// האם לחסום לחלוטין גישה לתיקיות מוגנות בעמדת הקיוסק (הצגת הודעה המפנה למנהל ללא אפשרות הקשת קוד או העתקה).
    /// </summary>
    public bool BlockProtectedFoldersAccess { get; set; } = false;

    /// <summary>
    /// הודעת הפניה למנהל המוצגת בעמדת הקיוסק בעת לחיצה על תיקייה מוגנת כשמצב החסימה פעיל.
    /// </summary>
    public string ProtectedFoldersBlockedMessage { get; set; } = "תיקייה זו מוגנת. לקבלת גישה יש לפנות למנהל המערכת.";

    /// <summary>
    /// האם להציג אזור הודעות מערכת במסך הפתיחה (Idle).
    /// </summary>
    public bool IdleAnnouncementEnabled { get; set; } = false;

    /// <summary>
    /// כותרת הודעת המערכת במסך הפתיחה.
    /// </summary>
    public string IdleAnnouncementTitle { get; set; } = "הודעת מערכת";

    /// <summary>
    /// סוג תוכן ההודעה (text / markdown / image / docx / html / none).
    /// </summary>
    public string IdleAnnouncementType { get; set; } = "none";

    /// <summary>
    /// תוכן ההודעה להצגה (טקסט, HTML מפוענח או Data URI של תמונה).
    /// </summary>
    public string IdleAnnouncementContent { get; set; } = string.Empty;

    /// <summary>
    /// שם הקובץ המקורי שנבחר על ידי המנהל עבור ההודעה.
    /// </summary>
    public string IdleAnnouncementFileName { get; set; } = string.Empty;

    /// <summary>
    /// האם לגלול אוטומטית כשהתוכן ארוך מגובה האזור.
    /// </summary>
    public bool IdleAnnouncementAutoScroll { get; set; } = true;

    /// <summary>
    /// מהירות הגלילה בפיקסלים לשנייה (ברירת מחדל: 25).
    /// </summary>
    public int IdleAnnouncementScrollSpeed { get; set; } = 25;
}
