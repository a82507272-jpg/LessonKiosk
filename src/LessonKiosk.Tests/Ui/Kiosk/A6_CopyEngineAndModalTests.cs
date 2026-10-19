using System.Text.RegularExpressions;
using System.Threading.Tasks;
using LessonKiosk.Tests.Ui.Infrastructure;
using Microsoft.Playwright;
using Xunit;

namespace LessonKiosk.Tests.Ui.Kiosk;

[Trait("Category", "UI")]
public class A6_CopyEngineAndModalTests : UiTestBase
{
    private const string ConnectedDriveJson = @"[{
        ""driveLetter"": ""E:\\"",
        ""displayName"": ""USB (E:)"",
        ""availableFreeSpaceBytes"": 15000000000,
        ""totalFreeSpaceBytes"": 15000000000,
        ""volumeLabel"": ""USB""
    }]";

    public A6_CopyEngineAndModalTests(PlaywrightFixture fixture) : base(fixture)
    {
    }

    private async Task SelectFirstFileAsync()
    {
        await SetupAndNavigateKioskAsync(defaultDrivesJson: ConnectedDriveJson);
        await Page.Locator("#card-action-copy").ClickAsync();

        var folderRows = Page.Locator("#files-table-body tr.folder-row");
        await folderRows.Filter(new LocatorFilterOptions { HasTextString = "עיון" }).ClickAsync();
        await folderRows.Filter(new LocatorFilterOptions { HasTextString = "בבא קמא" }).ClickAsync();

        var firstRow = Page.Locator("#files-table-body tr.file-row").First;
        await firstRow.ClickAsync();
    }

    [Fact]
    public async Task A6_CopyProgressAndJobCompletedFlow()
    {
        await SelectFirstFileAsync();

        Page.Dialog += async (_, dialog) =>
        {
            try
            {
                await dialog.AcceptAsync();
            }
            catch
            {
                // Ignored during teardown or dismissed dialog
            }
        };

        var modal = Page.Locator("#modal-copy-progress");

        // -------------------------------------------------------------
        // שלב 1 [מקורי: A6_01]: לחיצה על התחל העתקה פותחת את מודאל ההתקדמות
        // -------------------------------------------------------------
        var copyBtn = Page.Locator("#btn-start-copy");
        await copyBtn.ClickAsync();

        var destDefaultBtn = Page.Locator("#btn-dest-default");
        await Assertions.Expect(destDefaultBtn).ToBeVisibleAsync();
        await destDefaultBtn.ClickAsync();

        await Assertions.Expect(modal).ToHaveClassAsync(new Regex("active"));

        // -------------------------------------------------------------
        // שלב 2 [מקורי: A6_02]: אירוע התקדמות copyProgress מעדכן אחוזים ומד גרפי
        // -------------------------------------------------------------
        var progressPayload1 = new
        {
            percentOverall = 45.5,
            currentFileName = "שיעור 01.mp3",
            currentFileIndex = 1,
            totalFiles = 2,
            bytesPerSecond = 10485760L
        };
        await EmitBridgeEventAsync("copyProgress", progressPayload1);

        var pctEl = Page.Locator("#prog-pct");
        await Assertions.Expect(pctEl).ToHaveTextAsync("45.5%");

        var fillEl = Page.Locator("#prog-fill");
        var widthStyle = await fillEl.GetAttributeAsync("style");
        Assert.Contains("45.5%", widthStyle);

        // -------------------------------------------------------------
        // שלב 3 [מקורי: A6_03]: אירוע התקדמות נוסף מעדכן שם קובץ ומהירות ב-MB/s
        // -------------------------------------------------------------
        var progressPayload2 = new
        {
            percentOverall = 70.0,
            currentFileName = "שיעור 02 - שור שנגח.mp3",
            currentFileIndex = 2,
            totalFiles = 2,
            bytesPerSecond = 20971520L
        };
        await EmitBridgeEventAsync("copyProgress", progressPayload2);

        var nameEl = Page.Locator("#prog-file-name");
        await Assertions.Expect(nameEl).ToHaveTextAsync("שיעור 02 - שור שנגח.mp3");

        var speedEl = Page.Locator("#prog-speed");
        await Assertions.Expect(speedEl).ToHaveTextAsync("20.0 MB/s");

        // -------------------------------------------------------------
        // שלב 4 [מקורי: A6_05]: אירוע סיום העתקה copyJobCompleted סוגר את המודאל ומאפס בחירה
        // -------------------------------------------------------------
        var completedPayload = new
        {
            status = "Completed",
            filesCompleted = 1,
            filesFailed = 0,
            totalFiles = 1
        };
        await EmitBridgeEventAsync("copyJobCompleted", completedPayload);

        await Assertions.Expect(modal).Not.ToHaveClassAsync(new Regex("active"), new LocatorAssertionsToHaveClassOptions { Timeout = 3000 });

        var countLabel = Page.Locator("#sel-files-count");
        await Assertions.Expect(countLabel).ToHaveTextAsync("0 קבצים נבחרו");

        // אימות שהמשתמש נשאר בחלון בחירת הקבצים ולא הועבר למסך הראשי
        var copyView = Page.Locator("#view-copy");
        await Assertions.Expect(copyView).ToHaveClassAsync(new Regex("active"));
        var mainView = Page.Locator("#view-main");
        await Assertions.Expect(mainView).Not.ToHaveClassAsync(new Regex("active"));
    }

    [Fact]
    public async Task A6_CopyCancellationFlow()
    {
        await SelectFirstFileAsync();

        // -------------------------------------------------------------
        // שלב 1 [מקורי: A6_04]: לחיצה על ביטול העתקה שולחת ביטול וסוגרת את המודאל
        // -------------------------------------------------------------
        await Page.Locator("#btn-start-copy").ClickAsync();

        var destDefaultBtn = Page.Locator("#btn-dest-default");
        await Assertions.Expect(destDefaultBtn).ToBeVisibleAsync();
        await destDefaultBtn.ClickAsync();

        var modal = Page.Locator("#modal-copy-progress");
        await Assertions.Expect(modal).ToHaveClassAsync(new Regex("active"));

        var cancelBtn = Page.Locator("#btn-cancel-copy");
        await cancelBtn.ClickAsync();

        await Assertions.Expect(modal).Not.ToHaveClassAsync(new Regex("active"));
    }

    [Fact]
    public async Task A6_CopyDestinationChoiceModal_OpensAndCanCancel()
    {
        await SelectFirstFileAsync();

        var copyBtn = Page.Locator("#btn-start-copy");
        await copyBtn.ClickAsync();

        var choiceModal = Page.Locator("#modal-copy-dest-choice");
        await Assertions.Expect(choiceModal).ToHaveClassAsync(new Regex("active"));

        var btnDefault = Page.Locator("#btn-dest-default");
        var btnCustom = Page.Locator("#btn-dest-custom");
        var btnCancel = Page.Locator("#btn-dest-cancel");

        await Assertions.Expect(btnDefault).ToBeVisibleAsync();
        await Assertions.Expect(btnCustom).ToBeVisibleAsync();
        await Assertions.Expect(btnCancel).ToBeVisibleAsync();

        // Click cancel
        await btnCancel.ClickAsync();

        await Assertions.Expect(choiceModal).Not.ToHaveClassAsync(new Regex("active"));

        // Progress modal should not be active
        var progressModal = Page.Locator("#modal-copy-progress");
        await Assertions.Expect(progressModal).Not.ToHaveClassAsync(new Regex("active"));
    }
}
