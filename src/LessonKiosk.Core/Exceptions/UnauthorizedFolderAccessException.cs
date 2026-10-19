namespace LessonKiosk.Core.Exceptions;

/// <summary>
/// נזרקת כאשר מבוצע ניסיון גישה לתיקייה מוגנת בסיסמה ללא סיסמה או עם סיסמה שגויה.
/// שגיאה זו נאכפת בתוך שכבת ה-Core (Backend Invariant) כדי למנוע גישה לא מורשית
/// ללא תלות בממשק המשתמש (UI).
/// </summary>
public class UnauthorizedFolderAccessException : UnauthorizedAccessException
{
    /// <summary>
    /// נתיב התיקייה המוגנת שהגישה אליה נחסמה.
    /// </summary>
    public string FolderPath { get; }

    public UnauthorizedFolderAccessException(string folderPath)
        : base($"גישה לתיקייה נדחתה: התיקייה '{folderPath}' מוגנת בסיסמה. הסיסמה שסופקה שגויה או חסרה.")
    {
        FolderPath = folderPath;
    }

    public UnauthorizedFolderAccessException(string folderPath, string message)
        : base(message)
    {
        FolderPath = folderPath;
    }

    public UnauthorizedFolderAccessException(string folderPath, string message, Exception innerException)
        : base(message, innerException)
    {
        FolderPath = folderPath;
    }
}
