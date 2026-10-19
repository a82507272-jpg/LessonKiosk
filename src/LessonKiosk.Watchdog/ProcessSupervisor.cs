using System.Diagnostics;

namespace LessonKiosk.Watchdog;

public class ProcessSupervisor
{
    public const int ExitCodeAdminMaintenance = 100;
    public const int ExitCodeSoftwareUpdate = 101;
    public const int ExitCodeSystemReboot = 102;

    private readonly SupervisorConfig _config;
    private readonly WatchdogLogger _logger;
    private readonly CrashCircuitBreaker _circuitBreaker;
    private readonly HeartbeatMonitor _heartbeatMonitor;

    public ProcessSupervisor(
        SupervisorConfig config,
        WatchdogLogger logger,
        CrashCircuitBreaker? circuitBreaker = null,
        HeartbeatMonitor? heartbeatMonitor = null)
    {
        _config = config;
        _logger = logger;
        _circuitBreaker = circuitBreaker ?? new CrashCircuitBreaker(
            _config.MaxCrashesInWindow,
            _config.CrashWindow,
            _config.CooldownDuration);
        _heartbeatMonitor = heartbeatMonitor ?? new HeartbeatMonitor(
            _logger,
            timeout: _config.HeartbeatTimeout);
    }

    public static bool IsMaintenanceExit(int exitCode)
    {
        return exitCode is ExitCodeAdminMaintenance or ExitCodeSoftwareUpdate or ExitCodeSystemReboot;
    }

    public async Task<int> RunAsync(CancellationToken cancellationToken = default)
    {
        _logger.Info($"Watchdog supervisor started. Target app: '{_config.AppExecutablePath}'.");

        Process? currentProcess = null;
        IntPtr attachedProcessHandle = IntPtr.Zero;

        // If MonitoredPid was specified, attempt to attach to existing process
        if (_config.MonitoredPid.HasValue)
        {
            try
            {
                currentProcess = Process.GetProcessById(_config.MonitoredPid.Value);
                if (OperatingSystem.IsWindows())
                {
                    attachedProcessHandle = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION | SYNCHRONIZE, false, _config.MonitoredPid.Value);
                }
                _logger.Info($"Attached to existing process PID {currentProcess.Id} (win32Handle={(attachedProcessHandle != IntPtr.Zero ? "acquired" : "none")}).");
            }
            catch (Exception ex)
            {
                _logger.Warn($"Could not attach to existing PID {_config.MonitoredPid.Value}: {ex.Message}. Will spawn new process.");
                currentProcess = null;
            }
        }

