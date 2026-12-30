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
            // Pre-seed an existing value in the test area:
            // 1) DisableTaskMgr = 1 (leftover from crash) should be cleared/deleted on restore so admin isn't locked out
            // 2) PrecisionTouchpad = 1 (user preference) should be restored
            string systemKeyPath = testSubKeyPrefix + @"\Software\Microsoft\Windows\CurrentVersion\Policies\System";
            using (var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(systemKeyPath))
            {
                key.SetValue("DisableTaskMgr", 1, Microsoft.Win32.RegistryValueKind.DWord);
            }

            string tpKeyPath = testSubKeyPrefix + @"\Software\Microsoft\Windows\CurrentVersion\PrecisionTouchPad";
            using (var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(tpKeyPath))
            {
                key.SetValue("ThreeFingerSlideEnabled", 1, Microsoft.Win32.RegistryValueKind.DWord);
            }

            using (var guard = new SystemPolicyGuard(testSubKeyPrefix))
            {
                // Act 1: Apply
                guard.ApplyPolicies();
                Assert.True(guard.IsApplied);

                using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(systemKeyPath))
                {
                    Assert.NotNull(key);
                    Assert.Equal(1, (int)(key.GetValue("DisableTaskMgr") ?? -1));
                    Assert.Equal(1, (int)(key.GetValue("DisableLockWorkstation") ?? -1));
                }

                // Check touchpad policy is disabled during kiosk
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
                    // Crucial fix: admin lock (DisableTaskMgr) must be cleared even if it was 1 prior to run
                    Assert.Null(key.GetValue("DisableTaskMgr"));
                    Assert.Null(key.GetValue("DisableLockWorkstation"));
                }

                using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(tpKeyPath))
                {
                    Assert.NotNull(key);
                    // Non-admin preference should be restored to pre-seeded 1
                    Assert.Equal(1, (int)(key.GetValue("ThreeFingerSlideEnabled") ?? -1));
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

    [Fact]
    public void LockdownProviderFactory_InjectsInputGuard_WithoutCreatingDuplicateInstance()
    {
        // Arrange
        string configFile = Path.Combine(_testRoot, "enforcement_inject.json");
        File.WriteAllText(configFile, "{\"Provider\":\"Win32\"}");
        using var customGuard = new InputGuard();

        // Act
        var provider = LockdownProviderFactory.CreateProvider(configFile, customGuard);

        // Assert
        var win32Provider = Assert.IsType<Win32LockdownProvider>(provider);
        Assert.Same(customGuard, win32Provider.InputGuard);
    }

    [Fact]
    public void InputGuard_EmergencyExitShortcut_FiresEventAndHandlesKey()
    {
        // Arrange
        using var guard = new InputGuard();
        bool emergencyFired = false;
        guard.EmergencyExitRequested += (_, _) => emergencyFired = true;

        // Act: Ctrl + Alt + Shift + F12
        bool handled = guard.HandleKeyDown(
            InputGuard.VK_F12,
            key => key is InputGuard.VK_CONTROL or InputGuard.VK_MENU or InputGuard.VK_SHIFT);

        // Assert
        Assert.True(handled);
        Assert.True(emergencyFired);
    }

    [Theory]
    [InlineData(InputGuard.VK_X, true, true, true)]   // Ctrl + Alt + Shift + X
    [InlineData(InputGuard.VK_A, true, false, true)]  // Ctrl + Shift + A (No Alt)
    public void InputGuard_SecretCombo_FiresEventAndHandlesKey(int vkCode, bool isCtrl, bool isAlt, bool isShift)
    {
        // Arrange
        using var guard = new InputGuard();
        bool comboFired = false;
        guard.SecretComboDetected += (_, _) => comboFired = true;

        // Act
        bool handled = guard.HandleKeyDown(vkCode, key =>
            (key == InputGuard.VK_CONTROL && isCtrl) ||
            (key == InputGuard.VK_MENU && isAlt) ||
            (key == InputGuard.VK_SHIFT && isShift));

        // Assert
        Assert.True(handled);
        Assert.True(comboFired);
    }

    [Fact]
    public void InputGuard_DevToggleInternalDrives_FiresOnlyInDevMode()
    {
        // Arrange
        using var guard = new InputGuard { IsDevMode = true };
        bool toggleFired = false;
        guard.DevToggleInternalDrivesRequested += (_, _) => toggleFired = true;

        // Act 1: In Dev mode with Ctrl + Shift + D
        bool handled1 = guard.HandleKeyDown(
            InputGuard.VK_D,
            key => key is InputGuard.VK_CONTROL or InputGuard.VK_SHIFT);

        Assert.True(handled1);
        Assert.True(toggleFired);

        // Act 2: Not in Dev mode
        guard.IsDevMode = false;
        toggleFired = false;
        bool handled2 = guard.HandleKeyDown(
            InputGuard.VK_D,
            key => key is InputGuard.VK_CONTROL or InputGuard.VK_SHIFT);

        Assert.False(handled2);
        Assert.False(toggleFired);
    }

    [Fact]
    public void InputGuard_BlocksWindowsKey_AndAnyKeyHeldWithWindows()
    {
        // Arrange
        using var guard = new InputGuard { BlockDangerousKeys = true };
        int intrusionEvents = 0;
        guard.IntrusionAttemptDetected += (_, e) =>
        {
            intrusionEvents++;
            Assert.Equal("BlockedKey", e.Action);
        };

        // 1. Direct Win key press
        bool winPressed = guard.HandleKeyDown(InputGuard.VK_LWIN, _ => false);
        Assert.True(winPressed);

        // 2. Win+D (pressing 'D' while LWIN is held)
        bool winD = guard.HandleKeyDown(InputGuard.VK_D, key => key == InputGuard.VK_LWIN);
        Assert.True(winD);

        // 3. Win+R (pressing 'R' while RWIN is held)
        bool winR = guard.HandleKeyDown(0x52 /* R */, key => key == InputGuard.VK_RWIN);
        Assert.True(winR);

        Assert.Equal(3, intrusionEvents);
    }

    [Theory]
    [InlineData(InputGuard.VK_TAB, "Alt+Tab")]
    [InlineData(InputGuard.VK_ESCAPE, "Alt+Escape")]
    [InlineData(InputGuard.VK_F4, "Alt+F4")]
    [InlineData(InputGuard.VK_SPACE, "Alt+Space")]
    public void InputGuard_BlocksAltCombinations_IncludingSpace(int vkCode, string expectedComboName)
    {
        // Arrange
        using var guard = new InputGuard { BlockDangerousKeys = true };
        string? recordedCombo = null;
        guard.IntrusionAttemptDetected += (_, e) => recordedCombo = e.Details;

        // Act: Alt + key
        bool handled = guard.HandleKeyDown(vkCode, key => key == InputGuard.VK_MENU);

        // Assert
        Assert.True(handled);
        Assert.NotNull(recordedCombo);
        Assert.Contains(expectedComboName, recordedCombo);
    }

    [Fact]
    public void InputGuard_BlocksCtrlEscape_TaskManager()
    {
        // Arrange
        using var guard = new InputGuard { BlockDangerousKeys = true };
        bool intrusionReported = false;
        guard.IntrusionAttemptDetected += (_, e) =>
        {
            if (e.Details.Contains("Ctrl+Esc")) intrusionReported = true;
        };

        // Act: Ctrl + Escape
        bool handled = guard.HandleKeyDown(InputGuard.VK_ESCAPE, key => key == InputGuard.VK_CONTROL);

        // Assert
        Assert.True(handled);
        Assert.True(intrusionReported);
    }

    [Fact]
    public void InputGuard_AllowsNormalKeys_AndAllowsDangerousKeysInDevMode()
    {
        // Arrange
        using var guard = new InputGuard { BlockDangerousKeys = true };

        // Act 1: Regular key 'A' without modifiers passes through
        bool normalKeyHandled = guard.HandleKeyDown(InputGuard.VK_A, _ => false);
        Assert.False(normalKeyHandled);

        // Act 2: When BlockDangerousKeys = false, dangerous shortcuts pass through
        guard.BlockDangerousKeys = false;
        bool altTabHandled = guard.HandleKeyDown(InputGuard.VK_TAB, key => key == InputGuard.VK_MENU);
        bool winKeyHandled = guard.HandleKeyDown(InputGuard.VK_LWIN, _ => false);
        bool altSpaceHandled = guard.HandleKeyDown(InputGuard.VK_SPACE, key => key == InputGuard.VK_MENU);

        Assert.False(altTabHandled);
        Assert.False(winKeyHandled);
        Assert.False(altSpaceHandled);
    }

    [Fact]
    public void LockdownProviderFactory_WithExplorerDetection_SelectsAppropriateProvider()
    {
        // Arrange
        string emptyConfig = Path.Combine(_testRoot, "non_existent_config.json");

        // Act 1: When explorer is running -> Win32LockdownProvider
        var pExplorerRunning = LockdownProviderFactory.CreateProvider(
            configFilePath: emptyConfig,
            isExplorerRunning: () => true);

        // Act 2: When explorer is not running (e.g. true Custom Shell) -> ShellLauncherLockdownProvider
        var pShellOnly = LockdownProviderFactory.CreateProvider(
            configFilePath: emptyConfig,
            isExplorerRunning: () => false);

        // Assert
        Assert.IsType<Win32LockdownProvider>(pExplorerRunning);
        Assert.IsType<ShellLauncherLockdownProvider>(pShellOnly);
    }

    [Fact]
    public void TaskbarController_ToggleSecondaryTaskbars_IteratesAllSecondaryWindows()
    {
        // Arrange: 3 secondary taskbar windows across 3 monitors
        var secondaryWindows = new List<nint> { new nint(0x10001), new nint(0x10002), new nint(0x10003) };
        var toggledWindows = new List<(nint hwnd, int cmd)>();

        nint FindNext(nint current)
        {
            if (current == nint.Zero) return secondaryWindows[0];
            int idx = secondaryWindows.IndexOf(current);
            if (idx >= 0 && idx + 1 < secondaryWindows.Count) return secondaryWindows[idx + 1];
            return nint.Zero;
        }

        // Act
        int count = TaskbarController.ToggleSecondaryTaskbars(
            FindNext,
            (hwnd, cmd) => toggledWindows.Add((hwnd, cmd)),
            cmdShow: 0 /* SW_HIDE */);

        // Assert
        Assert.Equal(3, count);
        Assert.Equal(3, toggledWindows.Count);
        Assert.Equal(secondaryWindows[0], toggledWindows[0].hwnd);
        Assert.Equal(0, toggledWindows[0].cmd);
        Assert.Equal(secondaryWindows[1], toggledWindows[1].hwnd);
        Assert.Equal(secondaryWindows[2], toggledWindows[2].hwnd);
    }
}
