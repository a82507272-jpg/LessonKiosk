using System.Text.RegularExpressions;
using System.Threading.Tasks;
using LessonKiosk.Tests.Ui.Infrastructure;
using Microsoft.Playwright;
using Xunit;

namespace LessonKiosk.Tests.Ui.Kiosk;

[Trait("Category", "UI")]
public class A4_FileSelectionTests : UiTestBase
{
    private const string ConnectedDriveJson = @"[{
        ""driveLetter"": ""E:\\"",
        ""displayName"": ""USB (E:)"",
        ""availableFreeSpaceBytes"": 15000000000,
        ""totalFreeSpaceBytes"": 15000000000,
        ""volumeLabel"": ""USB""
    }]";

    public A4_FileSelectionTests(PlaywrightFixture fixture) : base(fixture)
    {
    }

    private async Task OpenFolderWithFilesAsync()
    {
        await SetupAndNavigateKioskAsync(defaultDrivesJson: ConnectedDriveJson);
        await Page.Locator("#card-action-copy").ClickAsync();

        // Navigate to 'עיון' -> 'בבא קמא' which has 2 files
        var folderRows = Page.Locator("#files-table-body tr.folder-row");
        await folderRows.Filter(new LocatorFilterOptions { HasTextString = "עיון" }).ClickAsync();
        await folderRows.Filter(new LocatorFilterOptions { HasTextString = "בבא קמא" }).ClickAsync();
    }

    [Fact]
    public async Task A4_FilesSelectionAndFilteringFlow_ValidatesAllInteractions()
    {
        await OpenFolderWithFilesAsync();

        var copyBtn = Page.Locator("#btn-start-copy");
        var countLabel = Page.Locator("#sel-files-count");
        var sizeLabel = Page.Locator("#sel-files-size");
        var rows = Page.Locator("#files-table-body tr");
        var firstRow = rows.First;
        var selectAllChk = Page.Locator("#chk-select-all-files");
        var filterInput = Page.Locator("#kiosk-filter-input");
        var clearFilterBtn = Page.Locator("#btn-clear-kiosk-filter");

        // 1. מצב התחלתי: אין בחירה, כפתור העתקה מושבת
        await Assertions.Expect(countLabel).ToHaveTextAsync("0 קבצים נבחרו");
        Assert.True(await copyBtn.IsDisabledAsync());
        Assert.Equal(2, await rows.CountAsync());

        // 2. סינון קבצים בתיקייה (Filter) וניקוי סינון
        await filterInput.FillAsync("שור שנגח");
        Assert.Equal(1, await rows.CountAsync());
        var filteredRowText = await rows.First.TextContentAsync();
        Assert.Contains("שור שנגח", filteredRowText);
        Assert.DoesNotContain("מועד ומסוכן", filteredRowText);
        await Assertions.Expect(clearFilterBtn).ToBeVisibleAsync();

        await clearFilterBtn.ClickAsync();
        Assert.Equal(2, await rows.CountAsync());
        await Assertions.Expect(clearFilterBtn).Not.ToBeVisibleAsync();

        // 3. מיון לפי גודל ולפי תאריך (עולה / יורד)
        var sizeHeader = Page.Locator("th.th-sortable[data-sort='size']");
        var dateHeader = Page.Locator("th.th-sortable[data-sort='date']");

        // גודל: לחיצה ראשונה עולה, לחיצה שנייה יורד
        await sizeHeader.ClickAsync();
        var firstSizeText = await Page.Locator("#files-table-body tr").First.TextContentAsync();
        Assert.Contains("שיעור 01", firstSizeText);

        await sizeHeader.ClickAsync();
        firstSizeText = await Page.Locator("#files-table-body tr").First.TextContentAsync();
        Assert.Contains("שיעור 02", firstSizeText);

        // תאריך: לחיצה ראשונה עולה, לחיצה שנייה יורד
        await dateHeader.ClickAsync();
        var firstDateText = await Page.Locator("#files-table-body tr").First.TextContentAsync();
        Assert.Contains("שיעור 01", firstDateText);

        await dateHeader.ClickAsync();
        firstDateText = await Page.Locator("#files-table-body tr").First.TextContentAsync();
        Assert.Contains("שיעור 02", firstDateText);

        // 4. בחירת קובץ בודד, סימון שורה, הפעלת כפתור העתקה ועדכון מונה ונפח
        await firstRow.ClickAsync();
        await Assertions.Expect(firstRow).ToHaveClassAsync(new Regex("selected"));
        Assert.True(await firstRow.Locator(".item-chk").IsCheckedAsync());
        Assert.False(await copyBtn.IsDisabledAsync());
        await Assertions.Expect(countLabel).ToHaveTextAsync("1 קבצים נבחרו");

        var sizeText = await sizeLabel.TextContentAsync();
        Assert.NotNull(sizeText);
        Assert.Contains("MB", sizeText);
        Assert.DoesNotContain("0 MB", sizeText);

        // 5. בחירת קובץ שני -> מונה מתעדכן ל-2
        await rows.Nth(1).ClickAsync();
        await Assertions.Expect(countLabel).ToHaveTextAsync("2 קבצים נבחרו");

        // 6. ביטול בחירה בלחיצה חוזרת על שורה
        await firstRow.ClickAsync();
        await Assertions.Expect(firstRow).Not.ToHaveClassAsync(new Regex("selected"));
        Assert.False(await firstRow.Locator(".item-chk").IsCheckedAsync());
        await Assertions.Expect(countLabel).ToHaveTextAsync("1 קבצים נבחרו");

        // 7. בחירת הכל (Select All)
        await selectAllChk.ClickAsync();
        var count = await rows.CountAsync();
        for (int i = 0; i < count; i++)
        {
            await Assertions.Expect(rows.Nth(i)).ToHaveClassAsync(new Regex("selected"));
        }
        await Assertions.Expect(countLabel).ToHaveTextAsync($"{count} קבצים נבחרו");

        // 8. ביטול בחירת הכל -> איפוס ל-0 והשבתת כפתור העתקה
        await selectAllChk.ClickAsync();
        await Assertions.Expect(countLabel).ToHaveTextAsync("0 קבצים נבחרו");
        for (int i = 0; i < count; i++)
        {
            await Assertions.Expect(rows.Nth(i)).Not.ToHaveClassAsync(new Regex("selected"));
        }
        Assert.True(await copyBtn.IsDisabledAsync());
    }

    [Fact]
    public async Task A4_FolderSelectionFlow_ValidatesFolderRowSelectionAndMetrics()
    {
        await SetupAndNavigateKioskAsync(defaultDrivesJson: ConnectedDriveJson);
        await Page.Locator("#card-action-copy").ClickAsync();

        var countLabel = Page.Locator("#sel-files-count");
        var sizeLabel = Page.Locator("#sel-files-size");
        var copyBtn = Page.Locator("#btn-start-copy");

        // 1. לחיצה על תיבת סימון של תיקייה ראשית 'הלכה'
        var halachaRow = Page.Locator("#files-table-body tr.folder-row", new PageLocatorOptions { HasTextString = "הלכה" });
        await halachaRow.Locator(".folder-chk").ClickAsync();

        // שורת התיקייה מסומנת כנבחרת
        await Assertions.Expect(halachaRow).ToHaveClassAsync(new Regex("selected"));

        // כפתור העתקה מופעל
        Assert.False(await copyBtn.IsDisabledAsync());

        // מונה ונפח כולל מחושבים לפי הקבצים שבתוך התיקייה הנבחרת
        var countText = await countLabel.TextContentAsync();
        Assert.NotNull(countText);
        Assert.Contains("1 קבצים", countText);

        var sizeText = await sizeLabel.TextContentAsync();
        Assert.NotNull(sizeText);
        Assert.Contains("MB", sizeText);
        Assert.DoesNotContain("0 MB", sizeText);

        // 2. בחירת תיקייה נוספת 'עיון' במקביל
        var iyunRow = Page.Locator("#files-table-body tr.folder-row", new PageLocatorOptions { HasTextString = "עיון" });
        await iyunRow.Locator(".folder-chk").ClickAsync();

        var multiCountText = await countLabel.TextContentAsync();
        Assert.NotNull(multiCountText);
        Assert.Contains("תיקיות", multiCountText);
        Assert.False(await copyBtn.IsDisabledAsync());
    }

    [Fact]
    public async Task A4_FileSelection_ResetsOnFolderNavigation()
    {
        await SetupAndNavigateKioskAsync(defaultDrivesJson: ConnectedDriveJson);
        await Page.Locator("#card-action-copy").ClickAsync();

        var countLabel = Page.Locator("#sel-files-count");
        var copyBtn = Page.Locator("#btn-start-copy");
        var folderRows = Page.Locator("#files-table-body tr.folder-row");

        // 1. כניסה ל-עיון -> בבא קמא ובחירת קובץ ראשון
        await folderRows.Filter(new LocatorFilterOptions { HasTextString = "עיון" }).ClickAsync();
        await folderRows.Filter(new LocatorFilterOptions { HasTextString = "בבא קמא" }).ClickAsync();

        var bavaFileRow = Page.Locator("#files-table-body tr.file-row").First;
        await bavaFileRow.ClickAsync();

        await Assertions.Expect(countLabel).ToHaveTextAsync(new Regex("1 קבצים נבחרו"));
        Assert.False(await copyBtn.IsDisabledAsync());

        // 2. חזרה לשורש דרך שביל פירורי הלחם (Breadcrumbs)
        await Page.Locator("#folder-breadcrumbs .crumb").First.ClickAsync();

        // מונה הבחירה מתאפס ל-0 וכפתור העתקה מושבת!
        await Assertions.Expect(countLabel).ToHaveTextAsync(new Regex("0 קבצים נבחרו"));
        Assert.True(await copyBtn.IsDisabledAsync());

        // 3. כניסה לתיקיית 'הלכה' - מצב נקי, ובחירת קובץ בתוכה
        await folderRows.Filter(new LocatorFilterOptions { HasTextString = "הלכה" }).ClickAsync();
        await Assertions.Expect(countLabel).ToHaveTextAsync(new Regex("0 קבצים נבחרו"));

        var halachaFileRow = Page.Locator("#files-table-body tr.file-row").First;
        await halachaFileRow.ClickAsync();
        await Assertions.Expect(countLabel).ToHaveTextAsync(new Regex("1 קבצים נבחרו"));

        // 4. חזרה ל-בבא קמא - הבחירות הקודמות התאפסו, והקובץ הראשון אינו מסומן
        await Page.Locator("#folder-breadcrumbs .crumb").First.ClickAsync();
        await folderRows.Filter(new LocatorFilterOptions { HasTextString = "עיון" }).ClickAsync();
        await folderRows.Filter(new LocatorFilterOptions { HasTextString = "בבא קמא" }).ClickAsync();

        await Assertions.Expect(countLabel).ToHaveTextAsync(new Regex("0 קבצים נבחרו"));
        var bavaFileFirst = Page.Locator("#files-table-body tr.file-row").First;
        await Assertions.Expect(bavaFileFirst).Not.ToHaveClassAsync(new Regex("selected"));
        var bavaFileChk = bavaFileFirst.Locator(".file-chk");
        Assert.False(await bavaFileChk.IsCheckedAsync(), "File in first folder should be reset and not checked!");
    }
}
