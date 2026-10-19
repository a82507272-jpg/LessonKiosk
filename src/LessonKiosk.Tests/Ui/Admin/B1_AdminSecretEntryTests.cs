using System.Text.RegularExpressions;
using System.Threading.Tasks;
using LessonKiosk.Tests.Ui.Infrastructure;
using Microsoft.Playwright;
using Xunit;

namespace LessonKiosk.Tests.Ui.Admin;

[Trait("Category", "UI")]
public class B1_AdminSecretEntryTests : UiTestBase
{
    public B1_AdminSecretEntryTests(PlaywrightFixture fixture) : base(fixture)
    {
    }

    [Fact]
    public async Task B1_AdminSecretEntryAndLoginFlow()
    {
        await SetupAndNavigateKioskAsync();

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

        var trigger = Page.Locator("#admin-secret-trigger");
        var pinOverlay = Page.Locator(".pin-modal-overlay");
        var pinTitle = Page.Locator(".pin-modal-title");

        // -------------------------------------------------------------
        // שלב 1 [מקורי: B1_01]: לחיצה כפולה על הטריגר הסודי פותחת את מודאל ה-PIN
        // -------------------------------------------------------------
        await trigger.DblClickAsync();
        await Assertions.Expect(pinOverlay).ToBeVisibleAsync();
        await Assertions.Expect(pinTitle).ToContainTextAsync("כניסת מנהל");

        // סגירה בביטול
        await Page.Locator("#pin-modal-btn-cancel").ClickAsync();
        await Assertions.Expect(pinOverlay).Not.ToBeVisibleAsync();

        // -------------------------------------------------------------
        // שלב 2 [מקורי: B1_02]: קיצור מקשים Ctrl+Shift+A פותח את מודאל ה-PIN
        // -------------------------------------------------------------
        await Page.Keyboard.DownAsync("Control");
        await Page.Keyboard.DownAsync("Shift");
        await Page.Keyboard.PressAsync("KeyA");
        await Page.Keyboard.UpAsync("Shift");
        await Page.Keyboard.UpAsync("Control");

        await Assertions.Expect(pinOverlay).ToBeVisibleAsync();

        // -------------------------------------------------------------
        // שלב 3 [מקורי: B1_04]: PIN שגוי מציג הודעת שגיאה ואינו מעביר למסך מנהל
        // -------------------------------------------------------------
        await Page.EvaluateAsync(@"() => {
            window.__mockBridge.setActionResponse('loginAdmin', { success: false, error: 'סיסמה שגויה' });
        }");

        await Page.Locator(".pin-btn[data-val='9']").ClickAsync();
        await Page.Locator("#pin-modal-btn-submit").ClickAsync();

        await Assertions.Expect(pinOverlay).Not.ToBeVisibleAsync();
        Assert.Contains("kiosk/index.html", Page.Url);

        // -------------------------------------------------------------
        // שלב 4 [מקורי: B1_03]: PIN נכון מעביר בהצלחה למסך הניהול (admin/index.html)
        // -------------------------------------------------------------
        await Page.EvaluateAsync(@"() => {
            window.__mockBridge.setActionResponse('loginAdmin', { success: true });
        }");

        await trigger.DblClickAsync();
        await Assertions.Expect(pinOverlay).ToBeVisibleAsync();

        await Page.Locator(".pin-btn[data-val='1']").ClickAsync();
        await Page.Locator(".pin-btn[data-val='2']").ClickAsync();
        await Page.Locator(".pin-btn[data-val='3']").ClickAsync();
        await Page.Locator(".pin-btn[data-val='4']").ClickAsync();

        await Page.Locator("#pin-modal-btn-submit").ClickAsync();

        await Page.WaitForURLAsync(new Regex("admin/index.html"), new PageWaitForURLOptions { Timeout = 3000 });
        Assert.Contains("admin/index.html", Page.Url);
    }
}
