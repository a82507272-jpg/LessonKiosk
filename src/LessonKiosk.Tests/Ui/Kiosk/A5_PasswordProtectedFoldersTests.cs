using System.Text.RegularExpressions;
using System.Threading.Tasks;
using LessonKiosk.Tests.Ui.Infrastructure;
using Microsoft.Playwright;
using Xunit;

namespace LessonKiosk.Tests.Ui.Kiosk;

[Trait("Category", "UI")]
public class A5_PasswordProtectedFoldersTests : UiTestBase
{
    private const string ConnectedDriveJson = @"[{
        ""driveLetter"": ""E:\\"",
        ""displayName"": ""USB (E:)"",
        ""availableFreeSpaceBytes"": 15000000000,
        ""totalFreeSpaceBytes"": 15000000000,
        ""volumeLabel"": ""USB""
    }]";

    public A5_PasswordProtectedFoldersTests(PlaywrightFixture fixture) : base(fixture)
    {
    }

    [Fact]
    public async Task A5_PasswordProtectedFolder_CompletePinPadAndUnlockFlow()
    {
        await SetupAndNavigateKioskAsync(defaultDrivesJson: ConnectedDriveJson);
        await Page.Locator("#card-action-copy").ClickAsync();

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

        var protectedNode = Page.Locator("#files-table-body tr.folder-row", new PageLocatorOptions { HasTextString = "סודי" });
        var pinOverlay = Page.Locator(".pin-modal-overlay");
        var pinInput = Page.Locator(".pin-display-input");
        var filesTable = Page.Locator("#files-table-body");

        // -------------------------------------------------------------
        // שלב 1 [מקורי: A5_01]: לחיצה על תיקייה מוגנת פותחת את מודאל ה-PIN
        // -------------------------------------------------------------
        await protectedNode.ClickAsync();
        await Assertions.Expect(pinOverlay).ToBeVisibleAsync();

        // -------------------------------------------------------------
        // שלב 2 [מקורי: A5_04]: כפתור ניקוי (Clear) מאפס את הספרות שהוזנו
        // -------------------------------------------------------------
        await Page.Locator(".pin-btn[data-val='5']").ClickAsync();
        await Page.Locator(".pin-btn[data-val='6']").ClickAsync();
        Assert.Equal("56", await pinInput.InputValueAsync());

        await Page.Locator("#pin-modal-btn-clear").ClickAsync();
        Assert.Equal("", await pinInput.InputValueAsync());

        // -------------------------------------------------------------
        // שלב 3 [מקורי: A5_05]: כפתור Backspace מוחק את הספרה האחרונה
        // -------------------------------------------------------------
        await Page.Locator(".pin-btn[data-val='7']").ClickAsync();
        await Page.Locator(".pin-btn[data-val='8']").ClickAsync();
        await Page.Locator(".pin-btn[data-val='9']").ClickAsync();
        Assert.Equal("789", await pinInput.InputValueAsync());

        await Page.Locator("#pin-modal-btn-backspace").ClickAsync();
        Assert.Equal("78", await pinInput.InputValueAsync());

        // -------------------------------------------------------------
        // שלב 4 [מקורי: A5_03]: ביטול הדיאלוג סוגר את המודאל ומשאיר את התיקייה נעולה
        // -------------------------------------------------------------
        await Page.Locator("#pin-modal-btn-cancel").ClickAsync();
        await Assertions.Expect(pinOverlay).Not.ToBeVisibleAsync();

        var secretFileRow = filesTable.Locator("tr", new LocatorLocatorOptions { HasTextString = "שיעור סודי" });
        await Assertions.Expect(secretFileRow).Not.ToBeVisibleAsync();

        // -------------------------------------------------------------
        // שלב 5 [מקורי: A5_06]: הזנת PIN שגוי מציגה הודעה ואינה פותחת את התיקייה
        // -------------------------------------------------------------
        await Page.EvaluateAsync(@"() => {
            window.__mockBridge.setActionResponse('verifyFolderPassword', { success: true, isValid: false });
        }");

        await protectedNode.ClickAsync();
        await Assertions.Expect(pinOverlay).ToBeVisibleAsync();

        await Page.Locator(".pin-btn[data-val='9']").ClickAsync();
        await Page.Locator("#pin-modal-btn-submit").ClickAsync();

        await Assertions.Expect(pinOverlay).Not.ToBeVisibleAsync();
        await Assertions.Expect(secretFileRow).Not.ToBeVisibleAsync();

        // -------------------------------------------------------------
        // שלב 6 [מקורי: A5_02]: הזנת PIN תקין פותחת את התיקייה ומציגה את הקבצים
        // -------------------------------------------------------------
        await Page.EvaluateAsync(@"() => {
            window.__mockBridge.setActionResponse('verifyFolderPassword', { success: true, isValid: true });
            window.__mockBridge.setActionResponse('getFolderFiles', [
                { fileName: 'שיעור סודי 1.mp3', fullPath: 'C:\\Lessons\\סודי\\שיעור סודי 1.mp3', relativePath: 'סודי\\שיעור סודי 1.mp3', sizeBytes: 10000000, formattedSize: '9.5 MB', fileExtension: '.mp3', lastModified: '2026-09-01T10:00:00' }
            ]);
        }");

        await protectedNode.ClickAsync();
        await Assertions.Expect(pinOverlay).ToBeVisibleAsync();

        await Page.Locator(".pin-btn[data-val='1']").ClickAsync();
        await Page.Locator(".pin-btn[data-val='2']").ClickAsync();
        await Page.Locator(".pin-btn[data-val='3']").ClickAsync();
        await Page.Locator(".pin-btn[data-val='4']").ClickAsync();

        await Page.Locator("#pin-modal-btn-submit").ClickAsync();
        await Assertions.Expect(pinOverlay).Not.ToBeVisibleAsync();

        var unlockedFileRow = filesTable.Locator("tr", new LocatorLocatorOptions { HasTextString = "שיעור סודי 1" });
        await Assertions.Expect(unlockedFileRow).ToBeVisibleAsync();
    }

    [Fact]
    public async Task A5_PasswordProtectedFolder_WhenBlockProtectedFoldersAccess_ShowsAdminReferralModal_AndDoesNotOpenPinPad()
    {
        await SetupAndNavigateKioskAsync(defaultDrivesJson: ConnectedDriveJson);

        // הגדרת תצורה עם חסימה מוחלטת של תיקיות מוגנות
        await Page.EvaluateAsync(@"() => {
            window.__mockBridge.setActionResponse('getConfig', {
                studioName: 'שמעתא - עמדת שיעורים',
                blockProtectedFoldersAccess: true,
                protectedFoldersBlockedMessage: 'תיקייה זו מוגנת. לקבלת גישה יש לפנות למנהל המערכת.'
            });
        }");

        await Page.Locator("#card-action-copy").ClickAsync();

        var protectedNode = Page.Locator("#files-table-body tr.folder-row", new PageLocatorOptions { HasTextString = "סודי" });
        var pinOverlay = Page.Locator(".pin-modal-overlay");
        var blockedModal = Page.Locator("#modal-protected-blocked-notice");
        var closeBlockedBtn = Page.Locator("#btn-close-blocked-notice");

        // 1. לחיצה על תיקייה מוגנת בעץ אינה פותחת PIN Pad אלא את מודאל ההפניה למנהל
        await protectedNode.ClickAsync();

        await Assertions.Expect(pinOverlay).Not.ToBeVisibleAsync();
        await Assertions.Expect(blockedModal).ToBeVisibleAsync();
        await Assertions.Expect(Page.Locator("#blocked-notice-message")).ToContainTextAsync("לקבלת גישה יש לפנות למנהל המערכת");

        // 2. סגירת החלון
        await closeBlockedBtn.ClickAsync();
        await Assertions.Expect(blockedModal).Not.ToBeVisibleAsync();

        // 3. לחיצה על שורת התיקייה המוגנת בטבלה מציגה שוב את חלון ההודעה
        var folderRowInTable = Page.Locator("#files-table-body tr", new PageLocatorOptions { HasTextString = "סודי" });
        if (await folderRowInTable.CountAsync() > 0)
        {
            var chk = folderRowInTable.Locator(".folder-chk");
            await Assertions.Expect(chk).ToBeDisabledAsync();

            await folderRowInTable.ClickAsync();
            await Assertions.Expect(blockedModal).ToBeVisibleAsync();
            await closeBlockedBtn.ClickAsync();
        }
    }
}
