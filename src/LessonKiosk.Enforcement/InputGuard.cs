using System.Diagnostics;
using System.Runtime.InteropServices;
using LessonKiosk.Enforcement.Models;

namespace LessonKiosk.Enforcement;

/// <summary>
/// מנגנון בליעת קיצורי מקלדת חשודים וחסימת לחיצה ימנית בעכבר (Input Guard).
/// משתמש ב-Low-Level Hooks של Win32 למניעת בריחה ממצב הקיוסק דרך מקלדת או עכבר.
/// </summary>
public class InputGuard : IDisposable
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WH_MOUSE_LL = 14;

    private const int WM_KEYDOWN = 0x0100;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const int WM_RBUTTONDOWN = 0x0204;
    private const int WM_RBUTTONUP = 0x0205;

    public const int VK_TAB = 0x09;
    public const int VK_ESCAPE = 0x1B;
    public const int VK_SPACE = 0x20;
    public const int VK_F4 = 0x73;
    public const int VK_LWIN = 0x5B;
    public const int VK_RWIN = 0x5C;
    public const int VK_CONTROL = 0x11;
    public const int VK_MENU = 0x12; // Alt
    public const int VK_SHIFT = 0x10;
    public const int VK_A = 0x41;
    public const int VK_D = 0x44;
    public const int VK_X = 0x58;
    public const int VK_F12 = 0x7B;

    private delegate nint HookProc(int nCode, nint wParam, nint lParam);

    private HookProc? _keyboardProc;
    private HookProc? _mouseProc;
    private nint _keyboardHook = nint.Zero;
    private nint _mouseHook = nint.Zero;

    private bool _isDisposed;

    /// <summary>
    /// אירוע זיהוי ניסיון פריצה / מקש חסום.
    /// </summary>
    public event EventHandler<IntrusionAttemptEventArgs>? IntrusionAttemptDetected;

    /// <summary>
    /// אירוע זיהוי שילוב המקשים הנסתר למעבר לממשק ניהול (Ctrl + Alt + Shift + X).
    /// </summary>
    public event EventHandler? SecretComboDetected;

    /// <summary>
    /// אירוע זיהוי קיצור חירום ישיר ברמת החומרה/OS (Ctrl + Alt + Shift + F12).
    /// עוקף לחלוטין את הדפדפן, ה-HTML וה-WebBridge ליציאה מובטחת עם אימות סיסמת מנהל.
    /// </summary>
    public event EventHandler? EmergencyExitRequested;

    /// <summary>
    /// אירוע קיצור מקשים למצב פיתוח (Ctrl + Shift + D או Ctrl + Alt + D) להכללת כוננים פנימיים לבדיקה.
    /// פעיל אך ורק כאשר IsDevMode == true.
    /// </summary>
    public event EventHandler? DevToggleInternalDrivesRequested;

    /// <summary>
    /// האם האפליקציה פועלת במצב פיתוח/בדיקה (Dev Mode).
    /// </summary>
    public bool IsDevMode { get; set; }

    /// <summary>
    /// האם ה-Hooks פעילים כרגע.
    /// </summary>
    public bool IsActive => _keyboardHook != nint.Zero || _mouseHook != nint.Zero;

    /// <summary>
    /// האם לחסום מקשי מערכת מסוכנים (Windows, Alt+Tab, Task Manager, קליק ימני).
    /// בפרודקשן: true (נעילת קיוסק מלאה).
    /// במצב פיתוח/בדיקה: false (מאפשר עבודה חופשית אך שומר על האזנה ל-SecretCombo).
    /// </summary>
    public bool BlockDangerousKeys { get; set; } = true;

    /// <summary>
    /// מפעיל את ה-Hooks ברמת מערכת ההפעלה.
    /// </summary>
    public void InstallHooks()
    {
        if (IsActive)
            return;

        _keyboardProc = KeyboardHookCallback;
        _mouseProc = MouseHookCallback;

        nint moduleHandle = GetModuleHandle(null);

        _keyboardHook = SetWindowsHookEx(WH_KEYBOARD_LL, _keyboardProc, moduleHandle, 0);
        _mouseHook = SetWindowsHookEx(WH_MOUSE_LL, _mouseProc, moduleHandle, 0);
    }

    /// <summary>
    /// מסיר את ה-Hooks ומחזיר את המקלדת והעכבר להתנהגות רגילה.
    /// </summary>
    public void UninstallHooks()
    {
        if (_keyboardHook != nint.Zero)
        {
            UnhookWindowsHookEx(_keyboardHook);
            _keyboardHook = nint.Zero;
        }

        if (_mouseHook != nint.Zero)
        {
            UnhookWindowsHookEx(_mouseHook);
            _mouseHook = nint.Zero;
        }
    }

    private nint KeyboardHookCallback(int nCode, nint wParam, nint lParam)
    {
        if (nCode >= 0 && (wParam == WM_KEYDOWN || wParam == WM_SYSKEYDOWN))
        {
            int vkCode = Marshal.ReadInt32(lParam);
            if (HandleKeyDown(vkCode, IsKeyPressed))
            {
                return 1; // בליעת המקש
            }
        }

        return CallNextHookEx(_keyboardHook, nCode, wParam, lParam);
    }

    public bool HandleKeyDown(int vkCode, Func<int, bool>? isKeyPressedFunc = null)
    {
        var isPressed = isKeyPressedFunc ?? IsKeyPressed;

        // 1. קיצור חירום ישיר ברמת החומרה: Ctrl + Alt + Shift + F12 (עוקף דפדפן, מחייב סיסמה ב-WPF)
        if (vkCode == VK_F12 && isPressed(VK_CONTROL) && isPressed(VK_MENU) && isPressed(VK_SHIFT))
        {
            EmergencyExitRequested?.Invoke(this, EventArgs.Empty);
            return true;
        }

        // 2. בדיקת שילוב המקשים הנסתר הרגיל: Ctrl + Alt + Shift + X או Ctrl + Shift + A (תמיד פעיל!)
        if ((vkCode == VK_X && isPressed(VK_CONTROL) && isPressed(VK_MENU) && isPressed(VK_SHIFT)) ||
            (vkCode == VK_A && isPressed(VK_CONTROL) && isPressed(VK_SHIFT) && !isPressed(VK_MENU)))
        {
            SecretComboDetected?.Invoke(this, EventArgs.Empty);
            return true;
        }

        // 3. בדיקת שילוב מקשים למצב פיתוח בלבד: Ctrl + Shift + D או Ctrl + Alt + D
        if (IsDevMode && vkCode == VK_D && isPressed(VK_CONTROL) && (isPressed(VK_SHIFT) || isPressed(VK_MENU)))
        {
            DevToggleInternalDrivesRequested?.Invoke(this, EventArgs.Empty);
            return true;
        }

        // אם איננו חוסמים מקשי מערכת (מצב פיתוח), מאפשרים מעבר חופשי
        if (!BlockDangerousKeys)
        {
            return false;
        }

        // חסימת מקש Windows (LWIN, RWIN) או כל מקש אחר שנלחץ כאשר מקש Windows מוחזק
        if (vkCode is VK_LWIN or VK_RWIN || isPressed(VK_LWIN) || isPressed(VK_RWIN))
        {
            IntrusionAttemptDetected?.Invoke(this, new IntrusionAttemptEventArgs("BlockedKey", "נחסם מקש Windows"));
            return true;
        }

        // חסימת Alt+Tab, Alt+Esc, Alt+F4, Alt+Space
        if (isPressed(VK_MENU) && vkCode is VK_TAB or VK_ESCAPE or VK_F4 or VK_SPACE)
        {
            string keyName = vkCode switch
            {
                VK_TAB => "Tab",
                VK_ESCAPE => "Escape",
                VK_F4 => "F4",
                VK_SPACE => "Space",
                _ => vkCode.ToString()
            };
            IntrusionAttemptDetected?.Invoke(this, new IntrusionAttemptEventArgs("BlockedKeyCombo", $"נחסם שילוב Alt+{keyName}"));
            return true;
        }

        // חסימת Ctrl+Esc, Ctrl+Shift+Esc (Task Manager)
        if (isPressed(VK_CONTROL) && vkCode == VK_ESCAPE)
        {
            IntrusionAttemptDetected?.Invoke(this, new IntrusionAttemptEventArgs("BlockedKeyCombo", "נחסם שילוב מנהל משימות / Ctrl+Esc"));
            return true;
        }

        return false;
    }

    private nint MouseHookCallback(int nCode, nint wParam, nint lParam)
    {
        if (nCode >= 0)
        {
            // אם איננו חוסמים עכבר (מצב פיתוח), מאפשרים קליק ימני רגיל
            if (!BlockDangerousKeys)
            {
                return CallNextHookEx(_mouseHook, nCode, wParam, lParam);
            }

            // חסימת לחיצה ימנית בעכבר (סעיף 3 באפיון: מניעת בריחה דרך קליק ימני)
            if (wParam is WM_RBUTTONDOWN or WM_RBUTTONUP)
            {
                if (wParam == WM_RBUTTONDOWN)
                {
                    IntrusionAttemptDetected?.Invoke(this, new IntrusionAttemptEventArgs("RightClickBlocked", "נחסם קליק ימני בעכבר"));
                }
                return 1; // בליעת הקליק הימני לחלוטין
            }
        }

        return CallNextHookEx(_mouseHook, nCode, wParam, lParam);
    }

    private static bool IsKeyPressed(int vKey)
    {
        return (GetAsyncKeyState(vKey) & 0x8000) != 0;
    }

    public void Dispose()
    {
        if (!_isDisposed)
        {
            _isDisposed = true;
            UninstallHooks();
        }
        GC.SuppressFinalize(this);
    }

    // P/Invoke Win32 APIs
    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern nint SetWindowsHookEx(int idHook, HookProc lpfn, nint hMod, uint dwThreadId);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(nint hhk);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern nint CallNextHookEx(nint hhk, int nCode, nint wParam, nint lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern nint GetModuleHandle(string? lpModuleName);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);
}
