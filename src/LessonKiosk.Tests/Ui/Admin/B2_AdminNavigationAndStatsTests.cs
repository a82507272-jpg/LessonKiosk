using System.Text.RegularExpressions;
using System.Threading.Tasks;
using LessonKiosk.Tests.Ui.Infrastructure;
using Microsoft.Playwright;
using Xunit;

namespace LessonKiosk.Tests.Ui.Admin;

[Trait("Category", "UI")]
public class B2_AdminNavigationAndStatsTests : UiTestBase
{
    public B2_AdminNavigationAndStatsTests(PlaywrightFixture fixture) : base(fixture)
    {
    }

    [Fact]
    public async Task B2_AdminDashboardAndNavigationFlow()
    {
        await SetupAndNavigateAdminAsync();

        // -------------------------------------------------------------
        // שלב 1 [מקורי: B2_01]: הדף עולה כאשר לשונית Dashboard פעילה
        // -------------------------------------------------------------
        var dashboardPane = Page.Locator("#pane-dashboard");
        await Assertions.Expect(dashboardPane).ToHaveClassAsync(new Regex("active"));

        var dashboardNav = Page.Locator(".nav-item-lux[data-pane='pane-dashboard']");
        await Assertions.Expect(dashboardNav).ToHaveClassAsync(new Regex("active"));

        // -------------------------------------------------------------
        // שלב 2 [מקורי: B2_03, B2_05]: כרטיסי KPI ושעון סרגל הסטטוס מוצגים
        // -------------------------------------------------------------
        var kpiFiles = Page.Locator("#kpi-total-files");
        await Assertions.Expect(kpiFiles).ToBeVisibleAsync();
        var countText = await kpiFiles.TextContentAsync();
        Assert.NotNull(countText);
        Assert.True(int.TryParse(countText, out var count) && count > 0, $"Expected file count > 0, got '{countText}'");

        var clock = Page.Locator("#admin-stat-clock");
        await Assertions.Expect(clock).ToBeVisibleAsync();
        var clockText = await clock.TextContentAsync();
        Assert.NotNull(clockText);
        Assert.Matches(@"\d{2}:\d{2}", clockText);

        // -------------------------------------------------------------
        // שלב 3 [מקורי: B2_04]: תג מספר בקשות ממתינות מתעדכן
        // -------------------------------------------------------------
        await Page.EvaluateAsync(@"() => {
            window.__mockBridge.setActionResponse('getPendingRequests', [
                { id: '1', studentName: 'משה', originalFileName: 'שיעור.mp3', submittedAt: '2026-09-01T12:00:00' },
                { id: '2', studentName: 'אהרן', originalFileName: 'הלכה.mp3', submittedAt: '2026-09-02T12:00:00' }
            ]);
        }");

        await dashboardNav.ClickAsync();
        var badge = Page.Locator("#nav-badge-requests");
        await Assertions.Expect(badge).ToHaveTextAsync("2");

        // -------------------------------------------------------------
        // שלב 4 [מקורי: B2_02]: מעבר חלק בין כל לשוניות המנהל
        // -------------------------------------------------------------
        // מעבר לתיקיות
        await Page.Locator(".nav-item-lux[data-pane='pane-folders']").ClickAsync();
        await Assertions.Expect(Page.Locator("#pane-folders")).ToHaveClassAsync(new Regex("active"));
        await Assertions.Expect(dashboardPane).Not.ToHaveClassAsync(new Regex("active"));

        // מעבר להגדרות
        await Page.Locator(".nav-item-lux[data-pane='pane-settings']").ClickAsync();
        await Assertions.Expect(Page.Locator("#pane-settings")).ToHaveClassAsync(new Regex("active"));
        await Assertions.Expect(Page.Locator("#pane-folders")).Not.ToHaveClassAsync(new Regex("active"));

        // מעבר ליומן אירועים (לוגים)
        await Page.Locator(".nav-item-lux[data-pane='pane-logs']").ClickAsync();
        await Assertions.Expect(Page.Locator("#pane-logs")).ToHaveClassAsync(new Regex("active"));

        // מעבר לבקשות תלמידים
        await Page.Locator(".nav-item-lux[data-pane='pane-requests']").ClickAsync();
        await Assertions.Expect(Page.Locator("#pane-requests")).ToHaveClassAsync(new Regex("active"));
    }
}
