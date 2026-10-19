using System;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Playwright;
using Xunit;

namespace LessonKiosk.Tests.Ui.Infrastructure;

[Collection("UI")]
public abstract class UiTestBase : IAsyncLifetime
{
    protected PlaywrightFixture Fixture { get; }
    protected IBrowserContext Context { get; private set; } = null!;
    protected IPage Page { get; private set; } = null!;

    protected UiTestBase(PlaywrightFixture fixture)
    {
        Fixture = fixture;
    }

    public virtual async Task InitializeAsync()
    {
        Context = await Fixture.Browser.NewContextAsync(new BrowserNewContextOptions
        {
            ViewportSize = new ViewportSize { Width = 1920, Height = 1080 },
            Locale = "he-IL"
        });

        Page = await Context.NewPageAsync();
    }

    public virtual async Task DisposeAsync()
    {
        if (Page != null)
        {
            await Page.CloseAsync();
        }
        if (Context != null)
        {
            await Context.CloseAsync();
            await Context.DisposeAsync();
        }
    }

    protected async Task SetupAndNavigateKioskAsync(string? defaultDrivesJson = null, string? foldersJson = null, string? configJson = null)
    {
        var initScript = MockBridgeScript.GetInitScript(defaultDrivesJson, foldersJson, configJson);
        await Page.AddInitScriptAsync(initScript);

        var fileUri = new Uri(Fixture.KioskHtmlPath).AbsoluteUri;
        await Page.GotoAsync(fileUri, new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded });
        // Small delay for DOM and bridge to initialize
        await Page.WaitForTimeoutAsync(100);
    }

    protected async Task SetupAndNavigateAdminAsync(string? foldersJson = null, string? configJson = null)
    {
        var initScript = MockBridgeScript.GetInitScript(defaultDrivesJson: "[]", foldersJson: foldersJson, configJson: configJson);
        await Page.AddInitScriptAsync(initScript);

        var fileUri = new Uri(Fixture.AdminHtmlPath).AbsoluteUri;
        await Page.GotoAsync(fileUri, new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded });
        await Page.WaitForTimeoutAsync(100);
    }

    protected async Task EmitBridgeEventAsync(string eventName, object? payload = null)
    {
        var json = payload != null ? JsonSerializer.Serialize(payload) : "null";
        await Page.EvaluateAsync($"window.__mockBridge.emitEvent('{eventName}', {json});");
    }

    protected async Task SetBridgeResponseAsync(string action, object? responseData)
    {
        var json = responseData != null ? JsonSerializer.Serialize(responseData) : "null";
        await Page.EvaluateAsync($"window.__mockBridge.setActionResponse('{action}', {json});");
    }

    protected async Task<JsonElement> GetBridgeHistoryAsync(string? action = null)
    {
        var filter = action != null ? $"'{action}'" : "null";
        var json = await Page.EvaluateAsync<string>($"JSON.stringify(window.__mockBridge.getHistory({filter}));");
        return JsonSerializer.Deserialize<JsonElement>(json);
    }
}
