using System.Text.RegularExpressions;
using System.Threading.Tasks;
using LessonKiosk.Tests.Ui.Infrastructure;
using Microsoft.Playwright;
using Xunit;

namespace LessonKiosk.Tests.Ui.Kiosk;

[Trait("Category", "UI")]
public class A1_BootstrapAndInitialStateTests : UiTestBase
{
    public A1_BootstrapAndInitialStateTests(PlaywrightFixture fixture) : base(fixture)
    {
    }

    [Fact]
    public async Task A1_DefaultBootstrapAndInitialStateFlow()
    {
        await SetupAndNavigateKioskAsync(defaultDrivesJson: "[]");

        var idleView = Page.Locator("#view-idle");
        var mainView = Page.Locator("#view-main");

        // -------------------------------------------------------------
        // שלב 1 [מקורי: A1_01]: מסך ההמתנה (idle) פעיל כברירת מחדל ללא כוננים
        // -------------------------------------------------------------
        await Assertions.Expect(idleView).ToHaveClassAsync(new Regex("active"));
        await Assertions.Expect(mainView).Not.ToHaveClassAsync(new Regex("active"));

        // -------------------------------------------------------------
        // שלב 2 [מקורי: A1_02]: טקסט ההנחיה להכנסת USB גלוי
        // -------------------------------------------------------------
        var promptDisplay = Page.Locator("#idle-prompt-display");
        await Assertions.Expect(promptDisplay).ToBeVisibleAsync();
        var text = await promptDisplay.TextContentAsync();
        Assert.False(string.IsNullOrWhiteSpace(text));

        // -------------------------------------------------------------
        // שלב 3 [מקורי: A1_03]: שעון סרגל הסטטוס מוצג בפורמט תקין
        // -------------------------------------------------------------
        var clock = Page.Locator("#stat-live-clock");
        await Assertions.Expect(clock).ToBeVisibleAsync();
        var clockText = await clock.TextContentAsync();
        Assert.NotNull(clockText);
        Assert.Matches(@"\d{2}:\d{2}", clockText);

        // -------------------------------------------------------------
        // שלב 4 [מקורי: A1_07]: תמונת הלוגו קיימת ובעלת נתיב תקין
        // -------------------------------------------------------------
        var crestImg = Page.Locator(".crest-large-img").First;
        await Assertions.Expect(crestImg).ToBeAttachedAsync();
        var src = await crestImg.GetAttributeAsync("src");
        Assert.False(string.IsNullOrWhiteSpace(src));

        // -------------------------------------------------------------
        // שלב 5 [מקורי: A1_08]: טריגר מנהל נסתר קיים ודיסקרטי (קטן מ-80 פיקסלים)
        // -------------------------------------------------------------
        var secretTrigger = Page.Locator("#admin-secret-trigger");
        await Assertions.Expect(secretTrigger).ToBeAttachedAsync();
        var box = await secretTrigger.BoundingBoxAsync();
        Assert.NotNull(box);
        Assert.True(box.Width <= 80, $"Admin trigger should be discrete; actual width: {box.Width}");
        Assert.True(box.Height <= 80, $"Admin trigger should be discrete; actual height: {box.Height}");
    }

    [Fact]
    public async Task A1_CustomBrandingAndThemeApplicationFlow()
    {
        var customConfig = @"{
            ""studioName"": ""ישיבת בית שמעון"",
            ""idlePromptText"": ""חבר את הכונן האישי שלך"",
            ""primaryColor"": ""#ff0000""
        }";

        await SetupAndNavigateKioskAsync(defaultDrivesJson: "[]", configJson: customConfig);

        // -------------------------------------------------------------
        // שלב 1 [מקורי: A1_04]: שם הסטודיו/ישיבה מוחל על כותרת הדף
        // -------------------------------------------------------------
        var title = await Page.TitleAsync();
        Assert.Equal("ישיבת בית שמעון", title);

        // -------------------------------------------------------------
        // שלב 2 [מקורי: A1_05]: טקסט ההנחיה המותאם אישית מוצג
        // -------------------------------------------------------------
        var promptDisplay = Page.Locator("#idle-prompt-display");
        await Assertions.Expect(promptDisplay).ToHaveTextAsync("חבר את הכונן האישי שלך");

        // -------------------------------------------------------------
        // שלב 3 [מקורי: A1_06]: צבע המיתוג הראשי מוחל על משתנה ה-CSS
        // -------------------------------------------------------------
        var primaryColor = await Page.EvaluateAsync<string>(
            "() => getComputedStyle(document.documentElement).getPropertyValue('--gold-primary').trim()"
        );
        Assert.Equal("#ff0000", primaryColor.ToLowerInvariant());
    }

    [Fact]
    public async Task A1_IdleAnnouncementResponsiveHeightInPortraitModeFlow()
    {
        var announcementConfig = @"{
            ""idleAnnouncementEnabled"": true,
            ""idleAnnouncementTitle"": ""הודעת מערכת"",
            ""idleAnnouncementType"": ""text"",
            ""idleAnnouncementContent"": ""<p>הודעה חשובה לציבור הלומדים</p>""
        }";

        // 1. מצב לרוחב (Landscape: 1280x720) - מסך רחב מאשר ארוך
        await SetupAndNavigateKioskAsync(defaultDrivesJson: "[]", configJson: announcementConfig);
        await Page.SetViewportSizeAsync(1280, 720);

        var announcementCard = Page.Locator("#idle-announcement-card");
        var viewportEl = Page.Locator("#idle-announcement-viewport");

        await Assertions.Expect(announcementCard).ToBeVisibleAsync();

        var landscapeHeight = await Page.EvaluateAsync<double>(
            "() => parseFloat(getComputedStyle(document.getElementById('idle-announcement-viewport')).maxHeight)"
        );
        Assert.True(landscapeHeight <= 160, $"Expected landscape maxHeight <= 160, actual: {landscapeHeight}");

        // 2. מסך שארוך יותר מאשר רחב (Portrait: 720x1280)
        await Page.SetViewportSizeAsync(720, 1280);

        var portraitHeight = await Page.EvaluateAsync<double>(
            "() => parseFloat(getComputedStyle(document.getElementById('idle-announcement-viewport')).maxHeight)"
        );

        // במסך ארוך מאשר רחב התיבה ארוכה יותר באופן מובהק
        Assert.True(portraitHeight > landscapeHeight, $"Expected portrait height ({portraitHeight}) to be greater than landscape ({landscapeHeight})");
        Assert.True(portraitHeight >= 220, $"Expected portrait height >= 220, actual: {portraitHeight}");
    }
}

