using System.Diagnostics;
using System.Text.Json;
using LessonKiosk.Core;

namespace LessonKiosk.Watchdog;

public class HeartbeatPayload
{
    public int Pid { get; set; }
    public DateTime TimestampUtc { get; set; }
    public bool UiResponsive { get; set; }
}

public class HeartbeatMonitor
{
    private readonly string _heartbeatFilePath;
    private readonly TimeSpan _timeout;
    private readonly TimeSpan _startupGracePeriod;
    private readonly WatchdogLogger _logger;

    public HeartbeatMonitor(
        WatchdogLogger logger,
        string? customFilePath = null,
        TimeSpan? timeout = null,
        TimeSpan? startupGracePeriod = null)
    {
        _logger = logger;
        _timeout = timeout ?? TimeSpan.FromSeconds(35);
        _startupGracePeriod = startupGracePeriod ?? TimeSpan.FromSeconds(30);

        if (!string.IsNullOrWhiteSpace(customFilePath))
        {
            _heartbeatFilePath = customFilePath;
        }
        else
        {
            string logsDir = AppDataPaths.GetDefaultLogsDirectory();
            _heartbeatFilePath = Path.Combine(logsDir, "kiosk_heartbeat.json");
        }
    }

    public string HeartbeatFilePath => _heartbeatFilePath;

    public bool IsProcessHung(Process process, DateTime processStartTimeUtc, DateTime? now = null)
    {
        DateTime current = now ?? DateTime.UtcNow;

        // Give the app time to start up before enforcing heartbeats
        if (current - processStartTimeUtc < _startupGracePeriod)
        {
            return false;
        }

        // 1. Process Win32 responding check (if process has a main window handle)
        try
        {
            process.Refresh();
            if (process.MainWindowHandle != IntPtr.Zero && !process.Responding)
            {
                _logger.Warn($"Process {process.Id} message pump is not responding.");
                return true;
            }
        }
        catch { }

        // 2. Heartbeat file check
        try
        {
            if (!File.Exists(_heartbeatFilePath))
            {
                // File hasn't been written yet and grace period has passed
                _logger.Warn($"Heartbeat file does not exist at '{_heartbeatFilePath}' after grace period.");
                return true;
            }

            var fileInfo = new FileInfo(_heartbeatFilePath);
            TimeSpan fileAge = current - fileInfo.LastWriteTimeUtc;
            if (fileAge > _timeout)
            {
                _logger.Warn($"Heartbeat file is stale ({fileAge.TotalSeconds:F1}s old, threshold is {_timeout.TotalSeconds:F1}s).");
                return true;
            }

            // Read content to verify PID matches current process
            string json = File.ReadAllText(_heartbeatFilePath);
            var payload = JsonSerializer.Deserialize<HeartbeatPayload>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            if (payload != null)
            {
                if (payload.Pid != 0 && payload.Pid != process.Id)
                {
                    // Stale PID from an older run
                    _logger.Warn($"Heartbeat payload PID ({payload.Pid}) does not match monitored process PID ({process.Id}).");
                    return true;
                }

                TimeSpan contentAge = current - payload.TimestampUtc;
                if (contentAge > _timeout)
                {
                    _logger.Warn($"Heartbeat timestamp inside payload is stale ({contentAge.TotalSeconds:F1}s old).");
                    return true;
                }
            }
        }
        catch (Exception ex)
        {
            // Transient read/lock error - do not immediately kill on a single read error
            _logger.Warn($"Transient error inspecting heartbeat file: {ex.Message}");
        }

        return false;
    }

    public void KillHungProcess(Process process)
    {
        try
        {
            _logger.Error($"Terminating hung process tree for PID {process.Id}...");
            process.Kill(entireProcessTree: true);
            process.WaitForExit(5000);
        }
        catch (Exception ex)
        {
            _logger.Error($"Failed to kill hung process {process.Id}: {ex.Message}");
        }
    }
}
