using System.Globalization;
using LessonKiosk.Core;

namespace LessonKiosk.Watchdog;

public class WatchdogLogger
{
    private readonly string _logFilePath;
    private readonly object _lock = new();

    public WatchdogLogger(string? customLogPath = null)
    {
        if (!string.IsNullOrWhiteSpace(customLogPath))
        {
            _logFilePath = customLogPath;
        }
        else
        {
            string logsDir = AppDataPaths.GetDefaultLogsDirectory();
            _logFilePath = Path.Combine(logsDir, "watchdog.log");
        }

        try
        {
            string? dir = Path.GetDirectoryName(_logFilePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
        }
        catch { }
    }

    public void Log(string level, string message)
    {
        string timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
        string line = $"[{timestamp}] [{level}] {message}{Environment.NewLine}";

        lock (_lock)
        {
            try
            {
                File.AppendAllText(_logFilePath, line);
            }
            catch
            {
                // Fallback / ignore write errors to prevent supervisor crash
            }
        }
    }

    public void Info(string message) => Log("INFO", message);
    public void Warn(string message) => Log("WARN", message);
    public void Error(string message) => Log("ERROR", message);
}
