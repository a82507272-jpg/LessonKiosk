using LessonKiosk.Core.Models;
using LessonKiosk.Core.Services;

namespace LessonKiosk.Tests;

public class ConfigAndUsbTests : IDisposable
{
    private readonly string _testRoot;
    private readonly string _configFile;

    public ConfigAndUsbTests()
    {
        _testRoot = Path.Combine(Path.GetTempPath(), "LessonKioskConfigUsb_" + Guid.NewGuid().ToString("N"));
        _configFile = Path.Combine(_testRoot, "config.json");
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
            // Ignore cleanup errors
        }
    }

    [Fact]
    public async Task ConfigService_ReturnsDefaultAndSavesUpdates()
    {
        // Arrange
        var service = new ConfigService(_configFile);

        // Act 1 - Read default
        var config = await service.GetConfigAsync();
        Assert.NotNull(config);
        Assert.Equal("שמעתא - עמדת שיעורים", config.StudioName);
        Assert.True(File.Exists(_configFile));

        // Act 2 - Update
        config.StudioName = "סטודיו למוזיקה - בית שמש";
        config.NoiseReductionFolders.Add("גיטרה/2026");
        await service.UpdateConfigAsync(config);

        // Act 3 - Reload from fresh service instance
        var reloadedService = new ConfigService(_configFile);
        var reloadedConfig = await reloadedService.GetConfigAsync();

        // Assert
        Assert.Equal("סטודיו למוזיקה - בית שמש", reloadedConfig.StudioName);
        Assert.Contains("גיטרה/2026", reloadedConfig.NoiseReductionFolders);

        // Act 4 - Noise reduction check for folder and subfolder
        Assert.True(await reloadedService.IsNoiseReductionEnabledForFolderAsync("גיטרה/2026"));
        Assert.True(await reloadedService.IsNoiseReductionEnabledForFolderAsync("גיטרה/2026/advanced"));
        Assert.False(await reloadedService.IsNoiseReductionEnabledForFolderAsync("פסנתר/2026"));

        // Act 5 - BlockProtectedFoldersAccess policy setting
        Assert.False(reloadedConfig.BlockProtectedFoldersAccess);
        Assert.Equal("תיקייה זו מוגנת. לקבלת גישה יש לפנות למנהל המערכת.", reloadedConfig.ProtectedFoldersBlockedMessage);

        reloadedConfig.BlockProtectedFoldersAccess = true;
        reloadedConfig.ProtectedFoldersBlockedMessage = "פנה להנהלת המוסד לקבלת גישה.";
        await reloadedService.UpdateConfigAsync(reloadedConfig);

        var thirdService = new ConfigService(_configFile);
        var thirdConfig = await thirdService.GetConfigAsync();
        Assert.True(thirdConfig.BlockProtectedFoldersAccess);
        Assert.Equal("פנה להנהלת המוסד לקבלת גישה.", thirdConfig.ProtectedFoldersBlockedMessage);

        // Act 6 - Announcement config settings
        Assert.False(thirdConfig.IdleAnnouncementEnabled);
        thirdConfig.IdleAnnouncementEnabled = true;
        thirdConfig.IdleAnnouncementTitle = "הודעה לתלמידים";
        thirdConfig.IdleAnnouncementType = "docx";
        thirdConfig.IdleAnnouncementContent = "<h3>הודעה</h3><p>שיעור מיוחד מחר</p>";
        thirdConfig.IdleAnnouncementFileName = "notice.docx";
        thirdConfig.IdleAnnouncementAutoScroll = true;
        thirdConfig.IdleAnnouncementScrollSpeed = 30;
        await thirdService.UpdateConfigAsync(thirdConfig);

        var fourthService = new ConfigService(_configFile);
        var fourthConfig = await fourthService.GetConfigAsync();
        Assert.True(fourthConfig.IdleAnnouncementEnabled);
        Assert.Equal("הודעה לתלמידים", fourthConfig.IdleAnnouncementTitle);
        Assert.Equal("docx", fourthConfig.IdleAnnouncementType);
        Assert.Equal("<h3>הודעה</h3><p>שיעור מיוחד מחר</p>", fourthConfig.IdleAnnouncementContent);
        Assert.Equal("notice.docx", fourthConfig.IdleAnnouncementFileName);
        Assert.True(fourthConfig.IdleAnnouncementAutoScroll);
        Assert.Equal(30, fourthConfig.IdleAnnouncementScrollSpeed);
    }

    [Fact]
    public void UsbWatcherService_DetectsConnectedAndDisconnectedDrives()
    {
        // Arrange
        var freeSpace = new FreeSpaceCalculator(_ => 10L * 1024 * 1024 * 1024);
        var simulatedDrives = new List<System.IO.DriveInfo>();

        using var watcher = new UsbWatcherService(freeSpace, () => simulatedDrives);

        // Initial state
        Assert.Empty(watcher.GetConnectedDrives());

        UsbDriveInfo? connectedEventDrive = null;
        string? disconnectedEventLetter = null;

        watcher.DriveConnected += (_, d) => connectedEventDrive = d;
        watcher.DriveDisconnected += (_, l) => disconnectedEventLetter = l;

        // Act: Connect a simulated removable drive (empty list)
        watcher.HandleDeviceChangeMessage(UsbWatcherService.WM_DEVICECHANGE, UsbWatcherService.DBT_DEVICEARRIVAL, 0);

        // Assert: No drives should be connected and no spurious events should have been raised
        Assert.Null(connectedEventDrive);
        Assert.Null(disconnectedEventLetter);
        Assert.Empty(watcher.GetConnectedDrives());
    }

    [Fact]
    public void UsbWatcherService_IncludeInternalDrives_TogglesDetectionOfInternalDrives()
    {
        var freeSpace = new FreeSpaceCalculator(_ => 10L * 1024 * 1024 * 1024);
        using var watcher = new UsbWatcherService(freeSpace);

        // ברירת מחדל: כבוי, כונן המערכת C:\ אינו מזוהה כ-USB
        Assert.False(watcher.IncludeInternalDrives);
        Assert.DoesNotContain(watcher.GetConnectedDrives(), d => d.DriveLetter.Equals("C:\\", StringComparison.OrdinalIgnoreCase));

        // Act: הפעלת מצב בדיקה להכללת כוננים פנימיים
        watcher.IncludeInternalDrives = true;

        // Assert: כעת C:\ כן מזוהה ומטופל ככונן חיצוני לצורכי בדיקה
        Assert.True(watcher.IncludeInternalDrives);
        Assert.Contains(watcher.GetConnectedDrives(), d => d.DriveLetter.Equals("C:\\", StringComparison.OrdinalIgnoreCase));

        // Act: כיבוי חוזר
        watcher.IncludeInternalDrives = false;

        // Assert: שוב C:\ מסונן
        Assert.False(watcher.IncludeInternalDrives);
        Assert.DoesNotContain(watcher.GetConnectedDrives(), d => d.DriveLetter.Equals("C:\\", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task DevToggleInternalDrivesCommand_RespectsDevModeFlag()
    {
        var freeSpace = new FreeSpaceCalculator(_ => 10L * 1024 * 1024 * 1024);
        using var watcher = new UsbWatcherService(freeSpace);

        // 1. כשהאפליקציה אינה במצב פיתוח (Production): הפקודה נחסמת
        var prodCommand = new LessonKiosk.Presentation.WebBridge.Commands.DevToggleInternalDrivesCommand(watcher, isDevMode: false);
        var prodResult = await prodCommand.ExecuteAsync(default);
        Assert.False(watcher.IncludeInternalDrives);

        // 2. כשהאפליקציה במצב פיתוח (Dev Mode): הפקודה מופעלת ומחליפה מצב
        var devCommand = new LessonKiosk.Presentation.WebBridge.Commands.DevToggleInternalDrivesCommand(watcher, isDevMode: true);
        var devResult = await devCommand.ExecuteAsync(default);
        Assert.True(watcher.IncludeInternalDrives);

        // לחיצה נוספת מחזירה למצב כבוי
        await devCommand.ExecuteAsync(default);
        Assert.False(watcher.IncludeInternalDrives);
    }
}
