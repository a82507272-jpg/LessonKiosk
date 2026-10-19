using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using LessonKiosk.Tests.Ui.Infrastructure;
using Microsoft.Playwright;
using Xunit;

namespace LessonKiosk.Tests.Ui.Kiosk;

[Trait("Category", "UI")]
public class A7_RequestLessonsFlowTests : UiTestBase
{
    private const string ConnectedDriveJson = @"[{
        ""driveLetter"": ""E:\\"",
        ""displayName"": ""USB (E:)"",
        ""availableFreeSpaceBytes"": 15000000000,
        ""totalFreeSpaceBytes"": 15000000000,
        ""volumeLabel"": ""USB""
    }]";

    public A7_RequestLessonsFlowTests(PlaywrightFixture fixture) : base(fixture)
    {
    }

    private async Task EnterPinAsync(string pin = "1234")
    {
        foreach (char c in pin)
        {
            await Page.Locator($".pin-btn[data-val='{c}']").ClickAsync();
        }
        await Page.Locator("#pin-modal-btn-submit").ClickAsync();
    }

    [Fact]
    public async Task A7_RequestLessons_CompleteEndToEndFlow()
    {
        await SetupAndNavigateKioskAsync(defaultDrivesJson: ConnectedDriveJson);

        // אוטומציה של אישור דיאלוגים (Alerts) בדפדפן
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

        var requestView = Page.Locator("#view-request");
        var mainView = Page.Locator("#view-main");
        var pinOverlay = Page.Locator(".pin-modal-overlay");

        // -------------------------------------------------------------
        // שלב 1 [מקורי: A7_01]: ניסיון כניסה עם PIN שגוי נחסם
        // -------------------------------------------------------------
        await Page.EvaluateAsync(@"() => {
            window.__mockBridge.setActionResponse('verifyContentPassword', { isValid: false });
        }");

        await Page.Locator("#card-action-request").ClickAsync();
        await Assertions.Expect(pinOverlay).ToBeVisibleAsync();

        await EnterPinAsync("9999");

        // המתנה לסגירת חלונית ה-PIN לאחר הודעת השגיאה
        await Assertions.Expect(pinOverlay).Not.ToBeVisibleAsync();

        // וידוא שלא עבר למסך בקשות ונשאר במסך הראשי
        await Assertions.Expect(requestView).Not.ToHaveClassAsync(new Regex("active"));
        await Assertions.Expect(mainView).ToHaveClassAsync(new Regex("active"));

        // -------------------------------------------------------------
        // שלב 2 [מקורי: A7_02]: הזנת PIN נכון פותחת את מסך הבקשה
        // -------------------------------------------------------------
        await Page.EvaluateAsync(@"() => {
            window.__mockBridge.setActionResponse('verifyContentPassword', { isValid: true });
            window.__mockBridge.setActionResponse('browseFolder', {
                currentPath: 'E:\\',
                isProtected: false,
                folders: [{ name: 'תיקייה1', path: 'E:\\תיקייה1', isProtected: false, subFolderCount: 0 }],
                files: [{ fileName: 'שיעור.mp3', relativePath: 'E:\\שיעור.mp3', fullPath: 'E:\\שיעור.mp3', sizeBytes: 1000, fileExtension: '.mp3', lastModified: '2026-09-01T10:00:00' }]
            });
        }");

        await Page.Locator("#card-action-request").ClickAsync();
        await Assertions.Expect(pinOverlay).ToBeVisibleAsync();
        await EnterPinAsync("1234");
        await Assertions.Expect(pinOverlay).Not.ToBeVisibleAsync();

        await Assertions.Expect(requestView).ToHaveClassAsync(new Regex("active"));

        // -------------------------------------------------------------
        // שלב 3 [מקורי: A7_05]: פתיחת סייר ה-USB לבחירת קובץ וסגירתו
        // -------------------------------------------------------------
        var browseBtn = Page.Locator("#btn-browse-req-file");
        await browseBtn.ClickAsync();

        var feModal = Page.Locator(".fe-modal-overlay");
        await Assertions.Expect(feModal).ToBeVisibleAsync();

        await Page.Locator("#fe-modal-close-btn").ClickAsync();
        await Assertions.Expect(feModal).Not.ToBeVisibleAsync();

        // -------------------------------------------------------------
        // שלב 4 [מקורי: A7_03]: כפתור חזרה מחזיר בהצלחה למסך הראשי
        // -------------------------------------------------------------
        await Page.Locator("#btn-request-back").ClickAsync();

        await Assertions.Expect(mainView).ToHaveClassAsync(new Regex("active"));
        await Assertions.Expect(requestView).Not.ToHaveClassAsync(new Regex("active"));

        // -------------------------------------------------------------
        // שלב 5 [מקורי: A7_04]: מילוי טופס בקשה מלא, שליחה וחזרה לראשי
        // -------------------------------------------------------------
        // כניסה חוזרת למסך הבקשות
        await Page.Locator("#card-action-request").ClickAsync();
        await Assertions.Expect(pinOverlay).ToBeVisibleAsync();
        await EnterPinAsync("1234");
        await Assertions.Expect(pinOverlay).Not.ToBeVisibleAsync();
        await Assertions.Expect(requestView).ToHaveClassAsync(new Regex("active"));

        await Page.Locator("#req-student-name").FillAsync("ישראל כהן");
        await Page.Locator("#req-lesson-name").FillAsync("קידושין דף ב");
        await Page.Locator("#req-file-path").FillAsync("C:\\USB\\שיעור חדש.mp3");
        await Page.Locator("#req-target-folder").FillAsync("עיון");
        await Page.Locator("#req-note").FillAsync("שיעור בנושא קידושין");

        // סגירת מקלדת וירטואלית במידה ונפתחה מעל כפתור השליחה
        var osk = Page.Locator("#osk-dock-container.active");
        if (await osk.IsVisibleAsync())
        {
            await Page.Locator(".osk-close-btn").ClickAsync();
        }

        var submitBtn = Page.Locator("#kiosk-request-form button[type='submit']");
        await submitBtn.ClickAsync();

        await Page.WaitForTimeoutAsync(500);

        // וידוא חזרה למסך הראשי
        await Assertions.Expect(mainView).ToHaveClassAsync(new Regex("active"), new LocatorAssertionsToHaveClassOptions { Timeout = 5000 });

        // וידוא שהבקשה נשלחה ל-Bridge עם כל הנתונים המדויקים
        var history = await GetBridgeHistoryAsync("submitRequest");
        Assert.True(history.GetArrayLength() > 0);
        var payload = history[0].GetProperty("payload");
        Assert.Equal("ישראל כהן", payload.GetProperty("studentName").GetString());
        Assert.Equal("קידושין דף ב", payload.GetProperty("lessonName").GetString());
        Assert.Equal("C:\\USB\\שיעור חדש.mp3", payload.GetProperty("sourceFilePath").GetString());
        Assert.Equal("עיון", payload.GetProperty("requestedTargetFolderPath").GetString());
        Assert.Equal("שיעור בנושא קידושין", payload.GetProperty("note").GetString());
    }
}
