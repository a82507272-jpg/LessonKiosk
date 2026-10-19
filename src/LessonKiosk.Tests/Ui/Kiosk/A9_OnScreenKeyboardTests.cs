using System.Text.RegularExpressions;
using System.Threading.Tasks;
using LessonKiosk.Tests.Ui.Infrastructure;
using Microsoft.Playwright;
using Xunit;

namespace LessonKiosk.Tests.Ui.Kiosk;

[Trait("Category", "UI")]
public class A9_OnScreenKeyboardTests : UiTestBase
{
    private const string ConnectedDriveJson = @"[{
        ""driveLetter"": ""E:\\"",
        ""displayName"": ""USB (E:)"",
        ""availableFreeSpaceBytes"": 15000000000,
        ""totalFreeSpaceBytes"": 15000000000,
        ""volumeLabel"": ""USB""
    }]";

    public A9_OnScreenKeyboardTests(PlaywrightFixture fixture) : base(fixture)
    {
    }

    private async Task OpenRequestViewAsync()
    {
        await SetupAndNavigateKioskAsync(defaultDrivesJson: ConnectedDriveJson);
        await Page.Locator("#card-action-request").ClickAsync();
        foreach (char c in "1234")
        {
            await Page.Locator($".pin-btn[data-val='{c}']").ClickAsync();
        }
        await Page.Locator("#pin-modal-btn-submit").ClickAsync();
        await Assertions.Expect(Page.Locator(".pin-modal-overlay")).Not.ToBeVisibleAsync();
        await Assertions.Expect(Page.Locator("#view-request")).ToHaveClassAsync(new Regex("active"));
    }

    [Fact]
    public async Task A9_OnScreenKeyboard_CompleteInteractionFlow()
    {
        await OpenRequestViewAsync();

        var input = Page.Locator("#req-student-name");
        var osk = Page.Locator("#osk-dock-container");

        // -------------------------------------------------------------
        // שלב 1 [מקורי: A9_01]: פוקוס על שדה קלט פותח את המקלדת הוירטואלית
        // -------------------------------------------------------------
        await input.FocusAsync();
        await Assertions.Expect(osk).ToHaveClassAsync(new Regex("active"));

        // -------------------------------------------------------------
        // שלב 2 [מקורי: A9_02]: לחיצה על מקשי אותיות מקלידה תווים בעברית לקלט
        // -------------------------------------------------------------
        var keyShin = Page.Locator(".osk-key", new PageLocatorOptions { HasTextRegex = new Regex("^ש$") });
        await keyShin.ClickAsync();

        var keyDalet = Page.Locator(".osk-key", new PageLocatorOptions { HasTextRegex = new Regex("^ד$") });
        await keyDalet.ClickAsync();

        var val = await input.InputValueAsync();
        Assert.Equal("שד", val);

        // -------------------------------------------------------------
        // שלב 3 [מקורי: A9_04]: מקש Backspace מוחק את התו האחרון
        // -------------------------------------------------------------
        var backspaceKey = Page.Locator(".osk-key-backspace");
        await backspaceKey.ClickAsync();

        val = await input.InputValueAsync();
        Assert.Equal("ש", val);

        // -------------------------------------------------------------
        // שלב 4 [מקורי: A9_03]: החלפת לשוניות שפה מעדכנת את פריסת המקלדת
        // -------------------------------------------------------------
        // מעבר לאנגלית
        var tabEn = Page.Locator(".osk-tab-btn", new PageLocatorOptions { HasTextString = "English" });
        await tabEn.ClickAsync();

        var keyQ = Page.Locator(".osk-key", new PageLocatorOptions { HasTextRegex = new Regex("^q$") });
        await Assertions.Expect(keyQ).ToBeVisibleAsync();

        // מעבר למספרים
        var tabNum = Page.Locator(".osk-tab-btn", new PageLocatorOptions { HasTextString = "123" });
        await tabNum.ClickAsync();

        var key1 = Page.Locator(".osk-key", new PageLocatorOptions { HasTextRegex = new Regex("^1$") });
        await Assertions.Expect(key1).ToBeVisibleAsync();

        // -------------------------------------------------------------
        // שלב 5 [מקורי: A9_05]: כפתור סגירה סוגר ומסתיר את המקלדת
        // -------------------------------------------------------------
        var closeBtn = Page.Locator(".osk-close-btn");
        await closeBtn.ClickAsync();

        await Assertions.Expect(osk).Not.ToHaveClassAsync(new Regex("active"));
    }
}
