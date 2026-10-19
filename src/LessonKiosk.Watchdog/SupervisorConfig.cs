namespace LessonKiosk.Watchdog;

public class SupervisorConfig
{
    public string AppExecutablePath { get; set; } = string.Empty;
    public string AppArguments { get; set; } = string.Empty;
    public int? MonitoredPid { get; set; }

    public int MaxCrashesInWindow { get; set; } = 5;
    public TimeSpan CrashWindow { get; set; } = TimeSpan.FromSeconds(60);
    public TimeSpan CooldownDuration { get; set; } = TimeSpan.FromSeconds(30);

    public bool EnableHeartbeatCheck { get; set; } = true;
    public TimeSpan HeartbeatTimeout { get; set; } = TimeSpan.FromSeconds(35);
    public TimeSpan HeartbeatCheckInterval { get; set; } = TimeSpan.FromSeconds(5);

    public bool IsDevMode { get; set; }
}
