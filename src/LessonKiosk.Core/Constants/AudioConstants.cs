namespace LessonKiosk.Core.Constants;

/// <summary>
/// קבועים גלובליים עבור קובצי שמע וסוגי מדיה נתמכים בקיוסק.
/// </summary>
public static class AudioConstants
{
    /// <summary>
    /// רשימת סיומות קובצי שמע הנתמכות במערכת (אותיות קטנות, כולל נקודה).
    /// </summary>
    public static readonly HashSet<string> SupportedAudioExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp3",
        ".wav",
        ".wma",
        ".m4a",
        ".aac",
        ".ogg",
        ".flac",
        ".aiff"
    };
}
