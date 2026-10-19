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

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(nint hWnd, int nCmdShow);

    private bool _isHidden;
    private bool _isDisposed;

    public bool IsHidden => _isHidden;

    /// <summary>
    /// מסתיר את שורת המשימות הראשית והמשנית (במסכים מרובים).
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

            nint secondaryTray = FindWindow("Shell_SecondaryTrayWnd", null);
            if (secondaryTray != nint.Zero)
            {
                ShowWindow(secondaryTray, SW_HIDE);
            }

            _isHidden = true;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[TaskbarController] Error hiding taskbar: {ex.Message}");
        }
    }

    /// <summary>
    /// מציג בחזרה את שורת המשימות של Windows.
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

            nint secondaryTray = FindWindow("Shell_SecondaryTrayWnd", null);
            if (secondaryTray != nint.Zero)
            {
                ShowWindow(secondaryTray, SW_SHOW);
            }

            _isHidden = false;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[TaskbarController] Error showing taskbar: {ex.Message}");
        }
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
