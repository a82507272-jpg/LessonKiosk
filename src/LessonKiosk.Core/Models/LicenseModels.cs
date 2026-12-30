namespace LessonKiosk.Core.Models;

/// <summary>
/// תוצאת אימות הרישיון בעליית המערכת.
/// </summary>
public enum LicenseStatus
{
    /// <summary>רישיון חומרה תקין ותואם למחשב הנוכחי.</summary>
    Valid,

    /// <summary>אין רישיון, אך עדיין בתוך תקופת הניסיון החינמית (5 ימים).</summary>
    TrialActive,

    /// <summary>תקופת הניסיון החינמית פגה ואין רישיון פעיל.</summary>
    TrialExpired,

    /// <summary>קובץ רישיון קיים אך אינו תואם לחומרת המחשב הנוכחי.</summary>
    InvalidMachine
}

/// <summary>
/// תוצאת בדיקת הרישיון המוחזרת מ-ILicenseService.
/// </summary>
public class LicenseValidationResult
{
    public LicenseStatus Status { get; init; }

    /// <summary>מספר הימים הנותרים לתקופת הניסיון (רלוונטי רק כאשר Status == TrialActive).</summary>
    public int TrialDaysRemaining { get; init; }
}

/// <summary>
/// מבנה קובץ license.json — נחתם ב-HMAC-SHA256.
/// שמות המאפיינים ב-camelCase לתאימות עם JsonSerializer.
/// </summary>
public class LicenseFile
{
    public string MachineId  { get; set; } = string.Empty;
    public string IssuedAt   { get; set; } = string.Empty;
    public string Signature  { get; set; } = string.Empty;
}

/// <summary>
/// מבנה קובץ trial.json — שומר את תאריך ההפעלה הראשונה וחתימת HMAC.
/// </summary>
public class TrialFile
{
    public string FirstRunAt { get; set; } = string.Empty;
    public string Signature  { get; set; } = string.Empty;
}
