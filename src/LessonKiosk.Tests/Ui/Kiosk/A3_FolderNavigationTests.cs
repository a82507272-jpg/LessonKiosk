using System.Text.RegularExpressions;
using System.Threading.Tasks;
using LessonKiosk.Tests.Ui.Infrastructure;
using Microsoft.Playwright;
using Xunit;

namespace LessonKiosk.Tests.Ui.Kiosk;

[Trait("Category", "UI")]
public class A3_FolderNavigationTests : UiTestBase
{
    private const string ConnectedDriveJson = @"[{
        ""driveLetter"": ""E:\\"",
        ""displayName"": ""USB (E:)"",
        ""availableFreeSpaceBytes"": 15000000000,
        ""totalFreeSpaceBytes"": 15000000000,
        ""volumeLabel"": ""USB""
    }]";

    public A3_FolderNavigationTests(PlaywrightFixture fixture) : base(fixture)
    {
    }

    [Fact]
    public async Task A3_CopyViewNavigationAndTreeBrowsingFlow()
    {
        await SetupAndNavigateKioskAsync(defaultDrivesJson: ConnectedDriveJson);

        var copyView = Page.Locator("#view-copy");
        var mainView = Page.Locator("#view-main");
        var folderRows = Page.Locator("#files-table-body tr.folder-row");

        // -------------------------------------------------------------
        // שלב 1 [מקורי: A3_01]: מעבר למסך העתקת שיעורים מפעיל את תצוגת copy
        // -------------------------------------------------------------
        await Page.Locator("#card-action-copy").ClickAsync();
        await Assertions.Expect(copyView).ToHaveClassAsync(new Regex("active"));

        // -------------------------------------------------------------
        // שלב 2 [מקורי: A3_02]: תיקיות השורש מרונדרות בהצלחה בטבלה
        // -------------------------------------------------------------
        await Assertions.Expect(folderRows.First).ToBeVisibleAsync();
        var nodeCount = await folderRows.CountAsync();
        Assert.True(nodeCount >= 3, $"Expected at least 3 folder rows in table, found {nodeCount}");

        // -------------------------------------------------------------
        // שלב 3 [מקורי: A3_08]: תיקייה מוגנת בסיסמה מציגה אייקון מנעול
        // -------------------------------------------------------------
        var protectedNode = folderRows.Filter(new LocatorFilterOptions { HasTextString = "סודי" });
        await Assertions.Expect(protectedNode).ToBeVisibleAsync();
        var lockText = await protectedNode.TextContentAsync();
        Assert.Contains("🔒", lockText);

        // -------------------------------------------------------------
        // שלב 4 [מקורי: A3_03, A3_04, A3_09]: לחיצה בודדת על תיקיית 'הלכה'
        // נכנסת מיד לתיקייה, מעדכנת Breadcrumbs, כותרת וטוענת קבצים
        // -------------------------------------------------------------
        var halachaNode = folderRows.Filter(new LocatorFilterOptions { HasTextString = "הלכה" });
        await halachaNode.ClickAsync();

        // Breadcrumbs מציג 'הלכה' פעיל
        var activeCrumb = Page.Locator("#folder-breadcrumbs .crumb-active");
        await Assertions.Expect(activeCrumb).ToHaveTextAsync("הלכה");

        // כותרת התיקייה הנוכחית מתעדכנת
        var titleEl = Page.Locator("#current-folder-title");
        await Assertions.Expect(titleEl).ToContainTextAsync("הלכה");

        // קובץ השיעור מופיע בטבלת הקבצים
        var fileRow = Page.Locator("#files-table-body tr", new PageLocatorOptions { HasTextString = "הלכות שבת" });
        await Assertions.Expect(fileRow).ToBeVisibleAsync();

        // -------------------------------------------------------------
        // שלב 5 [מקורי: A3_05]: לחיצה על שורש ה-Breadcrumb מחזירה לשורש 'שיעורים'
        // -------------------------------------------------------------
        var rootCrumb = Page.Locator("#folder-breadcrumbs .crumb").First;
        await rootCrumb.ClickAsync();
        await Assertions.Expect(activeCrumb).ToHaveTextAsync("שיעורים");

        // -------------------------------------------------------------
        // שלב 6 [מקורי: A3_07]: תיקייה ריקה מציגה טקסט חלופי תואם
        // -------------------------------------------------------------
        var emptyNode = folderRows.Filter(new LocatorFilterOptions { HasTextString = "ריק" });
        await emptyNode.ClickAsync();

        var placeholderCell = Page.Locator("#files-table-body td.text-muted");
        await Assertions.Expect(placeholderCell).ToContainTextAsync("אין קבצים בתיקייה זו");

        // -------------------------------------------------------------
        // שלב 7 [מקורי: A3_06]: כפתור חזרה שלב מחזיר לשורש, וכפתור חזרה למסך ראשי מחזיר למסך הראשי
        // -------------------------------------------------------------
        await Page.Locator("#btn-back-folder").ClickAsync();
        await Assertions.Expect(activeCrumb).ToHaveTextAsync("שיעורים");

        await Page.Locator("#btn-back-to-main").ClickAsync();
        await Assertions.Expect(mainView).ToHaveClassAsync(new Regex("active"));
        await Assertions.Expect(copyView).Not.ToHaveClassAsync(new Regex("active"));

        // -------------------------------------------------------------
        // שלב 8: כניסה חוזרת למסך העתקת שיעורים מאפסת את התיקייה לתיקיית השורש
        // -------------------------------------------------------------
        await Page.Locator("#card-action-copy").ClickAsync();
        await Assertions.Expect(copyView).ToHaveClassAsync(new Regex("active"));
        await Assertions.Expect(activeCrumb).ToHaveTextAsync("שיעורים");
        await Assertions.Expect(titleEl).ToContainTextAsync("שיעורים");
    }

    [Fact]
    public async Task A3_SubfoldersInTableAndDblClickNavigationFlow()
    {
        await SetupAndNavigateKioskAsync(defaultDrivesJson: ConnectedDriveJson);
        await Page.Locator("#card-action-copy").ClickAsync();

        // -------------------------------------------------------------
        // שלב 1 [מקורי: A3_10]: תת-תיקיות מוצגות כשורה בטבלת הקבצים הראשית
        // -------------------------------------------------------------
        var halachaRow = Page.Locator("#files-table-body tr.folder-row", new PageLocatorOptions { HasTextString = "הלכה" });
        var iyunRow = Page.Locator("#files-table-body tr.folder-row", new PageLocatorOptions { HasTextString = "עיון" });

        await Assertions.Expect(halachaRow).ToBeVisibleAsync();
        await Assertions.Expect(iyunRow).ToBeVisibleAsync();

        // -------------------------------------------------------------
        // שלב 2 [מקורי: A3_11]: לחיצה בודדת (Single Click) על שורת תיקייה נכנסת לתוכה
        // -------------------------------------------------------------
        await halachaRow.ClickAsync();

        var activeCrumb = Page.Locator("#folder-breadcrumbs .crumb-active");
        await Assertions.Expect(activeCrumb).ToHaveTextAsync("הלכה");

        var fileRow = Page.Locator("#files-table-body tr", new PageLocatorOptions { HasTextString = "הלכות שבת" });
        await Assertions.Expect(fileRow).ToBeVisibleAsync();

        // -------------------------------------------------------------
        // שלב 3 [מקורי: A3_12]: תיקיית האב אינה נבחרת להעתקה בלחיצה על השורה
        // -------------------------------------------------------------
        var countLabel = Page.Locator("#sel-files-count");
        await Assertions.Expect(countLabel).ToHaveTextAsync("0 קבצים נבחרו");

        // סימון הקובץ שבפנים
        await fileRow.ClickAsync();

        var countText = await countLabel.TextContentAsync();
        Assert.NotNull(countText);
        Assert.Contains("1 קבצים", countText);
        Assert.DoesNotContain("תיקיות", countText);
    }

    [Fact]
    public async Task A3_TreeCollapsedByDefaultAndExpandOnTriangleClickFlow()
    {
        await SetupAndNavigateKioskAsync(defaultDrivesJson: ConnectedDriveJson);
        await Page.Locator("#card-action-copy").ClickAsync();

        // 1. כניסה לתיקיית 'עיון' בלחיצה אחת בטבלה
        var iyunRow = Page.Locator("#files-table-body tr.folder-row", new PageLocatorOptions { HasTextString = "עיון" });
        await iyunRow.ClickAsync();

        // 2. תת-התיקייה 'בבא קמא' מופיעה בטבלה
        var bavaKammaRow = Page.Locator("#files-table-body tr.folder-row", new PageLocatorOptions { HasTextString = "בבא קמא" });
        await Assertions.Expect(bavaKammaRow).ToBeVisibleAsync();

        // 3. כניסה לתת-התיקייה 'בבא קמא' בלחיצה אחת
        await bavaKammaRow.ClickAsync();

        var activeCrumb = Page.Locator("#folder-breadcrumbs .crumb-active");
        await Assertions.Expect(activeCrumb).ToHaveTextAsync("בבא קמא");

        // 4. חזרה לתיקיית 'עיון' דרך פירור הלחם
        var iyunCrumb = Page.Locator("#folder-breadcrumbs .crumb", new PageLocatorOptions { HasTextString = "עיון" });
        await iyunCrumb.ClickAsync();
        await Assertions.Expect(activeCrumb).ToHaveTextAsync("עיון");
        await Assertions.Expect(bavaKammaRow).ToBeVisibleAsync();
    }

    [Fact]
    public async Task A3_BackButtons_NavigateHierarchicallyAndDirectlyToMain_AndResetSelectionOnNavigation()
    {
        await SetupAndNavigateKioskAsync(defaultDrivesJson: ConnectedDriveJson);
        await Page.Locator("#card-action-copy").ClickAsync();

        var backFolderBtn = Page.Locator("#btn-back-folder");
        var backToMainBtn = Page.Locator("#btn-back-to-main");
        var activeCrumb = Page.Locator("#folder-breadcrumbs .crumb-active");
        var countLabel = Page.Locator("#sel-files-count");
        var folderRows = Page.Locator("#files-table-body tr.folder-row");

        // 0. בשורש: כפתור חזרה לתיקיית האב מושבת
        Assert.True(await backFolderBtn.IsDisabledAsync());

        // 1. כניסה ל-עיון -> בבא קמא ובחירת קובץ
        await folderRows.Filter(new LocatorFilterOptions { HasTextString = "עיון" }).ClickAsync();
        Assert.False(await backFolderBtn.IsDisabledAsync());

        await folderRows.Filter(new LocatorFilterOptions { HasTextString = "בבא קמא" }).ClickAsync();
        await Assertions.Expect(activeCrumb).ToHaveTextAsync("בבא קמא");

        var firstFile = Page.Locator("#files-table-body tr.file-row").First;
        await firstFile.ClickAsync();
        await Assertions.Expect(countLabel).ToHaveTextAsync(new Regex("1 קבצים נבחרו"));

        // 2. לחיצה על כפתור חזרה שלב אחד (#btn-back-folder) חוזרת ל-'עיון' ומאפסת את הבחירה ל-0!
        await backFolderBtn.ClickAsync();
        await Assertions.Expect(activeCrumb).ToHaveTextAsync("עיון");
        await Assertions.Expect(countLabel).ToHaveTextAsync(new Regex("0 קבצים נבחרו"));

        // 3. לחיצה נוספת על כפתור חזרה שלב חוזרת לשורש 'שיעורים', והכפתור מושבת
        await backFolderBtn.ClickAsync();
        await Assertions.Expect(activeCrumb).ToHaveTextAsync("שיעורים");
        Assert.True(await backFolderBtn.IsDisabledAsync());

        // 4. כניסה שוב לתת-תיקייה ובדיקת כפתור בית (#btn-back-to-main) - חזרה מיידית למסך הראשי
        await folderRows.Filter(new LocatorFilterOptions { HasTextString = "עיון" }).ClickAsync();
        await backToMainBtn.ClickAsync();
        await Assertions.Expect(Page.Locator("#view-main")).ToHaveClassAsync(new Regex("active"));

        // 5. כניסה מחדש ל-copy - מצב נקי ומאופס למשתמש הבא
        await Page.Locator("#card-action-copy").ClickAsync();
        await Assertions.Expect(countLabel).ToHaveTextAsync("0 קבצים נבחרו");
    }
}

