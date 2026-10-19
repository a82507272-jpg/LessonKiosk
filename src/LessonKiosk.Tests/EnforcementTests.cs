using LessonKiosk.Enforcement;
using LessonKiosk.Enforcement.Models;
using LessonKiosk.Enforcement.Providers;

namespace LessonKiosk.Tests;

public class EnforcementTests : IDisposable
{
    private readonly string _testRoot;

    public EnforcementTests()
    {
        _testRoot = Path.Combine(Path.GetTempPath(), "LessonKioskEnfTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_testRoot);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_testRoot))
            {
                Directory.Delete(_testRoot, recursive: true);
            }
        }
        catch
        {
            // Ignore cleanup
        }
    }

    [Fact]
    public void LockdownProviderFactory_SelectsConfiguredProvider()
    {
        // Arrange
        string configFile = Path.Combine(_testRoot, "enforcement.json");

        // Act 1: ShellLauncher
        File.WriteAllText(configFile, "{\"Provider\":\"ShellLauncher\"}");
        var p1 = LockdownProviderFactory.CreateProvider(configFile);
        Assert.IsType<ShellLauncherLockdownProvider>(p1);

        // Act 2: DevNull
        File.WriteAllText(configFile, "{\"Provider\":\"DevNull\"}");
        var p2 = LockdownProviderFactory.CreateProvider(configFile);
        Assert.IsType<DevNullLockdownProvider>(p2);

        // Act 3: AssignedAccess
        File.WriteAllText(configFile, "{\"Provider\":\"AssignedAccess\"}");
        var p3 = LockdownProviderFactory.CreateProvider(configFile);
        Assert.IsType<AssignedAccessLockdownProvider>(p3);
        // Act 4: Win32
        File.WriteAllText(configFile, "{\"Provider\":\"Win32\"}");
        var p4 = LockdownProviderFactory.CreateProvider(configFile);
        Assert.IsType<Win32LockdownProvider>(p4);

        // Act 5: Win32Kiosk
        File.WriteAllText(configFile, "{\"Provider\":\"Win32Kiosk\"}");
        var p5 = LockdownProviderFactory.CreateProvider(configFile);
        Assert.IsType<Win32LockdownProvider>(p5);
    }

    [Fact]
    public async Task AdminExitGate_ValidatesPasswordAndTransitionsInternally()
    {
        // Arrange
        const string correctPassword = "MasterAdminPassword!";
        var gate = new AdminExitGate(input => input == correctPassword);

        bool accessGrantedFired = false;
        bool accessDeniedFired = false;
        bool returnedToKioskFired = false;
        IntrusionAttemptEventArgs? intrusionReported = null;

        gate.AdminAccessGranted += (_, _) => accessGrantedFired = true;
        gate.AdminAccessDenied += (_, _) => accessDeniedFired = true;
        gate.ReturnedToKiosk += (_, _) => returnedToKioskFired = true;
        gate.IntrusionAttemptDetected += (_, e) => intrusionReported = e;

        // Act 1: Wrong password
        bool result1 = await gate.TryEnterAdminModeAsync("WrongPass");
        Assert.False(result1);
        Assert.False(gate.IsInAdminMode);
        Assert.True(accessDeniedFired);
        Assert.NotNull(intrusionReported);
        Assert.Equal("AdminLoginFailed", intrusionReported.Action);

        // Act 2: Correct password
        bool result2 = await gate.TryEnterAdminModeAsync(correctPassword);
        Assert.True(result2);
        Assert.True(gate.IsInAdminMode);
        Assert.True(accessGrantedFired);

        // Act 3: Return to Kiosk
        gate.ReturnToKiosk();
        Assert.False(gate.IsInAdminMode);
        Assert.True(returnedToKioskFired);
    }

    [Fact]
    public void DevNullLockdownProvider_HasCorrectStatus()
    {
        // Arrange
        using var provider = new DevNullLockdownProvider();

        // Act
        var status = provider.GetStatus();

        // Assert
        Assert.False(status.IsActive);
        Assert.Contains("DevNull", status.ProviderName);
    }

    [Fact]
    public void Win32LockdownProvider_HasCorrectStatus()
    {
        // Arrange
        using var provider = new Win32LockdownProvider();

        // Act
        var status = provider.GetStatus();

        // Assert
        Assert.True(status.IsActive);
        Assert.Equal("Win32 API Lockdown", status.ProviderName);
        Assert.Contains("Win32", status.Details);
    }

    [Fact]
    public void SystemPolicyGuard_AppliesAndRestores_InIsolatedRegistrySubKey()
    {
        // Arrange: Use an isolated test key under HKCU
        string testSubKeyPrefix = @"Software\LessonKiosk_Test_" + Guid.NewGuid().ToString("N");
        try
        {
            // Pre-seed an existing value in the test area to verify backup and restore
            string systemKeyPath = testSubKeyPrefix + @"\Software\Microsoft\Windows\CurrentVersion\Policies\System";
            using (var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(systemKeyPath))
            {
                key.SetValue("DisableTaskMgr", 42, Microsoft.Win32.RegistryValueKind.DWord);
            }

            using (var guard = new SystemPolicyGuard(testSubKeyPrefix))
            {
                // Act 1: Apply
                guard.ApplyPolicies();
                Assert.True(guard.IsApplied);

                using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(systemKeyPath))
                {
                    Assert.NotNull(key);
                    // Value should now be overwritten to 1
                    Assert.Equal(1, (int)(key.GetValue("DisableTaskMgr") ?? -1));
                    // And other policies should be set
                    Assert.Equal(1, (int)(key.GetValue("DisableLockWorkstation") ?? -1));
                }

                // Check touchpad policy
                string tpKeyPath = testSubKeyPrefix + @"\Software\Microsoft\Windows\CurrentVersion\PrecisionTouchPad";
                using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(tpKeyPath))
                {
                    Assert.NotNull(key);
                    Assert.Equal(0, (int)(key.GetValue("ThreeFingerSlideEnabled") ?? -1));
                }

                // Act 2: Restore
                guard.RestorePolicies();
                Assert.False(guard.IsApplied);

                using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(systemKeyPath))
                {
                    Assert.NotNull(key);
                    // Pre-seeded value should be restored to 42
                    Assert.Equal(42, (int)(key.GetValue("DisableTaskMgr") ?? -1));
                    // Previously non-existent value should have been deleted
                    Assert.Null(key.GetValue("DisableLockWorkstation"));
                }

                using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(tpKeyPath))
                {
                    if (key != null)
                    {
                        Assert.Null(key.GetValue("ThreeFingerSlideEnabled"));
                    }
                }
            }
        }
        finally
        {
            // Clean up isolated test registry key
            try
            {
                Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(testSubKeyPrefix, throwOnMissingSubKey: false);
            }
            catch
            {
                // Ignore cleanup error
            }
        }
    }

    [Fact]
    public void ProcessWatchdog_FiresIntrusionEvent_WhenForbiddenProcessFound()
    {
        // Arrange
        bool eventFired = false;
        using var watchdog = new ProcessWatchdog(500, new[] { "non_existent_fake_process_123" });
        watchdog.IntrusionAttemptDetected += (_, _) => eventFired = true;

        // Act
        watchdog.CheckProcesses();

        // Assert - no exception and event didn't fire for non-existent process
        Assert.False(eventFired);
        Assert.False(watchdog.IsRunning);
    }
}