        while (!cancellationToken.IsCancellationRequested)
        {
            // Circuit Breaker check before spawning
            if (_circuitBreaker.IsInCooldown())
            {
                var remaining = _circuitBreaker.GetRemainingCooldown();
                _logger.Warn($"Circuit breaker tripped: {_circuitBreaker.GetRecentCrashCount()} crashes detected. Entering cooldown for {remaining.TotalSeconds:F0}s...");

                try
                {
                    await Task.Delay(remaining, cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }

            // Launch target process if not attached
            DateTime processStartTimeUtc;
            if (currentProcess == null || currentProcess.HasExited)
            {
                currentProcess = LaunchTargetProcess();
                if (currentProcess == null)
                {
                    _logger.Error($"Failed to launch '{_config.AppExecutablePath}'. Retrying in 5 seconds...");
                    await Task.Delay(5000, cancellationToken);
                    continue;
                }
                processStartTimeUtc = DateTime.UtcNow;
            }
            else
            {
                try
                {
                    processStartTimeUtc = currentProcess.StartTime.ToUniversalTime();
                }
                catch
                {
                    processStartTimeUtc = DateTime.UtcNow;
                }
            }

            int pid = currentProcess.Id;
            _logger.Info($"Supervising process PID {pid}...");

            // Monitor loop while process is active
            while (!currentProcess.HasExited && !cancellationToken.IsCancellationRequested)
            {
                if (_config.EnableHeartbeatCheck)
                {
                    if (_heartbeatMonitor.IsProcessHung(currentProcess, processStartTimeUtc))
                    {
                        _logger.Error($"Process {pid} determined to be hung/unresponsive! Terminating...");
                        _heartbeatMonitor.KillHungProcess(currentProcess);
                        break;
                    }
                }

                try
                {
                    await Task.Delay(_config.HeartbeatCheckInterval, cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }

            if (cancellationToken.IsCancellationRequested)
            {
                if (attachedProcessHandle != IntPtr.Zero)
                {
                    CloseHandle(attachedProcessHandle);
                    attachedProcessHandle = IntPtr.Zero;
                }
                _logger.Info("Watchdog received cancellation request. Exiting supervisor loop.");
                return 0;
            }

            int exitCode = -1;
            bool exitCodeRetrieved = false;
            try
            {
                if (!currentProcess.HasExited)
                {
                    currentProcess.WaitForExit(3000);
                }

                // עבור תהליך מנוטר (attached process), ניסיון קריאת קוד יציאה ישירות מ-Win32 Handle
                if (attachedProcessHandle != IntPtr.Zero && OperatingSystem.IsWindows())
                {
                    if (GetExitCodeProcess(attachedProcessHandle, out uint win32Code))
                    {
                        exitCode = (int)win32Code;
                        exitCodeRetrieved = true;
                    }
                }

                // עבור תהליך שהופעל ע"י Process.Start או אם Win32 Handle לא הוגדר
                if (!exitCodeRetrieved)
                {
                    exitCode = currentProcess.ExitCode;
                    exitCodeRetrieved = true;
                }
            }
            catch (Exception ex)
            {
                // Fallback: אם מחלקת Process ב-.NET זרקה שגיאה (InvalidOperationException לתהליך שלא הופעל על ידה),
                // מנסים לחלץ את קוד היציאה מ-Win32 API
                if (!exitCodeRetrieved && OperatingSystem.IsWindows())
                {
                    IntPtr hProc = attachedProcessHandle != IntPtr.Zero
                        ? attachedProcessHandle
                        : OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION | SYNCHRONIZE, false, pid);

                    if (hProc != IntPtr.Zero)
                    {
                        try
                        {
                            if (GetExitCodeProcess(hProc, out uint win32Code))
                            {
                                exitCode = (int)win32Code;
                                exitCodeRetrieved = true;
                            }
                        }
                        finally
                        {
                            if (attachedProcessHandle == IntPtr.Zero)
                            {
                                CloseHandle(hProc);
                            }
                        }
                    }
                }

                if (!exitCodeRetrieved)
                {
                    _logger.Warn($"Could not retrieve exit code for PID {pid}: {ex.Message}");
                }
            }
            finally
            {
                if (attachedProcessHandle != IntPtr.Zero)
                {
                    CloseHandle(attachedProcessHandle);
                    attachedProcessHandle = IntPtr.Zero;
                }
            }

            var uptime = DateTime.UtcNow - processStartTimeUtc;
            _logger.Info($"Process PID {pid} exited with code {exitCode} after running for {uptime.TotalSeconds:F1}s.");

            // בדיקת אות יציאה לתחזוקה (באמצעות קוד יציאה מוכר או קובץ סיגנל)
            bool hasSignal = LessonKiosk.Core.MaintenanceSignal.CheckAndClearSignal(out int signalExitCode);
            if (hasSignal && !exitCodeRetrieved)
            {
                exitCode = signalExitCode;
            }

            if (IsMaintenanceExit(exitCode) || hasSignal)
            {
                int finalCode = IsMaintenanceExit(exitCode) ? exitCode : signalExitCode;
                _logger.Info($"Process exited for maintenance (exitCode={exitCode}, hasSignal={hasSignal}, signalCode={signalExitCode}). Watchdog exiting cleanly with code {finalCode}.");
                return finalCode;
            }

            // In DevMode, exit code 0 is treated as clean voluntary close
            if (_config.IsDevMode && exitCode == 0)
            {
                _logger.Info("Dev mode active and process exited with 0. Watchdog shutting down.");
                return 0;
            }

            // Otherwise, unexpected termination / crash
            _logger.Warn($"Unexpected exit (code {exitCode}). Registering crash event...");
            bool tripped = _circuitBreaker.RecordCrash();
            if (tripped)
            {
                _logger.Error($"Crash threshold reached ({_config.MaxCrashesInWindow} crashes in {_config.CrashWindow.TotalSeconds:F0}s). Circuit breaker activated.");
            }
            else
            {
                // Brief 1-second pause before restarting to avoid immediate spin
                await Task.Delay(1000, cancellationToken);
            }

            currentProcess.Dispose();
            currentProcess = null;
        }

        return 0;
    }

    private Process? LaunchTargetProcess()
    {
        try
        {
            if (string.IsNullOrWhiteSpace(_config.AppExecutablePath) || !File.Exists(_config.AppExecutablePath))
            {
                _logger.Error($"Target executable not found at path: '{_config.AppExecutablePath}'.");
                return null;
            }

            var startInfo = new ProcessStartInfo
            {
                FileName = _config.AppExecutablePath,
                Arguments = _config.AppArguments,
                WorkingDirectory = Path.GetDirectoryName(_config.AppExecutablePath) ?? string.Empty,
                UseShellExecute = false
            };

            var proc = Process.Start(startInfo);
            if (proc != null)
            {
                _logger.Info($"Successfully launched '{_config.AppExecutablePath}' (PID: {proc.Id}).");
            }
            return proc;
        }
        catch (Exception ex)
        {
            _logger.Error($"Exception launching '{_config.AppExecutablePath}': {ex.Message}");
            return null;
        }
    }

    #region Win32 Process API

    private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
    private const uint SYNCHRONIZE = 0x00100000;

    [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint processAccess, bool bInheritHandle, int processId);

    [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool GetExitCodeProcess(IntPtr hProcess, out uint lpExitCode);

    [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr hObject);

    #endregion
}
