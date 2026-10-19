using System.Text.RegularExpressions;
using System.Threading.Tasks;
using LessonKiosk.Tests.Ui.Infrastructure;
using Microsoft.Playwright;
using Xunit;

namespace LessonKiosk.Tests.Ui.Kiosk;

[Trait("Category", "UI")]
public class A10_MainScreenSearchTests : UiTestBase
{
    private const string ConnectedDriveJson = @"[{
        ""driveLetter"": ""E:\\"",
        ""displayName"": ""USB (E:)"",
        ""availableFreeSpaceBytes"": 15000000000,
        ""totalFreeSpaceBytes"": 15000000000,
        ""volumeLabel"": ""USB""
    }]";

    public A10_MainScreenSearchTests(PlaywrightFixture fixture) : base(fixture)
    {
    }

    [Fact]
    public async Task A10_MainScreenSearch_DisplaysSearchBarWhenDriveConnected()
    {
        await SetupAndNavigateKioskAsync(defaultDrivesJson: ConnectedDriveJson);

        var searchInput = Page.Locator("#main-search-input");
        var searchWrapper = Page.Locator("#main-search-wrapper");
        var copyCard = Page.Locator("#card-action-copy");
        var reqCard = Page.Locator("#card-action-request");

        // ודא שהמסך הראשי פעיל
        await Assertions.Expect(Page.Locator("#view-main")).ToHaveClassAsync(new Regex("active"));

        // ודא שסרגל החיפוש וכרטיסי הפעולה מוצגים
        await Assertions.Expect(searchWrapper).ToBeVisibleAsync();
        await Assertions.Expect(searchInput).ToBeVisibleAsync();
        await Assertions.Expect(copyCard).ToBeVisibleAsync();
        await Assertions.Expect(reqCard).ToBeVisibleAsync();

        // ודא שהטקסט ב-placeholder נקי ללא המילה 'לדוגמה'
        var placeholder = await searchInput.GetAttributeAsync("placeholder");
        Assert.NotNull(placeholder);
        Assert.DoesNotContain("לדוגמה", placeholder);
    }

    [Fact]
    public async Task A10_MainScreenSearch_FindsPublicFiles_AndNavigatesToFolderWithSelectedFile()
    {
        await SetupAndNavigateKioskAsync(defaultDrivesJson: ConnectedDriveJson);

        var searchInput = Page.Locator("#main-search-input");
        var searchBtn = Page.Locator("#btn-do-main-search");
        var resultsPanel = Page.Locator("#main-search-results-panel");
        var resultsList = Page.Locator("#main-search-list");

        // 1. הקלדת מחרוזת חיפוש ולחיצה יזומה על כפתור החיפוש
        await searchInput.FillAsync("שור שנגח");
        await searchBtn.ClickAsync();

        // 2. פנל התוצאות מופיע ומציג את השיעור
        await Assertions.Expect(resultsPanel).ToBeVisibleAsync();
        var resultItem = resultsList.Locator(".main-search-item").First;
        await Assertions.Expect(resultItem).ToBeVisibleAsync();

        var itemText = await resultItem.TextContentAsync();
        Assert.Contains("שיעור 02 - שור שנגח", itemText);
        Assert.Contains("עיון > בבא קמא", itemText);

        // 3. לחיצה על השיעור הנמצא
        await resultItem.ClickAsync();

        // 4. המסך עובר למסך ההעתקה
        await Assertions.Expect(Page.Locator("#view-copy")).ToHaveClassAsync(new Regex("active"));

        // 5. התיקייה נפתחת, הקובץ מסומן כנבחר, והמונה מתעדכן
        var countLabel = Page.Locator("#sel-files-count");
        var copyBtn = Page.Locator("#btn-start-copy");
        await Assertions.Expect(countLabel).ToHaveTextAsync("1 קבצים נבחרו");
        Assert.False(await copyBtn.IsDisabledAsync());

        // ודא שהשורה של שיעור 02 מסומנת בטבלה
        var selectedRow = Page.Locator("#files-table-body tr.selected");
        await Assertions.Expect(selectedRow).ToBeVisibleAsync();
        var rowText = await selectedRow.TextContentAsync();
        Assert.Contains("שיעור 02 - שור שנגח", rowText);
    }

    [Fact]
    public async Task A10_MainScreenSearch_FindsPublicFolders_AndNavigatesDirectlyToFolder()
    {
        await SetupAndNavigateKioskAsync(defaultDrivesJson: ConnectedDriveJson);

        var searchInput = Page.Locator("#main-search-input");
        var searchBtn = Page.Locator("#btn-do-main-search");
        var resultsPanel = Page.Locator("#main-search-results-panel");
        var resultsList = Page.Locator("#main-search-list");

        // 1. חיפוש שם של תיקייה ולחיצה על כפתור החיפוש
        await searchInput.FillAsync("הלכה");
        await searchBtn.ClickAsync();

        // 2. פנל התוצאות מציג את כרטיס התיקייה
        await Assertions.Expect(resultsPanel).ToBeVisibleAsync();
        var folderItem = resultsList.Locator(".main-search-folder-item").First;
        await Assertions.Expect(folderItem).ToBeVisibleAsync();

        var itemText = await folderItem.TextContentAsync();
        Assert.Contains("הלכה", itemText);
        Assert.Contains("פתח תיקייה", itemText);

        // 3. לחיצה על כרטיס התיקייה
        await folderItem.ClickAsync();

        // 4. מעבר למסך ההעתקה ופתיחת התיקייה 'הלכה'
        await Assertions.Expect(Page.Locator("#view-copy")).ToHaveClassAsync(new Regex("active"));
        var activeCrumb = Page.Locator("#folder-breadcrumbs .crumb.crumb-active");
        await Assertions.Expect(activeCrumb).ToHaveTextAsync("הלכה");

        // ודא שקובץ השיעור מתוך תיקיית הלכה מוצג בטבלה
        var fileRow = Page.Locator("#files-table-body tr", new PageLocatorOptions { HasTextString = "הלכות שבת" });
        await Assertions.Expect(fileRow).ToBeVisibleAsync();
    }

    [Fact]
    public async Task A10_MainScreenSearch_DoesNotExposeProtectedFolderFiles()
    {
        // עץ תיקיות שבו תיקייה 'סודי' מוגנת בסיסמה
        var customTreeJson = @"{
            ""name"": ""שיעורים"",
            ""relativePath"": """",
            ""isPasswordProtected"": false,
            ""files"": [],
            ""subFolders"": [
                {
                    ""name"": ""פומבי"",
                    ""relativePath"": ""פומבי"",
                    ""isPasswordProtected"": false,
                    ""files"": [
                        { ""fileName"": ""שיעור פומבי.mp3"", ""fullPath"": ""C:\\Lessons\\פומבי\\שיעור פומבי.mp3"", ""relativePath"": ""פומבי\\שיעור פומבי.mp3"", ""sizeBytes"": 10000000, ""formattedSize"": ""9.5 MB"", ""fileExtension"": "".mp3"", ""lastModified"": ""2026-09-01T10:00:00"" }
                    ],
                    ""subFolders"": []
                },
                {
                    ""name"": ""סודי"",
                    ""relativePath"": ""סודי"",
                    ""isPasswordProtected"": true,
                    ""files"": [
                        { ""fileName"": ""שיעור סודי ביותר.mp3"", ""fullPath"": ""C:\\Lessons\\סודי\\שיעור סודי ביותר.mp3"", ""relativePath"": ""סודי\\שיעור סודי ביותר.mp3"", ""sizeBytes"": 20000000, ""formattedSize"": ""19.1 MB"", ""fileExtension"": "".mp3"", ""lastModified"": ""2026-09-01T10:00:00"" }
                    ],
                    ""subFolders"": []
                }
            ]
        }";

        await SetupAndNavigateKioskAsync(defaultDrivesJson: ConnectedDriveJson, foldersJson: customTreeJson);

        var searchInput = Page.Locator("#main-search-input");
        var searchBtn = Page.Locator("#btn-do-main-search");
        var resultsPanel = Page.Locator("#main-search-results-panel");
        var emptyMessage = Page.Locator(".main-search-empty");

        // חיפוש שם התיקייה/הקובץ הסודי ולחיצה על חיפוש
        await searchInput.FillAsync("סודי");
        await searchBtn.ClickAsync();

        await Assertions.Expect(resultsPanel).ToBeVisibleAsync();
        await Assertions.Expect(emptyMessage).ToBeVisibleAsync();

        var emptyText = await emptyMessage.TextContentAsync();
        Assert.Contains("לא נמצאו שיעורים", emptyText);
        Assert.Contains("תיקיות מוגנים בסיסמה אינם נכללים בחיפוש", emptyText);

        // ודא שלא הוצג שום פריט תוצאה (לא תיקייה ולא קובץ)
        var itemsCount = await Page.Locator(".main-search-item").CountAsync();
        Assert.Equal(0, itemsCount);
    }

    [Fact]
    public async Task A10_MainScreenSearch_TypingDoesNotTriggerSearchAutomatically()
    {
        await SetupAndNavigateKioskAsync(defaultDrivesJson: ConnectedDriveJson);

        var searchInput = Page.Locator("#main-search-input");
        var resultsPanel = Page.Locator("#main-search-results-panel");

        // הקלדת טקסט ארוך ללא לחיצה על חיפוש
        await searchInput.FillAsync("שור שנגח");

        // המתנה קצרה לוודא ששום חיפוש לא רץ אוטומטית
        await Task.Delay(500);

        await Assertions.Expect(resultsPanel).Not.ToBeVisibleAsync();
    }

    [Fact]
    public async Task A10_MainScreenSearch_RequiresAtLeast4Characters()
    {
        await SetupAndNavigateKioskAsync(defaultDrivesJson: ConnectedDriveJson);

        var searchInput = Page.Locator("#main-search-input");
        var searchBtn = Page.Locator("#btn-do-main-search");
        var resultsPanel = Page.Locator("#main-search-results-panel");
        var resultsList = Page.Locator("#main-search-list");

        // 1. הזנת 3 תווים בלבד ולחיצה על חיפוש
        await searchInput.FillAsync("הלח");
        await searchBtn.ClickAsync();

        // 2. פנל התוצאות מציג הודעת הנחיה ל-4 תווים ומעלה
        await Assertions.Expect(resultsPanel).ToBeVisibleAsync();
        var emptyMessage = resultsList.Locator(".main-search-empty");
        await Assertions.Expect(emptyMessage).ToBeVisibleAsync();
        var text = await emptyMessage.TextContentAsync();
        Assert.Contains("יש להזין לפחות 4 אותיות לחיפוש", text);
    }
}
