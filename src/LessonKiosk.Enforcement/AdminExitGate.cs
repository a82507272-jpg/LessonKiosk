using LessonKiosk.Enforcement.Models;

namespace LessonKiosk.Enforcement;

/// <summary>
/// תפקיד הכניסה הפעיל בממשק הניהול (מדורג לפי רמת הרשאה).
/// </summary>
public enum AdminRole
{
    None = 0,
    PriEtzChaim = 1,
    FullAdmin = 2
}

/// <summary>
/// שער מעבר פנימי בין מסך הקיוסק (Kiosk) למסך הניהול (Admin) באותו תהליך.
/// מדגיש את ההפרדה המוחלטת (סעיף 3.4 בארכיטקטורה):
/// מעבר לממשק ניהול אינו "יציאה מ-Lockdown" – ה-Lockdown של Windows ממשיך לפעול במלואו ברקע!
/// </summary>
public class AdminExitGate
{
    private readonly InputGuard? _inputGuard;
    private readonly Func<string, Task<AdminRole>> _roleVerifier;

    /// <summary>
    /// התפקיד הפעיל כרגע (None במצב קיוסק, PriEtzChaim לאחראי פרי עץ חיים, FullAdmin למנהל מערכת מלא).
    /// </summary>
    public AdminRole CurrentRole { get; private set; } = AdminRole.None;

    /// <summary>
    /// האם האפליקציה נמצאת כרגע במצב מנהל מערכת מלא (FullAdmin בלבד).
    /// </summary>
    public bool IsInAdminMode => CurrentRole == AdminRole.FullAdmin;

    /// <summary>
    /// האם קיימת כניסה מאומתת כלשהי לממשק הניהול (מנהל מלא או אחראי פרי עץ חיים).
    /// </summary>
    public bool IsAuthenticated => CurrentRole != AdminRole.None;

    /// <summary>
    /// אירוע זיהוי שילוב המקשים הנסתר - מאותת ל-Presentation להציג דיאלוג סיסמה למנהל.
    /// </summary>
    public event EventHandler? SecretComboTriggered;

    /// <summary>
    /// אירוע זיהוי קיצור חירום ישיר ברמת החומרה/OS (Ctrl + Alt + Shift + F12).
    /// </summary>
    public event EventHandler? EmergencyExitTriggered;

    /// <summary>
    /// אירוע אישור כניסה מוצלחת למצב ניהול (מעבר ל-ui/admin/index.html).
    /// </summary>
    public event EventHandler? AdminAccessGranted;

    /// <summary>
    /// אירוע דחיית כניסה למצב ניהול עקב סיסמה שגויה.
    /// </summary>
    public event EventHandler<string>? AdminAccessDenied;

    /// <summary>
    /// אירוע חזרה ממצב ניהול למסך הקיוסק הרגיל (ui/kiosk/index.html).
    /// </summary>
    public event EventHandler? ReturnedToKiosk;

    /// <summary>
    /// אירוע דיווח ניסיון פריצה / כניסה לא מורשית.
    /// </summary>
    public event EventHandler<IntrusionAttemptEventArgs>? IntrusionAttemptDetected;

    public AdminExitGate(Func<string, bool> adminPasswordVerifier, InputGuard? inputGuard = null)
    {
        ArgumentNullException.ThrowIfNull(adminPasswordVerifier);
        _roleVerifier = input => Task.FromResult(adminPasswordVerifier(input) ? AdminRole.FullAdmin : AdminRole.None);
        _inputGuard = inputGuard;
        InitSecretCombo();
    }

    public AdminExitGate(Func<string, Task<bool>> asyncVerifier, InputGuard? inputGuard = null)
    {
        ArgumentNullException.ThrowIfNull(asyncVerifier);
        _roleVerifier = async input => await asyncVerifier(input) ? AdminRole.FullAdmin : AdminRole.None;
        _inputGuard = inputGuard;
        InitSecretCombo();
    }

    public AdminExitGate(Func<string, Task<AdminRole>> roleVerifier, InputGuard? inputGuard = null)
    {
        _roleVerifier = roleVerifier ?? throw new ArgumentNullException(nameof(roleVerifier));
        _inputGuard = inputGuard;
        InitSecretCombo();
    }

    private void InitSecretCombo()
    {
        if (_inputGuard != null)
        {
            _inputGuard.SecretComboDetected += (s, e) => SecretComboTriggered?.Invoke(this, EventArgs.Empty);
            _inputGuard.EmergencyExitRequested += (s, e) => EmergencyExitTriggered?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// מנסה להיכנס למצב ניהול (מלא או פרי עץ חיים) ומחזיר את התפקיד שאומת.
    /// </summary>
    public async Task<AdminRole> TryEnterRoleAsync(string password)
    {
        if (string.IsNullOrEmpty(password))
        {
            AdminAccessDenied?.Invoke(this, "הוזנה סיסמה ריקה");
            return AdminRole.None;
        }

        AdminRole role = await _roleVerifier(password);

        if (role != AdminRole.None)
        {
            CurrentRole = role;
            AdminAccessGranted?.Invoke(this, EventArgs.Empty);
            return role;
        }

        AdminAccessDenied?.Invoke(this, "סיסמת מנהל שגויה");
        IntrusionAttemptDetected?.Invoke(this, new IntrusionAttemptEventArgs("AdminLoginFailed", "ניסיון כניסה לממשק ניהול עם סיסמה שגויה"));
        return AdminRole.None;
    }

    /// <summary>
    /// מנסה להיכנס למצב ניהול עם סיסמה באופן א-סינכרוני.
    /// </summary>
    public async Task<bool> TryEnterAdminModeAsync(string password)
    {
        return await TryEnterRoleAsync(password) != AdminRole.None;
    }

    /// <summary>
    /// יוצא ממצב ניהול ומחזיר את הממשק למסך הקיוסק הרגיל.
    /// </summary>
    public void ReturnToKiosk()
    {
        CurrentRole = AdminRole.None;
        ReturnedToKiosk?.Invoke(this, EventArgs.Empty);
    }
}
