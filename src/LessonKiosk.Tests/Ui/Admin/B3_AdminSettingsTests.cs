using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using LessonKiosk.Tests.Ui.Infrastructure;
using Microsoft.Playwright;
using Xunit;

namespace LessonKiosk.Tests.Ui.Admin;

[Trait("Category", "UI")]
public class B3_AdminSettingsTests : UiTestBase
{
    public B3_AdminSettingsTests(PlaywrightFixture fixture) : base(fixture)
    {
    }

    [Fact]
    public async Task B3_AdminSettings_LoadAndSaveFlow()
    {
        var config = @"{
            ""studioName"": ""ישיבת קול תורה"",
            ""idlePromptText"": ""הכנס התקן נייד"",
            ""primaryColor"": ""#c89b3c"",
            ""lessonsRootPath"": ""C:\\Lessons""
        }";

        await SetupAndNavigateAdminAsync(configJson: config);

        Page.Dialog += async (_, dialog) =>
        {
            try
            {
                await dialog.AcceptAsync();
            }
            catch (Microsoft.Playwright.PlaywrightException)
            {
                // Ignored during page teardown
            }
        };

        // -------------------------------------------------------------
        // שלב 1 [מקורי: B3_01]: כניסה להגדרות טוענת את הערכים הקיימים בשדות
        // -------------------------------------------------------------
        await Page.Locator(".nav-item-lux[data-pane='pane-settings']").ClickAsync();

        var studioInput = Page.Locator("#cfg-studio-name");
        await Assertions.Expect(studioInput).ToHaveValueAsync("ישיבת קול תורה");

        var promptInput = Page.Locator("#cfg-idle-prompt");
        await Assertions.Expect(promptInput).ToHaveValueAsync("הכנס התקן נייד");

        // -------------------------------------------------------------
        // שלב 2 [מקורי: B3_02]: עריכה ושמירה שולחות פקודת updateConfig ל-Bridge
        // -------------------------------------------------------------
        await studioInput.FillAsync("שם מעודכן לישיבה");

        var btnSave = Page.Locator("#btn-save-branding");
        await btnSave.ClickAsync();

        var history = await GetBridgeHistoryAsync("updateConfig");
        Assert.True(history.GetArrayLength() > 0);
        var payload = history[0].GetProperty("payload");
        Assert.Equal("שם מעודכן לישיבה", payload.GetProperty("studioName").GetString());

        // -------------------------------------------------------------
        // שלב 3: עדכון קוד גישה לשיעורים ובקשות שולח changeContentPassword ל-Bridge
        // -------------------------------------------------------------
        var contentPinInput = Page.Locator("#content-pin-input");
        await contentPinInput.FillAsync("5678");

        var btnSaveContentPin = Page.Locator("#btn-save-content-pin");
        await btnSaveContentPin.ClickAsync();

        var pinHistory = await GetBridgeHistoryAsync("changeContentPassword");
        Assert.True(pinHistory.GetArrayLength() > 0);
        Assert.Equal("5678", pinHistory[0].GetProperty("payload").GetProperty("newPassword").GetString());

        // -------------------------------------------------------------
        // שלב 4: עדכון מדיניות תיקיות מוגנות שולח updateConfig עם blockProtectedFoldersAccess
        // -------------------------------------------------------------
        var radioBlocked = Page.Locator("#mode-protected-blocked");
        await radioBlocked.ClickAsync();

        var msgInput = Page.Locator("#cfg-blocked-message");
        await msgInput.FillAsync("הודעה מותאמת אישית למנהל");

        var btnSavePolicy = Page.Locator("#btn-save-protected-policy");
        await btnSavePolicy.ClickAsync();

        await Page.WaitForFunctionAsync("() => window.__mockBridge.getHistory('updateConfig').length >= 2");
        var policyHistory = await GetBridgeHistoryAsync("updateConfig");
        Assert.True(policyHistory.GetArrayLength() >= 2);
        var lastUpdate = policyHistory[policyHistory.GetArrayLength() - 1].GetProperty("payload");
        Assert.True(lastUpdate.GetProperty("blockProtectedFoldersAccess").GetBoolean());
        Assert.Equal("הודעה מותאמת אישית למנהל", lastUpdate.GetProperty("protectedFoldersBlockedMessage").GetString());
    }
}
