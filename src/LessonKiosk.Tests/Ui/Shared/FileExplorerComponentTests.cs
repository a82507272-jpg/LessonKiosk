using System.Threading.Tasks;
using LessonKiosk.Tests.Ui.Infrastructure;
using Microsoft.Playwright;
using Xunit;

namespace LessonKiosk.Tests.Ui.Shared;

[Trait("Category", "UI")]
public class FileExplorerComponentTests : UiTestBase
{
    public FileExplorerComponentTests(PlaywrightFixture fixture) : base(fixture)
    {
    }

    private static string SampleFoldersTreeJson => @"{
        ""name"": ""שיעורים"",
        ""relativePath"": """",
        ""isPasswordProtected"": false,
        ""files"": [
            { ""fileName"": ""שיעור_כללי.mp3"", ""fullPath"": ""C:\\שיעור_כללי.mp3"", ""relativePath"": ""שיעור_כללי.mp3"", ""sizeBytes"": 5000000, ""formattedSize"": ""5 MB"", ""fileExtension"": "".mp3"", ""duration"": ""45:00"", ""lastModified"": ""2026-09-01T10:00:00"" }
        ],
        ""subFolders"": [
            {
                ""name"": ""הלכה"",
                ""relativePath"": ""הלכה"",
                ""isPasswordProtected"": false,
                ""files"": [
                    { ""fileName"": ""הלכות_שבת.mp3"", ""fullPath"": ""C:\\הלכות_שבת.mp3"", ""relativePath"": ""הלכה/הלכות_שבת.mp3"", ""sizeBytes"": 12000000, ""formattedSize"": ""12 MB"", ""fileExtension"": "".mp3"", ""duration"": ""30:00"", ""lastModified"": ""2026-09-02T10:00:00"" },
                    { ""fileName"": ""אורח_חיים.mp3"", ""fullPath"": ""C:\\אורח_חיים.mp3"", ""relativePath"": ""הלכה/אורח_חיים.mp3"", ""sizeBytes"": 8000000, ""formattedSize"": ""8 MB"", ""fileExtension"": "".mp3"", ""duration"": ""15:00"", ""lastModified"": ""2026-09-03T10:00:00"" }
                ],
                ""subFolders"": []
            },
            {
                ""name"": ""עיון"",
                ""relativePath"": ""עיון"",
                ""isPasswordProtected"": false,
                ""files"": [
                    { ""fileName"": ""בבא_קמא.mp3"", ""fullPath"": ""C:\\בבא_קמא.mp3"", ""relativePath"": ""עיון/בבא_קמא.mp3"", ""sizeBytes"": 25000000, ""formattedSize"": ""25 MB"", ""fileExtension"": "".mp3"", ""duration"": ""60:00"", ""lastModified"": ""2026-09-04T10:00:00"" }
                ],
                ""subFolders"": []
            },
            {
                ""name"": ""סודי"",
                ""relativePath"": ""סודי"",
                ""isPasswordProtected"": true,
                ""files"": [
                    { ""fileName"": ""שיעור_נעול.mp3"", ""fullPath"": ""C:\\שיעור_נעול.mp3"", ""relativePath"": ""סודי/שיעור_נעול.mp3"", ""sizeBytes"": 10000000, ""formattedSize"": ""10 MB"", ""fileExtension"": "".mp3"", ""duration"": ""20:00"", ""lastModified"": ""2026-09-05T10:00:00"" }
                ],
                ""subFolders"": []
            }
        ]
    }";

    [Fact]
    public async Task SingleClickOnFolder_NavigatesDirectlyIntoFolder()
    {
        await SetupAndNavigateKioskAsync(foldersJson: SampleFoldersTreeJson);

        // Mount FileExplorerComponent in a test container
        await Page.EvaluateAsync(@"() => {
            const container = document.createElement('div');
            container.id = 'test-fe-container';
            container.style.width = '800px';
            container.style.height = '500px';
            document.body.appendChild(container);

            window.__feInstance = window.FileExplorerComponent.mount(container, {
                mode: 'both',
                allowMultiple: true,
                allowFolderSelection: true
            });
        }");

        // Wait for table rows to appear
        var halachaRow = Page.Locator("#test-fe-container tr.folder-row", new PageLocatorOptions { HasTextString = "הלכה" });
        await Assertions.Expect(halachaRow).ToBeVisibleAsync();

        // SINGLE CLICK directly on the folder text / row (outside the checkbox)
        var rowTextCell = halachaRow.Locator("td").Nth(1);
        await rowTextCell.ClickAsync();

        // Should navigate directly into "הלכה" WITHOUT needing a double click!
        var shabbatFile = Page.Locator("#test-fe-container tr.file-row", new PageLocatorOptions { HasTextString = "הלכות_שבת" });
        await Assertions.Expect(shabbatFile).ToBeVisibleAsync();

        // Breadcrumb should show "הלכה"
        var breadcrumbs = Page.Locator("#test-fe-container .fe-breadcrumbs-box");
        await Assertions.Expect(breadcrumbs).ToContainTextAsync("הלכה");
    }

    [Fact]
    public async Task CheckboxClick_TogglesSelection_WithoutNavigating()
    {
        await SetupAndNavigateKioskAsync(foldersJson: SampleFoldersTreeJson);

        await Page.EvaluateAsync(@"() => {
            const container = document.createElement('div');
            container.id = 'test-fe-container-chk';
            document.body.appendChild(container);

            window.__lastSelection = null;
            window.__feInstance = window.FileExplorerComponent.mount(container, {
                mode: 'both',
                allowMultiple: true,
                allowFolderSelection: true,
                onSelectionChange: (sel) => {
                    window.__lastSelection = sel;
                }
            });
        }");

        var halachaRow = Page.Locator("#test-fe-container-chk tr.folder-row", new PageLocatorOptions { HasTextString = "הלכה" });
        await Assertions.Expect(halachaRow).ToBeVisibleAsync();

        // Click directly on the checkbox
        var chk = halachaRow.Locator("input[type='checkbox']");
        await chk.ClickAsync();

        // Row should be selected
        await Assertions.Expect(halachaRow).ToHaveClassAsync(new System.Text.RegularExpressions.Regex(".*selected.*"));

        // Breadcrumb must STILL be at root (did not navigate!)
        var breadcrumbs = Page.Locator("#test-fe-container-chk .fe-breadcrumbs-box");
        var text = await breadcrumbs.TextContentAsync();
        Assert.DoesNotContain("הלכות_שבת", text);

        // Files inside root should still be visible, NOT files inside הלכה
        var rootFile = Page.Locator("#test-fe-container-chk tr.file-row", new PageLocatorOptions { HasTextString = "שיעור_כללי" });
        await Assertions.Expect(rootFile).ToBeVisibleAsync();
    }

    [Fact]
    public async Task ColumnSorting_TogglesSortOrder()
    {
        await SetupAndNavigateKioskAsync(foldersJson: SampleFoldersTreeJson);

        await Page.EvaluateAsync(@"() => {
            const container = document.createElement('div');
            container.id = 'test-fe-container-sort';
            document.body.appendChild(container);

            window.__feInstance = window.FileExplorerComponent.mount(container, {
                mode: 'both',
                startPath: 'הלכה'
            });
        }");

        // הלכה has: אורח_חיים (15:00, 8 MB) and הלכות_שבת (30:00, 12 MB)
        var tableRows = Page.Locator("#test-fe-container-sort tr.file-row");
        await Assertions.Expect(tableRows.First).ToBeVisibleAsync();

        // 1. Initial default is Name Ascending (א comes before ה): אורח_חיים is first
        var initialRowText = await tableRows.First.TextContentAsync();
        Assert.Contains("אורח_חיים", initialRowText);

        // 2. Click column header for Name to toggle to Descending: הלכות_שבת becomes first
        var nameHeader = Page.Locator("#test-fe-container-sort th", new PageLocatorOptions { HasTextString = "שם" });
        await Assertions.Expect(nameHeader).ToBeVisibleAsync();
        await nameHeader.ClickAsync();

        var descRowText = await tableRows.First.TextContentAsync();
        Assert.Contains("הלכות_שבת", descRowText);

        // 3. Click again to toggle back to Ascending: אורח_חיים becomes first again
        await nameHeader.ClickAsync();
        var ascRowText = await tableRows.First.TextContentAsync();
        Assert.Contains("אורח_חיים", ascRowText);
    }

    [Fact]
    public async Task ProtectedFolder_TriggersPasswordPrompt_AndUnlocks()
    {
        await SetupAndNavigateKioskAsync(foldersJson: SampleFoldersTreeJson);

        await Page.EvaluateAsync(@"() => {
            const container = document.createElement('div');
            container.id = 'test-fe-container-pwd';
            document.body.appendChild(container);

            window.__feInstance = window.FileExplorerComponent.mount(container, {
                mode: 'both'
            });
        }");

        var secretRow = Page.Locator("#test-fe-container-pwd tr.folder-row", new PageLocatorOptions { HasTextString = "סודי" });
        await Assertions.Expect(secretRow).ToBeVisibleAsync();

        // Single click on secret folder row
        await secretRow.Locator("td").Nth(1).ClickAsync();

        // Built-in password dialog should appear
        var pwdDialog = Page.Locator("#test-fe-container-pwd .fe-pwd-dialog");
        await Assertions.Expect(pwdDialog).ToBeVisibleAsync();

        // Enter password "1234"
        var pwdInput = Page.Locator("#test-fe-container-pwd #fe-pwd-input");
        await pwdInput.FillAsync("1234");

        // Submit
        var submitBtn = Page.Locator("#test-fe-container-pwd #fe-pwd-submit");
        await submitBtn.ClickAsync();

        // Dialog should close and protected file should now be visible!
        await Assertions.Expect(pwdDialog).Not.ToBeVisibleAsync();
        var secretFile = Page.Locator("#test-fe-container-pwd tr.file-row", new PageLocatorOptions { HasTextString = "שיעור_נעול" });
        await Assertions.Expect(secretFile).ToBeVisibleAsync();
    }
}
