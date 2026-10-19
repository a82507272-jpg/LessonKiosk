using System.Diagnostics;
using System.Reflection;

namespace LessonKiosk.Watchdog;

public static class Program
{
    private const string MutexName = @"Global\LessonKiosk_Watchdog_Mutex";

    public static async Task<int> Main(string[] args)
    {
        // Enforce single instance of Watchdog
        using var mutex = new Mutex(true, MutexName, out bool createdNew);
        if (!createdNew)
        {
            // Another instance of the Watchdog is already running
            return 0;
        }

        var logger = new WatchdogLogger();
        logger.Info("=== LessonKiosk Watchdog initializing ===");

        // מחיקת כל שארית של קובץ סיגנל מהרצה קודמת
        LessonKiosk.Core.MaintenanceSignal.ClearSignal();

        var config = ParseArguments(args, logger);

        using var cts = new CancellationTokenSource();
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            try { cts.Cancel(); } catch { }
        };
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            try { cts.Cancel(); } catch { }
        };

        var supervisor = new ProcessSupervisor(config, logger);
        int exitCode = await supervisor.RunAsync(cts.Token);

        logger.Info($"=== LessonKiosk Watchdog exiting with code {exitCode} ===");
        return exitCode;
    }

    private static SupervisorConfig ParseArguments(string[] args, WatchdogLogger logger)
    {
        var config = new SupervisorConfig();
        string baseDir = AppContext.BaseDirectory;

        // Default target is LessonKiosk.App.exe in the same folder as the watchdog
        config.AppExecutablePath = Path.Combine(baseDir, "LessonKiosk.App.exe");

        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];

            if (arg.Equals("--app-path", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                config.AppExecutablePath = args[++i];
            }
            else if (arg.Equals("--monitor-pid", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                if (int.TryParse(args[++i], out int pid))
                {
                    config.MonitoredPid = pid;
                }
            }
            else if (arg.Equals("--args", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                config.AppArguments = args[++i];
            }
            else if (arg.Equals("--dev", StringComparison.OrdinalIgnoreCase))
            {
                config.IsDevMode = true;
            }
            else if (arg.Equals("--no-heartbeat", StringComparison.OrdinalIgnoreCase))
            {
                config.EnableHeartbeatCheck = false;
            }
        }

        // If running in dev / debug environment where .exe may be in different relative path
        if (!File.Exists(config.AppExecutablePath))
        {
            // Check if there is an app in the solution sibling path (e.g. during debug)
            string debugCandidate = Path.GetFullPath(Path.Combine(baseDir, "..", "LessonKiosk.App", "LessonKiosk.App.exe"));
            if (File.Exists(debugCandidate))
            {
                config.AppExecutablePath = debugCandidate;
            }
        }

        logger.Info($"Config: Target='{config.AppExecutablePath}', MonitoredPid={config.MonitoredPid}, IsDev={config.IsDevMode}, Heartbeat={config.EnableHeartbeatCheck}");
        return config;
    }
}
