using LessonKiosk.Core.Models;

namespace LessonKiosk.Core.Services;

/// <summary>
/// שירות אימות רישיון חומרה ותקופת ניסיון.
/// </summary>
public interface ILicenseService
{
    /// <summary>
    /// מאמת את הרישיון מול חומרת המחשב הנוכחי.
    /// בודק תחילה license.json, ואם לא קיים — בודק trial.json.
    /// </summary>
    Task<LicenseValidationResult> ValidateAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// מחזיר את מזהה המכונה הנוכחי (לתצוגה במסך ניהול / אבחון).
    /// </summary>
    string GetCurrentMachineId();
}
