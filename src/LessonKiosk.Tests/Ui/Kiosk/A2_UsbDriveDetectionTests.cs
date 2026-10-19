using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using LessonKiosk.Tests.Ui.Infrastructure;
using Microsoft.Playwright;
using Xunit;

namespace LessonKiosk.Tests.Ui.Kiosk;

[Trait("Category", "UI")]
public class A2_UsbDriveDetectionTests : UiTestBase
{
    public A2_UsbDriveDetectionTests(PlaywrightFixture fixture) : base(fixture)
    {
    }

    [Fact]
    public async Task A2_UsbLifecycleAndDriveSelectionFlow()
    {
        // מתחילים ללא כוננים
        await SetupAndNavigateKioskAsync(defaultDrivesJson: "[]");

        var idleView = Page.Locator("#view-idle");
        var mainView = Page.Locator("#view-main");
        await Assertions.Expect(idleView).ToHaveClassAsync(new Regex("active"));

        // -------------------------------------------------------------
        // שלב 1 [מקורי: A2_01, A2_04]: חיבור כונן מעביר למסך הראשי ומציג שטח פנוי
        // -------------------------------------------------------------
        var driveE = new[]
        {
            new
            {
                driveLetter = "E:\\",
                displayName = "SanDisk 32GB (E:) - 10.0 GB פנוי",
                availableFreeSpaceBytes = 10737418240L,
                totalFreeSpaceBytes = 10737418240L,
                volumeLabel = "SanDisk 32GB"
            }
        };

        await SetBridgeResponseAsync("getConnectedDrives", driveE);
        await EmitBridgeEventAsync("drivesChanged", driveE);

        await Assertions.Expect(mainView).ToHaveClassAsync(new Regex("active"));
        await Assertions.Expect(idleView).Not.ToHaveClassAsync(new Regex("active"));

        var diskStat = Page.Locator("#stat-disk-free");
        await Assertions.Expect(diskStat).ToBeVisibleAsync();
        var statText = await diskStat.TextContentAsync();
        Assert.Contains("10 GB", statText);
        Assert.Contains("E:", statText);

        // -------------------------------------------------------------
        // שלב 2 [מקורי: A2_08]: כפתור "ארגן ב-USB" פותח את מודאל סייר הקבצים
        // -------------------------------------------------------------
        await Page.Locator("#card-action-copy").ClickAsync();

        var btnOrganize = Page.Locator("#btn-organize-usb");
        await Assertions.Expect(btnOrganize).ToBeVisibleAsync();
        await btnOrganize.ClickAsync();

        var modalOverlay = Page.Locator(".fe-modal-overlay");
        var modalWindow = Page.Locator(".fe-modal-window");
        await Assertions.Expect(modalOverlay).ToBeVisibleAsync();
        await Assertions.Expect(modalWindow).ToBeVisibleAsync();

        var closeBtn = Page.Locator("#fe-modal-close-btn");
        await closeBtn.ClickAsync();
        await Assertions.Expect(modalOverlay).Not.ToBeVisibleAsync();

        // -------------------------------------------------------------
        // שלב 3 [מקורי: A2_03, A2_05]: חיבור כונן נוסף ובחירה בתפריט
        // -------------------------------------------------------------
        var multiDrives = new[]
        {
            new { driveLetter = "E:\\", displayName = "Kingston (E:) - 8.0 GB פנוי", availableFreeSpaceBytes = 8589934592L, totalFreeSpaceBytes = 8589934592L, volumeLabel = "Kingston" },
            new { driveLetter = "F:\\", displayName = "SanDisk (F:) - 16.0 GB פנוי", availableFreeSpaceBytes = 17179869184L, totalFreeSpaceBytes = 17179869184L, volumeLabel = "SanDisk" }
        };

        await SetBridgeResponseAsync("getConnectedDrives", multiDrives);
        await EmitBridgeEventAsync("drivesChanged", multiDrives);

        var selectDropdown = Page.Locator("#target-drive-select");
        await Assertions.Expect(selectDropdown).ToBeAttachedAsync();

        var options = selectDropdown.Locator("option");
        await Assertions.Expect(options).ToHaveCountAsync(2);

        // בחירת כונן F
        await selectDropdown.SelectOptionAsync("F:\\");
        var selectedVal = await selectDropdown.InputValueAsync();
        Assert.Equal("F:\\", selectedVal);

        // חזרה למסך הראשי
        await Page.Locator("#btn-back-to-main").ClickAsync();
        await Assertions.Expect(mainView).ToHaveClassAsync(new Regex("active"));

        // -------------------------------------------------------------
        // שלב 4 [מקורי: A2_02]: ניתוק כל הכוננים מחזיר למסך ההמתנה
        // -------------------------------------------------------------
        await SetBridgeResponseAsync("getConnectedDrives", new object[] { });
        await EmitBridgeEventAsync("drivesChanged", new object[] { });

        await Assertions.Expect(idleView).ToHaveClassAsync(new Regex("active"));
        await Assertions.Expect(mainView).Not.ToHaveClassAsync(new Regex("active"));

        // -------------------------------------------------------------
        // שלב 5 [מקורי: A2_06]: חיבור וניתוק מהירים שומרים על עקביות המצב
        // -------------------------------------------------------------
        await EmitBridgeEventAsync("drivesChanged", driveE);
        await EmitBridgeEventAsync("drivesChanged", new object[] { });
        await EmitBridgeEventAsync("drivesChanged", driveE);

        await Assertions.Expect(mainView).ToHaveClassAsync(new Regex("active"));

        await SetBridgeResponseAsync("getConnectedDrives", new object[] { });
        await EmitBridgeEventAsync("drivesChanged", new object[] { });

        await Assertions.Expect(idleView).ToHaveClassAsync(new Regex("active"));
    }

    [Fact]
    public async Task A2_UsbConnectedOnPageLoadFlow()
    {
        // -------------------------------------------------------------
        // שלב 1 [מקורי: A2_07]: כונן מחובר כבר בעת טעינת הדף מפעיל מיידית את המסך הראשי
        // -------------------------------------------------------------
        var initialDrive = @"[{
            ""driveLetter"": ""G:\\"",
            ""displayName"": ""FastDrive (G:) - 32 GB פנוי"",
            ""availableFreeSpaceBytes"": 34359738368,
            ""totalFreeSpaceBytes"": 34359738368,
            ""volumeLabel"": ""FastDrive""
        }]";

        await SetupAndNavigateKioskAsync(defaultDrivesJson: initialDrive);

        var mainView = Page.Locator("#view-main");
        await Assertions.Expect(mainView).ToHaveClassAsync(new Regex("active"));
    }
}
