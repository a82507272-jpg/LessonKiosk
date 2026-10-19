using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows.Threading;
using LessonKiosk.Core;

namespace LessonKiosk.App.Services;

public class HeartbeatService : IDisposable
{
    private readonly Dispatcher _dispatcher;
    private readonly DispatcherTimer _timer;
    private readonly string _heartbeatFilePath;
    private readonly int _currentPid;
    private bool _isDisposed;

    public HeartbeatService(Dispatcher? dispatcher = null, string? customPath = null)
    {
        _dispatcher = dispatcher ?? Dispatcher.CurrentDispatcher;
        _currentPid = Process.GetCurrentProcess().Id;

        if (!string.IsNullOrWhiteSpace(customPath))
        {
            _heartbeatFilePath = customPath;
        }
        else
        {
            string logsDir = AppDataPaths.GetDefaultLogsDirectory();
            _heartbeatFilePath = Path.Combine(logsDir, "kiosk_heartbeat.json");
        }

        _timer = new DispatcherTimer(DispatcherPriority.Background, _dispatcher)
        {
            Interval = TimeSpan.FromSeconds(5)
        };
        _timer.Tick += OnTimerTick;
    }

    public void Start()
    {
        // Pulse immediately on start
        Pulse();
        _timer.Start();
    }

    public void Stop()
    {
        _timer.Stop();
        try
        {
            if (File.Exists(_heartbeatFilePath))
            {
                File.Delete(_heartbeatFilePath);
            }
        }
        catch { }
    }

    private void OnTimerTick(object? sender, EventArgs e)
    {
        Pulse();
    }

    public void Pulse()
    {
        try
        {
            string? dir = Path.GetDirectoryName(_heartbeatFilePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var payload = new
            {
                pid = _currentPid,
                timestampUtc = DateTime.UtcNow,
                uiResponsive = true
            };

            string json = JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true });

            // Atomic file write using temporary file to prevent partial read errors
            string tempFile = _heartbeatFilePath + ".tmp";
            File.WriteAllText(tempFile, json);
            File.Move(tempFile, _heartbeatFilePath, overwrite: true);
        }
        catch
        {
            // Ignore transient file IO issues
        }
    }

    public void Dispose()
    {
        if (!_isDisposed)
        {
            _isDisposed = true;
            Stop();
        }
        GC.SuppressFinalize(this);
    }
}
