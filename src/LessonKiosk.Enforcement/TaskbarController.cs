using System.Runtime.InteropServices;

namespace LessonKiosk.Enforcement;

/// <summary>
/// בקר Win32 להסתרה והצגה של שורת המשימות של Windows (Shell_TrayWnd ו-Shell_SecondaryTrayWnd).
/// </summary>
public class TaskbarController : IDisposable
{
    private const int SW_HIDE = 0;
    private const int SW_SHOW = 5;

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    private static extern nint FindWindow(string lpClassName, string? lpWindowName);

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    private static extern nint FindWindowEx(nint parentHandle, nint childAfter, string lclassName, string? windowTitle);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(nint hWnd, int nCmdShow);

    private bool _isHidden;
    private bool _isDisposed;

    public bool IsHidden => _isHidden;

    /// <summary>
    /// מסתיר את שורת המשימות הראשית וכל שורות המשימות המשניות (במסכים מרובים).
    /// </summary>
    public void HideTaskbar()
    {
        try
        {
            nint primaryTray = FindWindow("Shell_TrayWnd", null);
            if (primaryTray != nint.Zero)
            {
                ShowWindow(primaryTray, SW_HIDE);
            }

            ToggleSecondaryTaskbars(
                prev => FindWindowEx(nint.Zero, prev, "Shell_SecondaryTrayWnd", null),
                (hwnd, cmd) => ShowWindow(hwnd, cmd),
                SW_HIDE);

            _isHidden = true;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[TaskbarController] Error hiding taskbar: {ex.Message}");
        }
    }

    /// <summary>
    /// מציג בחזרה את שורת המשימות של Windows (ראשית וכל המשניות).
    /// </summary>
    public void ShowTaskbar()
    {
        try
        {
            nint primaryTray = FindWindow("Shell_TrayWnd", null);
            if (primaryTray != nint.Zero)
            {
                ShowWindow(primaryTray, SW_SHOW);
            }

            ToggleSecondaryTaskbars(
                prev => FindWindowEx(nint.Zero, prev, "Shell_SecondaryTrayWnd", null),
                (hwnd, cmd) => ShowWindow(hwnd, cmd),
                SW_SHOW);

            _isHidden = false;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[TaskbarController] Error showing taskbar: {ex.Message}");
        }
    }

    internal static int ToggleSecondaryTaskbars(Func<nint, nint> findNextSecondary, Action<nint, int> showWindow, int cmdShow)
    {
        int count = 0;
        nint secondaryTray = nint.Zero;
        while ((secondaryTray = findNextSecondary(secondaryTray)) != nint.Zero)
        {
            showWindow(secondaryTray, cmdShow);
            count++;
        }
        return count;
    }

    public void Dispose()
    {
        if (!_isDisposed)
        {
            _isDisposed = true;
            if (_isHidden)
            {
                ShowTaskbar();
            }
        }
        GC.SuppressFinalize(this);
    }
}
