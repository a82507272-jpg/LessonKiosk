using System.Diagnostics;
using System.Text.Json;
using LessonKiosk.Watchdog;

namespace LessonKiosk.Tests;

public class WatchdogSupervisorTests
{
    [Fact]
    public void CircuitBreaker_Trips_WhenThresholdReached()
    {
        var breaker = new CrashCircuitBreaker(maxCrashesInWindow: 3, crashWindow: TimeSpan.FromSeconds(60), cooldownDuration: TimeSpan.FromSeconds(30));
        var baseTime = new DateTime(2026, 9, 15, 12, 0, 0, DateTimeKind.Utc);

        Assert.False(breaker.RecordCrash(baseTime));
        Assert.False(breaker.RecordCrash(baseTime.AddSeconds(5)));
        Assert.False(breaker.IsInCooldown(baseTime.AddSeconds(6)));

        // 3rd crash trips the breaker
        Assert.True(breaker.RecordCrash(baseTime.AddSeconds(10)));
        Assert.True(breaker.IsInCooldown(baseTime.AddSeconds(11)));
        Assert.True(breaker.GetRemainingCooldown(baseTime.AddSeconds(11)).TotalSeconds > 0);
    }

    [Fact]
    public void CircuitBreaker_PrunesOldCrashes_OutsideWindow()
    {
        var breaker = new CrashCircuitBreaker(maxCrashesInWindow: 3, crashWindow: TimeSpan.FromSeconds(60), cooldownDuration: TimeSpan.FromSeconds(30));
        var baseTime = new DateTime(2026, 9, 15, 12, 0, 0, DateTimeKind.Utc);

        breaker.RecordCrash(baseTime);
        breaker.RecordCrash(baseTime.AddSeconds(10));

        // Next crash occurs 70 seconds later -> first crash fell out of window
        DateTime later = baseTime.AddSeconds(70);
        Assert.False(breaker.RecordCrash(later));
        Assert.Equal(2, breaker.GetRecentCrashCount(later));
        Assert.False(breaker.IsInCooldown(later));
    }

    [Fact]
    public void CircuitBreaker_CooldownExpires_AfterConfiguredDuration()
    {
        var breaker = new CrashCircuitBreaker(maxCrashesInWindow: 2, crashWindow: TimeSpan.FromSeconds(60), cooldownDuration: TimeSpan.FromSeconds(30));
        var baseTime = new DateTime(2026, 9, 15, 12, 0, 0, DateTimeKind.Utc);

        breaker.RecordCrash(baseTime);
        breaker.RecordCrash(baseTime.AddSeconds(2)); // Tripped
        Assert.True(breaker.IsInCooldown(baseTime.AddSeconds(5)));

        // 35 seconds later (> 30s cooldown), cooldown has expired
        DateTime afterCooldown = baseTime.AddSeconds(35);
        Assert.False(breaker.IsInCooldown(afterCooldown));
        Assert.Equal(TimeSpan.Zero, breaker.GetRemainingCooldown(afterCooldown));
    }

