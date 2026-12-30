using System.Diagnostics;
using System.Text.Json;
using LessonKiosk.Enforcement.Providers;

namespace LessonKiosk.Enforcement;

/// <summary>
/// מפעל (Factory) לבחירה והזרקה של ה-LockdownProvider המתאים לפי קונפיג או סביבת ריצה.
/// </summary>
public static class LockdownProviderFactory
{
    private class EnforcementConfig
    {
        public string Provider { get; set; } = string.Empty;
    }

    /// <summary>
    /// יוצר את ה-ILockdownProvider המתאים לפי הגדרות הקובץ או מצב ה-Debug.
    /// </summary>
    /// <param name="configFilePath">נתיב לקובץ enforcement.json אופציונלי</param>
    /// <param name="inputGuard">מופע InputGuard מוזרק למניעת כפילות Hooks</param>
    /// <param name="isExplorerRunning">בדיקה מותאמת אישית לפעילות explorer.exe (מאפשר בדיקות יחידה)</param>
    /// <returns>מימוש ILockdownProvider</returns>
    public static ILockdownProvider CreateProvider(
        string? configFilePath = null,
        InputGuard? inputGuard = null,
        Func<bool>? isExplorerRunning = null)
    {
        string configuredProvider = string.Empty;

        string actualConfigPath = configFilePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LessonKiosk", "data", "config", "enforcement.json");

        if (File.Exists(actualConfigPath))
        {
            try
            {
                string json = File.ReadAllText(actualConfigPath);
                var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                var config = JsonSerializer.Deserialize<EnforcementConfig>(json, options);
                if (config != null)
                {
                    configuredProvider = config.Provider;
                }
            }
            catch
            {
                // התעלמות
            }
        }

        // 1. אם הוגדר מפורשות בקונפיג
        if (configuredProvider.Equals("ShellLauncher", StringComparison.OrdinalIgnoreCase))
        {
            return new ShellLauncherLockdownProvider(inputGuard);
        }
        if (configuredProvider.Equals("Win32", StringComparison.OrdinalIgnoreCase)
            || configuredProvider.Equals("Win32Kiosk", StringComparison.OrdinalIgnoreCase)
            || configuredProvider.Equals("Win32Lockdown", StringComparison.OrdinalIgnoreCase))
        {
            return new Win32LockdownProvider(inputGuard: inputGuard);
        }
        if (configuredProvider.Equals("DevNull", StringComparison.OrdinalIgnoreCase))
        {
            return new DevNullLockdownProvider();
        }
        if (configuredProvider.Equals("AssignedAccess", StringComparison.OrdinalIgnoreCase))
        {
            return new AssignedAccessLockdownProvider();
        }

        // 2. ברירת מחדל: אם נמסר בודק Explorer (למשל בבדיקות יחידה) נבדוק לפיו
        if (isExplorerRunning != null)
        {
            return isExplorerRunning()
                ? new Win32LockdownProvider(inputGuard: inputGuard)
                : new ShellLauncherLockdownProvider(inputGuard);
        }

        // 3. בסביבת Debug או כאשר מחובר Debugger - DevNull
#if DEBUG
        return new DevNullLockdownProvider();
#else
        if (Debugger.IsAttached)
        {
            return new DevNullLockdownProvider();
        }

        // 4. בפרודקשן רגיל: אם explorer.exe רץ (איננו ב-Custom Shell), נבחר Win32 כדי להסתיר שורת משימות
        return CheckIfExplorerRunning()
            ? new Win32LockdownProvider(inputGuard: inputGuard)
            : new ShellLauncherLockdownProvider(inputGuard);
#endif
    }

    private static bool CheckIfExplorerRunning()
    {
        try
        {
            return Process.GetProcessesByName("explorer").Length > 0;
        }
        catch
        {
            return false;
        }
    }
}
