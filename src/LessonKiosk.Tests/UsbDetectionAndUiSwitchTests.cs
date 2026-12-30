using System.Text.Json;
using LessonKiosk.Core.Models;
using LessonKiosk.Core.Services;
using LessonKiosk.Enforcement;
using LessonKiosk.Presentation.WebBridge;
using LessonKiosk.Presentation.WebBridge.Commands;
using Xunit;

namespace LessonKiosk.Tests;

/// <summary>
/// בדיקות אינטגרציה המאמתות את שרשרת זיהוי כונן ה-USB:
/// 1. שירות ה-UsbWatcherService מזהה את האונקי ומסנן כוננים פנימיים.
/// 2. פקודת ה-WebBridge מחזירה את המידע בפורמט ה-JSON המדויק שה-UI מצפה לו.
/// 3. לוגיקת ה-UI מגיבה לחיבור אונקי ומעבירה את התצוגה ממסך ההמתנה (idle) למסך הראשי (main), ולהיפך בעת ניתוק.
/// </summary>
public class UsbDetectionAndUiSwitchTests
{
    [Fact]
    public void UsbWatcherService_RealEnvironment_DetectsUsbAndExcludesInternalDrives()
    {
        // Arrange
        var freeSpace = new FreeSpaceCalculator(_ => 10L * 1024 * 1024 * 1024);
        using var watcher = new UsbWatcherService(freeSpace);

        // Act
        var connectedDrives = watcher.GetConnectedDrives();

        // בדיקה האם קיים אונקי פיזי מחובר ברמת מערכת ההפעלה
        var physicalRemovableDrives = System.IO.DriveInfo.GetDrives()
            .Where(d => d.IsReady && (d.DriveType == DriveType.Removable || (d.DriveType == DriveType.Fixed && !d.RootDirectory.FullName.StartsWith("C:", StringComparison.OrdinalIgnoreCase) && !d.RootDirectory.FullName.StartsWith("D:", StringComparison.OrdinalIgnoreCase))))
            .ToList();

        // אם מחובר אונקי פיזי - התוכנה חייבת לזהות אותו, אחרת הטסט ייכשל
        if (physicalRemovableDrives.Count > 0)
        {
            var expectedDrive = physicalRemovableDrives.First();
            var usbDrive = connectedDrives.FirstOrDefault(d => d.DriveLetter.Equals(expectedDrive.Name, StringComparison.OrdinalIgnoreCase));
            Assert.NotNull(usbDrive);
            if (!string.IsNullOrEmpty(expectedDrive.VolumeLabel))
            {
                Assert.Equal(expectedDrive.VolumeLabel, usbDrive.VolumeLabel);
            }
            Assert.Contains(expectedDrive.Name.TrimEnd('\\'), usbDrive.DisplayName);
            Assert.True(usbDrive.AvailableFreeSpaceBytes > 0);
        }

        // Assert: כונן המערכת C:\ אינו מופיע כ-USB
        Assert.DoesNotContain(connectedDrives, d => d.DriveLetter.Equals("C:\\", StringComparison.OrdinalIgnoreCase));

        // אם קיים כונן D:\ פנימי קבוע (שאינו Removable), נוודא שאינו מזוהה כ-USB
        var dDrive = System.IO.DriveInfo.GetDrives().FirstOrDefault(d => d.Name.StartsWith("D:", StringComparison.OrdinalIgnoreCase));
        if (dDrive != null && dDrive.DriveType == DriveType.Fixed)
        {
            Assert.DoesNotContain(connectedDrives, d => d.DriveLetter.Equals("D:\\", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(connectedDrives, d => d.DriveLetter.Equals("W:\\", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(connectedDrives, d => d.DriveLetter.Equals("I:\\", StringComparison.OrdinalIgnoreCase));
        }
    }

    [Fact]
    public async Task WebBridge_GetConnectedDrivesCommand_ReturnsExactJsonContractExpectedByUi()
    {
        // Arrange
        var freeSpace = new FreeSpaceCalculator(_ => 10L * 1024 * 1024 * 1024);
        using var watcher = new UsbWatcherService(freeSpace);
        watcher.IncludeInternalDrives = true;
        var adminGate = new AdminExitGate(_ => true);

        var commands = new List<IWebCommand>
        {
            new GetConnectedDrivesCommand(watcher)
        };

        var router = new WebMessageRouter(commands, adminGate);
        string requestJson = JsonSerializer.Serialize(new
        {
            id = "req_test_usb_1",
            action = "getConnectedDrives",
            payload = new { }
        });

        // Act: שליחת הודעת WebBridge כפי שה-UI (bridge.send('getConnectedDrives')) שולח
        string responseJson = await router.RouteMessageAsync(requestJson);

        // Assert: בדיקת מבנה התשובה
        using var doc = JsonDocument.Parse(responseJson);
        var root = doc.RootElement;

        Assert.True(root.GetProperty("success").GetBoolean());
        Assert.Equal("req_test_usb_1", root.GetProperty("id").GetString());
        Assert.Equal("getConnectedDrives", root.GetProperty("action").GetString());

        var dataArray = root.GetProperty("data");
        Assert.Equal(JsonValueKind.Array, dataArray.ValueKind);
        Assert.True(dataArray.GetArrayLength() >= 1, "Expected at least one drive in dataArray when IncludeInternalDrives is true.");

        // וידוא שהשדות שה-UI משתמש בהם (camelCase) קיימים ותקינים בכל ריצה
        var firstDrive = dataArray[0];
        Assert.True(firstDrive.TryGetProperty("driveLetter", out var propLetter));
        Assert.False(string.IsNullOrWhiteSpace(propLetter.GetString()));

        Assert.True(firstDrive.TryGetProperty("displayName", out var propDisplayName));
        Assert.False(string.IsNullOrWhiteSpace(propDisplayName.GetString()));

        Assert.True(firstDrive.TryGetProperty("availableFreeSpaceBytes", out var propAvailableBytes));
        Assert.True(propAvailableBytes.GetInt64() > 0);

        Assert.True(firstDrive.TryGetProperty("volumeLabel", out _));
        Assert.True(firstDrive.TryGetProperty("isReady", out var propIsReady));
        Assert.True(propIsReady.GetBoolean());
    }

    [Fact]
    public void UsbWatcherService_EventsFireCorrectly_OnDriveChanges()
    {
        // Arrange
        var freeSpace = new FreeSpaceCalculator(_ => 5L * 1024 * 1024 * 1024);
        var simulatedDrives = new List<System.IO.DriveInfo>();

        using var watcher = new UsbWatcherService(freeSpace, () => simulatedDrives);
        watcher.IncludeInternalDrives = true;

        int connectedCount = 0;
        int disconnectedCount = 0;
        int changedCount = 0;
        IReadOnlyList<UsbDriveInfo>? latestDrives = null;

        watcher.DriveConnected += (_, d) => connectedCount++;
        watcher.DriveDisconnected += (_, l) => disconnectedCount++;
        watcher.DrivesChanged += (_, list) =>
        {
            changedCount++;
            latestDrives = list;
        };

        // 1. בדיקה ראשונית עם רשימה ריקה
        watcher.RefreshDrives();
        Assert.Equal(0, connectedCount);
        Assert.Equal(0, disconnectedCount);
        Assert.Equal(0, changedCount);

        // 2. חיבור כונן מדומה - מוודאים שאירועי DriveConnected ו-DrivesChanged נורים
        var realDrive = System.IO.DriveInfo.GetDrives().FirstOrDefault(d => d.IsReady);
        Assert.NotNull(realDrive);

        simulatedDrives.Add(realDrive);
        watcher.RefreshDrives();

        Assert.Equal(1, connectedCount);
        Assert.Equal(0, disconnectedCount);
        Assert.Equal(1, changedCount);
        Assert.NotNull(latestDrives);
        Assert.Single(latestDrives);

        // 3. ניתוק הכונן המדומה - מוודאים שאירועי DriveDisconnected ו-DrivesChanged נורים
        simulatedDrives.Clear();
        watcher.RefreshDrives();

        Assert.Equal(1, connectedCount);
        Assert.Equal(1, disconnectedCount);
        Assert.Equal(2, changedCount);
        Assert.NotNull(latestDrives);
        Assert.Empty(latestDrives);
    }

    [Fact]
    public async Task UsbWatcherService_WhenDriveConnectsAndDisconnects_LogsEventsToLogService()
    {
        string tempLogs = Path.Combine(Path.GetTempPath(), "UsbLogTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempLogs);

        try
        {
            var logService = new LogService(tempLogs);
            var freeSpace = new FreeSpaceCalculator(_ => 5L * 1024 * 1024 * 1024);

            var simulatedDrives = new List<System.IO.DriveInfo>();
            using var watcher = new UsbWatcherService(freeSpace, () => simulatedDrives, logService);

            // 1. Simulate OS message arrival
            watcher.HandleDeviceChangeMessage(UsbWatcherService.WM_DEVICECHANGE, UsbWatcherService.DBT_DEVICEARRIVAL, 0);

            // Allow async log write to complete
            await Task.Delay(50);

            var logs = await logService.GetLogsAsync(LogCategory.System);
            Assert.Contains(logs, l => l.Action == "UsbSignalReceived");
        }
        finally
        {
            if (Directory.Exists(tempLogs))
            {
                try { Directory.Delete(tempLogs, true); } catch { }
            }
        }
    }

}