    [Theory]
    [InlineData(100, true)] // ExitCodeAdminMaintenance
    [InlineData(101, true)] // ExitCodeSoftwareUpdate
    [InlineData(102, true)] // ExitCodeSystemReboot
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(-1, false)]
    [InlineData(137, false)]
    public void ProcessSupervisor_IsMaintenanceExit_CorrectlyIdentifiesCodes(int exitCode, bool expected)
    {
        bool actual = ProcessSupervisor.IsMaintenanceExit(exitCode);
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void HeartbeatMonitor_DetectsStaleHeartbeat()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "WatchdogTests_" + Guid.NewGuid());
        Directory.CreateDirectory(tempDir);

        try
        {
            string heartbeatFile = Path.Combine(tempDir, "heartbeat.json");
            var logger = new WatchdogLogger(Path.Combine(tempDir, "test.log"));
            var monitor = new HeartbeatMonitor(
                logger,
                customFilePath: heartbeatFile,
                timeout: TimeSpan.FromSeconds(10),
                startupGracePeriod: TimeSpan.FromSeconds(5));

            var currentProc = Process.GetCurrentProcess();
            var startTime = DateTime.UtcNow.AddSeconds(-20); // Started 20 seconds ago

            // Write an old heartbeat (15 seconds ago, timeout is 10s)
            var payload = new
            {
                pid = currentProc.Id,
                timestampUtc = DateTime.UtcNow.AddSeconds(-15),
                uiResponsive = true
            };
            File.WriteAllText(heartbeatFile, JsonSerializer.Serialize(payload));
            File.SetLastWriteTimeUtc(heartbeatFile, DateTime.UtcNow.AddSeconds(-15));

            bool isHung = monitor.IsProcessHung(currentProc, startTime);
            Assert.True(isHung, "Process should be detected as hung when heartbeat timestamp is older than timeout");
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    [Fact]
    public void HeartbeatMonitor_ValidHeartbeat_ReturnsNotHung()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "WatchdogTests_" + Guid.NewGuid());
        Directory.CreateDirectory(tempDir);

        try
        {
            string heartbeatFile = Path.Combine(tempDir, "heartbeat.json");
            var logger = new WatchdogLogger(Path.Combine(tempDir, "test.log"));
            var monitor = new HeartbeatMonitor(
                logger,
                customFilePath: heartbeatFile,
                timeout: TimeSpan.FromSeconds(15),
                startupGracePeriod: TimeSpan.FromSeconds(5));

            var currentProc = Process.GetCurrentProcess();
            var startTime = DateTime.UtcNow.AddSeconds(-20);

            // Write fresh heartbeat (2 seconds ago)
            var payload = new
            {
                pid = currentProc.Id,
                timestampUtc = DateTime.UtcNow.AddSeconds(-2),
                uiResponsive = true
            };
            File.WriteAllText(heartbeatFile, JsonSerializer.Serialize(payload));

            bool isHung = monitor.IsProcessHung(currentProc, startTime);
            Assert.False(isHung, "Process should NOT be detected as hung when heartbeat is fresh");
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    [Fact]
    public void HeartbeatMonitor_Respects_StartupGracePeriod()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "WatchdogTests_" + Guid.NewGuid());
        Directory.CreateDirectory(tempDir);

        try
        {
            string heartbeatFile = Path.Combine(tempDir, "non_existent_heartbeat.json");
            var logger = new WatchdogLogger(Path.Combine(tempDir, "test.log"));
            var monitor = new HeartbeatMonitor(
                logger,
                customFilePath: heartbeatFile,
                timeout: TimeSpan.FromSeconds(10),
                startupGracePeriod: TimeSpan.FromSeconds(30));

            var currentProc = Process.GetCurrentProcess();
            var startTime = DateTime.UtcNow.AddSeconds(-5); // Only 5s since startup

            // Even though heartbeat file doesn't exist, grace period (30s) hasn't passed
            bool isHung = monitor.IsProcessHung(currentProc, startTime);
            Assert.False(isHung, "Process should NOT be reported hung during startup grace period");
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    [Fact]
    public void MaintenanceSignal_Lifecycle_CreateCheckAndClear()
    {
        // 1. ניקוי מקדים
        LessonKiosk.Core.MaintenanceSignal.ClearSignal();
        Assert.False(File.Exists(LessonKiosk.Core.MaintenanceSignal.GetSignalFilePath()));

        // 2. יצירת סיגנל יציאה לתחזוקה
        LessonKiosk.Core.MaintenanceSignal.CreateSignal(100, "TestAdminExit");
        Assert.True(File.Exists(LessonKiosk.Core.MaintenanceSignal.GetSignalFilePath()));

        // 3. בדיקה ופינוי הסיגנל (כפי שמבצע ה-Watchdog)
        bool hasSignal = LessonKiosk.Core.MaintenanceSignal.CheckAndClearSignal(out int exitCode);
        Assert.True(hasSignal);
        Assert.Equal(100, exitCode);
        Assert.False(File.Exists(LessonKiosk.Core.MaintenanceSignal.GetSignalFilePath()));

        // 4. בדיקה נוספת כאשר הקובץ כבר אינו קיים
        bool secondCheck = LessonKiosk.Core.MaintenanceSignal.CheckAndClearSignal(out _);
        Assert.False(secondCheck);

        // 5. ClearSignal מוחק קובץ קיים
        LessonKiosk.Core.MaintenanceSignal.CreateSignal(101, "TestUpdate");
        Assert.True(File.Exists(LessonKiosk.Core.MaintenanceSignal.GetSignalFilePath()));
        LessonKiosk.Core.MaintenanceSignal.ClearSignal();
        Assert.False(File.Exists(LessonKiosk.Core.MaintenanceSignal.GetSignalFilePath()));
    }

    [Fact]
    public void AttachedProcess_Win32GetExitCodeProcess_RetrievesExitCodeCorrectly()
    {
        if (!OperatingSystem.IsWindows())
            return;

        // הפעלת תהליך זמני שמסתיים עם קוד 100 (כמו יציאת תחזוקת מנהל)
        var psi = new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = "/c exit 100",
            CreateNoWindow = true,
            UseShellExecute = false
        };

        using var process = Process.Start(psi);
        Assert.NotNull(process);
        int pid = process.Id;

        // פתיחת Win32 handle לתהליך הקיים (בדיוק כפי שה-Watchdog עושה בעת צירוף PID)
        IntPtr hProc = OpenProcess(0x1000 | 0x00100000, false, pid); // PROCESS_QUERY_LIMITED_INFORMATION | SYNCHRONIZE
        Assert.NotEqual(IntPtr.Zero, hProc);

        try
        {
            process.WaitForExit(5000);
            Assert.True(process.HasExited);

            // בדיקת קריאת קוד היציאה ישירות מה-Handle של Win32
            bool success = GetExitCodeProcess(hProc, out uint exitCode);
            Assert.True(success);
            Assert.Equal(100u, exitCode);
        }
        finally
        {
            CloseHandle(hProc);
        }
    }

    #region Win32 Process API P/Invoke for tests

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
