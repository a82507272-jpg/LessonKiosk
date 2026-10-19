using System.IO;
using LessonKiosk.App;
using LessonKiosk.Core.Services;
using LessonKiosk.Enforcement;
using LessonKiosk.Enforcement.Providers;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LessonKiosk.Tests;

public class DevModeBootstrapperTests : IDisposable
{
    private readonly string _tempDir;

    public DevModeBootstrapperTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "ShmaataDevModeTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);

        string configDir = Path.Combine(_tempDir, "data", "config");
        Directory.CreateDirectory(configDir);

        // קביעת provider של פרודקשן בקונפיג כדי לבדוק עקיפה במצב dev
        File.WriteAllText(Path.Combine(configDir, "enforcement.json"), @"{ ""provider"": ""ShellLauncher"" }");
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, true);
            }
        }
        catch { }
    }

    [Fact]
    public void AppBootstrapper_WhenDevModeTrue_OverridesEnforcementConfigAndUsesDevNull_AndEnablesInternalDrives()
    {
        // Act - גם אם בקונפיג מוגדר ShellLauncher, מצב dev חייב לדרוס אותו ל-DevNull!
        using var sp = AppBootstrapper.BuildServiceProvider(_tempDir, isDevMode: true);

        // Assert
        var lockdown = sp.GetRequiredService<ILockdownProvider>();
        Assert.IsType<DevNullLockdownProvider>(lockdown);

        var usbWatcher = sp.GetRequiredService<IUsbWatcherService>();
        Assert.True(usbWatcher.IncludeInternalDrives);
    }

    [Fact]
    public void AppBootstrapper_WhenDevModeFalse_RespectsEnforcementConfig_AndInternalDrivesDisabled()
    {
        // Act - כשה-devMode כבוי, נטען ה-provider מהקונפיג (ShellLauncher)
        using var sp = AppBootstrapper.BuildServiceProvider(_tempDir, isDevMode: false);

        // Assert
        var lockdown = sp.GetRequiredService<ILockdownProvider>();
        Assert.IsType<ShellLauncherLockdownProvider>(lockdown);

        var usbWatcher = sp.GetRequiredService<IUsbWatcherService>();
        Assert.False(usbWatcher.IncludeInternalDrives);
    }
}
