using System.Text.RegularExpressions;
using System.Threading.Tasks;
using LessonKiosk.Tests.Ui.Infrastructure;
using Microsoft.Playwright;
using Xunit;

namespace LessonKiosk.Tests.Ui.Shared;

[Trait("Category", "UI")]
public class C_SharedComponentsAndSecurityTests : UiTestBase
{
    public C_SharedComponentsAndSecurityTests(PlaywrightFixture fixture) : base(fixture)
    {
    }

    [Fact]
    public async Task C_SharedComponentsAndSecurityFlow()
    {
        await SetupAndNavigateKioskAsync(defaultDrivesJson: "[]");

        // -------------------------------------------------------------
        // שלב 1 [מקורי: C01]: שעון סרגל הסטטוס מפורמט תקין
        // -------------------------------------------------------------
        var clock = Page.Locator("#stat-live-clock");
        await Assertions.Expect(clock).ToBeVisibleAsync();
        var clockText = await clock.TextContentAsync();
        Assert.NotNull(clockText);
        Assert.Matches(@"^\d{2}:\d{2}$", clockText.Trim());

        // -------------------------------------------------------------
        // שלב 2 [מקורי: C02]: מוצג "כונן USB: לא מחובר" כשאין כוננים מחוברים
        // -------------------------------------------------------------
        var diskStat = Page.Locator("#stat-disk-free");
        await Assertions.Expect(diskStat).ToBeVisibleAsync();
        var diskText = await diskStat.TextContentAsync();
        Assert.Contains("לא מחובר", diskText);

        // -------------------------------------------------------------
        // שלב 3 [מקורי: D02]: שדה הקלט במקלדת ה-PIN מוצפן/מוסווה (type=password)
        // -------------------------------------------------------------
        var trigger = Page.Locator("#admin-secret-trigger");
        await trigger.DblClickAsync();

        var pinInput = Page.Locator(".pin-display-input");
        await Assertions.Expect(pinInput).ToBeVisibleAsync();

        var inputType = await pinInput.GetAttributeAsync("type");
        Assert.Equal("password", inputType);
    }

    [Fact]
    public async Task D_XssSanitizationFlow()
    {
        // -------------------------------------------------------------
        // שלב 1 [מקורי: D01]: ניסיון הזרקת XSS בשמות תיקיות וקבצים אינו מוצא לפועל
        // -------------------------------------------------------------
        var xssFolders = @"{
            ""name"": ""שיעורים"",
            ""relativePath"": """",
            ""isPasswordProtected"": false,
            ""files"": [],
            ""subFolders"": [
                {
                    ""name"": ""<script>window.__xss_hacked = true;</script><b>שיעור מודגש</b>"",
                    ""relativePath"": ""xss"",
                    ""isPasswordProtected"": false,
                    ""files"": [
                        { ""fileName"": ""<img src=x onerror='window.__xss_file = true'>תקין.mp3"", ""fullPath"": ""C:\\xss.mp3"", ""relativePath"": ""xss.mp3"", ""sizeBytes"": 1000, ""formattedSize"": ""1 KB"", ""fileExtension"": "".mp3"", ""lastModified"": ""2026-09-01T10:00:00"" }
                    ],
                    ""subFolders"": []
                }
            ]
        }";

        var connectedDrive = @"[{ ""driveLetter"": ""E:\\"", ""displayName"": ""USB (E:)"", ""availableFreeSpaceBytes"": 10000000, ""totalFreeSpaceBytes"": 10000000, ""volumeLabel"": ""USB"" }]";

        await SetupAndNavigateKioskAsync(defaultDrivesJson: connectedDrive, foldersJson: xssFolders);
        await Page.Locator("#card-action-copy").ClickAsync();

        // בדיקה שהסקריפט בשם התיקייה לא רץ
        var isXssFolderExecuted = await Page.EvaluateAsync<bool>("() => !!window.__xss_hacked");
        Assert.False(isXssFolderExecuted, "XSS script inside folder name was executed!");

        // כניסה לתיקייה ובדיקה שהסקריפט בשם הקובץ לא רץ
        var folderNode = Page.Locator("#files-table-body tr.folder-row").Last;
        await folderNode.ClickAsync();

        var isXssFileExecuted = await Page.EvaluateAsync<bool>("() => !!window.__xss_file");
        Assert.False(isXssFileExecuted, "XSS script inside file name was executed!");
    }

    [Fact]
    public async Task E_AppDialogModalAndToastFlow()
    {
        await SetupAndNavigateKioskAsync(defaultDrivesJson: "[]");

        // -------------------------------------------------------------
        // שלב 1: בדיקת מודאל Alert מעוצב
        // -------------------------------------------------------------
        await Page.EvaluateAsync(@"() => {
            window.__testAppDialogInteractive = true;
            window.showDialog({
                title: 'הודעת בדיקה מעוצבת',
                message: 'טקסט הודעה לבדיקה',
                type: 'success'
            });
        }");

        var overlay = Page.Locator(".app-dialog-overlay");
        await Assertions.Expect(overlay).ToBeVisibleAsync();
        await Assertions.Expect(Page.Locator(".app-dialog-title")).ToHaveTextAsync("הודעת בדיקה מעוצבת");
        await Assertions.Expect(Page.Locator(".app-dialog-message")).ToHaveTextAsync("טקסט הודעה לבדיקה");

        // סגירה ע""י לחיצה על כפתור אישור
        await Page.Locator("#app-dialog-btn-ok").ClickAsync();
        await Assertions.Expect(overlay).Not.ToBeVisibleAsync();

        // -------------------------------------------------------------
        // שלב 2: בדיקת מודאל Confirm מעוצב
        // -------------------------------------------------------------
        await Page.EvaluateAsync(@"() => {
            window.__testAppDialogInteractive = true;
            window.__confirmPromise = window.showConfirm({
                title: 'אישור בדיקה',
                message: 'האם לאשר את הפעולה?',
                confirmText: 'כן, אשר',
                cancelText: 'לא, בטל'
            });
        }");

        await Assertions.Expect(overlay).ToBeVisibleAsync();
        await Assertions.Expect(Page.Locator("#app-dialog-btn-confirm")).ToHaveTextAsync("כן, אשר");
        await Assertions.Expect(Page.Locator("#app-dialog-btn-cancel")).ToHaveTextAsync("לא, בטל");

        await Page.Locator("#app-dialog-btn-confirm").ClickAsync();
        await Assertions.Expect(overlay).Not.ToBeVisibleAsync();

        var confirmResult = await Page.EvaluateAsync<bool>("() => window.__confirmPromise");
        Assert.True(confirmResult);

        // -------------------------------------------------------------
        // שלב 3: בדיקת הודעה צפה (Toast)
        // -------------------------------------------------------------
        await Page.EvaluateAsync(@"() => {
            window.showToast('חיווי צף לבדיקה', 'info', 5000);
        }");

        var toast = Page.Locator(".app-toast");
        await Assertions.Expect(toast).ToBeVisibleAsync();
        await Assertions.Expect(Page.Locator(".app-toast-text")).ToHaveTextAsync("חיווי צף לבדיקה");
    }
}

