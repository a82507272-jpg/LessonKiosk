using LessonKiosk.Enforcement.Models;

namespace LessonKiosk.Enforcement;

/// <summary>
/// שער מעבר פנימי בין מסך הקיוסק (Kiosk) למסך הניהול (Admin) באותו תהליך.
/// מדגיש את ההפרדה המוחלטת (סעיף 3.4 בארכיטקטורה):
/// מעבר לממשק ניהול אינו "יציאה מ-Lockdown" – ה-Lockdown של Windows ממשיך לפעול במלואו ברקע!
/// </summary>
public class AdminExitGate
{
    private readonly InputGuard? _inputGuard;
    private readonly Func<string, Task<bool>> _verifier;

    /// <summary>
    /// האם האפליקציה נמצאת כרגע במצב מסך ניהול (Admin).
    /// </summary>
    public bool IsInAdminMode { get; private set; }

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
        _verifier = input => Task.FromResult(adminPasswordVerifier(input));
        _inputGuard = inputGuard;
        InitSecretCombo();
    }

    public AdminExitGate(Func<string, Task<bool>> asyncVerifier, InputGuard? inputGuard = null)
    {
        _verifier = asyncVerifier ?? throw new ArgumentNullException(nameof(asyncVerifier));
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
    /// מנסה להיכנס למצב ניהול עם סיסמה באופן א-סינכרוני.
    /// </summary>
    public async Task<bool> TryEnterAdminModeAsync(string password)
    {
        if (string.IsNullOrEmpty(password))
        {
            AdminAccessDenied?.Invoke(this, "הוזנה סיסמה ריקה");
            return false;
        }

        bool isMatch = await _verifier(password);

        if (isMatch)
        {
            IsInAdminMode = true;
            AdminAccessGranted?.Invoke(this, EventArgs.Empty);
            return true;
        }
        else
        {
            AdminAccessDenied?.Invoke(this, "סיסמת מנהל שגויה");
            IntrusionAttemptDetected?.Invoke(this, new IntrusionAttemptEventArgs("AdminLoginFailed", "ניסיון כניסה לממשק ניהול עם סיסמה שגויה"));
            return false;
        }
    }

    /// <summary>
    /// יוצא ממצב ניהול ומחזיר את הממשק למסך הקיוסק הרגיל.
    /// </summary>
    public void ReturnToKiosk()
    {
        IsInAdminMode = false;
        ReturnedToKiosk?.Invoke(this, EventArgs.Empty);
    }
}
