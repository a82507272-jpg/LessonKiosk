namespace LessonKiosk.Core.Constants;

/// <summary>
/// קבועים גלובליים עבור קובצי מסמכים נתמכים במודול "פרי עץ חיים".
/// </summary>
public static class DocumentConstants
{
    public static readonly HashSet<string> SupportedDocumentExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".docx",
        ".doc",
        ".pdf"
    };
}
