using System.IO;
using LessonKiosk.Core.Exceptions;
using LessonKiosk.Core.Services;
using Xunit;

namespace LessonKiosk.Tests;

public class PriEtzChaimServiceTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _rootDir;
    private readonly string _metaPath;
    private readonly PriEtzChaimService _service;

    public PriEtzChaimServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"pec_test_{Guid.NewGuid():N}");
        _rootDir = Path.Combine(_tempDir, "pri-etz-chaim");
        _metaPath = Path.Combine(_tempDir, "config", "pri_etz_chaim_meta.json");
        _service = new PriEtzChaimService(_rootDir, _metaPath);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDir))
                Directory.Delete(_tempDir, recursive: true);
        }
        catch { }
    }

    [Theory]
    [InlineData("יעקב לוי - 12345678", "012345678", "יעקב לוי")]
    [InlineData("\u200F012345678\u200E דוד כהן", "012345678", "דוד כהן")]
    [InlineData("משה - A1234567", "A1234567", "משה")]
    [InlineData("9876543", "9876543", "תלמיד")]
    [InlineData("שמואל טלפון 0501234567", null, "תלמיד")]
    public void ParseFolderName_HandlesIdsPassportsBidiAndPhones(string folderName, string? expectedId, string expectedName)
    {
        var (id, name) = PriEtzChaimService.ParseFolderName(folderName);
        Assert.Equal(expectedId, id);
        Assert.Equal(expectedName, name);
    }

    [Fact]
    public void ParseFolderName_UsesLuhnAsSilentTiebreaker()
    {
        // 20260101 fails Israeli Luhn; 123456782 passes Israeli Luhn.
        var (id, name) = PriEtzChaimService.ParseFolderName("20260101 ישראל 123456782");
        Assert.Equal("123456782", id);
        Assert.Equal("20260101 ישראל", name);
    }

    [Fact]
    public void LookupAndBrowse_BlocksDuplicateIdsAndPathTraversal()
    {
        Directory.CreateDirectory(Path.Combine(_rootDir, "דוד כהן 12345678"));
        Directory.CreateDirectory(Path.Combine(_rootDir, "דוד כהן (2) 012345678"));
        var dup = _service.LookupById("12345678");
        Assert.False(dup.Found);
        Assert.NotNull(dup.Error);

        string studentDir = Path.Combine(_rootDir, "ראובן 22334455");
        Directory.CreateDirectory(studentDir);
        File.WriteAllText(Path.Combine(studentDir, "שיעור.docx"), "ok");
        File.WriteAllText(Path.Combine(studentDir, "~$שיעור.docx"), "temp");
        File.WriteAllText(Path.Combine(studentDir, "note.txt"), "ignored");

        var browse = _service.Browse("22334455", "");
        Assert.Single(browse.Files);
        Assert.Equal("שיעור.docx", browse.Files[0].FileName);

        Assert.Throws<UnauthorizedFolderAccessException>(() => _service.Browse("22334455", "..\\דוד כהן 12345678"));
    }

    [Fact]
    public async Task PreviewAndImport_ReplacesAtomicallyAndRecordsAlerts()
    {
        Directory.CreateDirectory(Path.Combine(_rootDir, "ישן 11111111"));

        string src = Path.Combine(_tempDir, "usb_import");
        string validDir = Path.Combine(src, "אברהם 22222222");
        string emptyDir = Path.Combine(src, "יצחק 33333333");
        Directory.CreateDirectory(validDir);
        Directory.CreateDirectory(emptyDir);
        Directory.CreateDirectory(Path.Combine(src, "תיקייה ללא מזהה"));
        Directory.CreateDirectory(Path.Combine(src, "כפול א 44444444"));
        Directory.CreateDirectory(Path.Combine(src, "כפול ב 044444444"));
        File.WriteAllText(Path.Combine(validDir, "a.pdf"), "pdf");
        File.WriteAllText(Path.Combine(validDir, "~$temp.docx"), "skip");

        var preview = _service.PreviewImport(src);
        Assert.Equal(2, preview.ValidStudentCount);
        Assert.Equal(1, preview.TotalFileCount);
        Assert.Single(preview.MissingIdFolders);
        Assert.Single(preview.DuplicateIdGroups);
        Assert.Single(preview.EmptyFolders);

        var result = await _service.ImportFromFolderAsync(src);
        Assert.True(result.Success);
        Assert.NotNull(result.LastUpdatedUtc);
        Assert.False(_service.LookupById("11111111").Found);
        Assert.True(_service.LookupById("22222222").Found);
    }

    [Fact]
    public void RecoverIfNeeded_RestoresOldWhenLiveIsMissing()
    {
        string oldDir = _rootDir + ".old";
        Directory.CreateDirectory(Path.Combine(oldDir, "משוחזר 55555555"));
        Directory.CreateDirectory(_rootDir + ".staging");

        _service.RecoverIfNeeded();

        Assert.True(Directory.Exists(_rootDir));
        Assert.False(Directory.Exists(oldDir));
        Assert.False(Directory.Exists(_rootDir + ".staging"));
        Assert.True(_service.LookupById("55555555").Found);
    }

    [Fact]
    public async Task Browse_ReturnsCumulativeDocumentFolderSizes_AndClearsOnImport()
    {
        string studentDir = Path.Combine(_rootDir, "דוד כהן 12345678");
        string subDir = Path.Combine(studentDir, "מסכתות", "בבא קמא");
        Directory.CreateDirectory(subDir);
        File.WriteAllBytes(Path.Combine(studentDir, "מסכתות", "a.pdf"), new byte[120]);
        File.WriteAllBytes(Path.Combine(subDir, "b.docx"), new byte[300]);
        File.WriteAllBytes(Path.Combine(subDir, "ignore.txt"), new byte[999]);

        var res = _service.Browse("12345678");
        var folder = Assert.Single(res.Folders);
        Assert.Equal("מסכתות", folder.Name);
        Assert.Equal(420, folder.TotalSizeBytes);

        // Replace with new import containing smaller file in same folder name -> cache must clear
        string src = Path.Combine(_tempDir, "NewImport");
        string newSub = Path.Combine(src, "דוד כהן 12345678", "מסכתות");
        Directory.CreateDirectory(newSub);
        File.WriteAllBytes(Path.Combine(newSub, "c.pdf"), new byte[50]);

        var importRes = await _service.ImportFromFolderAsync(src);
        Assert.True(importRes.Success);

        var after = _service.Browse("12345678");
        var afterFolder = Assert.Single(after.Folders);
        Assert.Equal(50, afterFolder.TotalSizeBytes);
    }

    [Fact]
    public async Task ImportFromFolderAsync_EmitsProgressForCopyingAndDeletingPhases()
    {
        // Seed old live repository files
        string oldDir = Path.Combine(_rootDir, "ישן 11111111");
        Directory.CreateDirectory(oldDir);
        File.WriteAllBytes(Path.Combine(oldDir, "old1.pdf"), new byte[100]);
        File.WriteAllBytes(Path.Combine(oldDir, "old2.docx"), new byte[150]);

        // Prepare new import source
        string src = Path.Combine(_tempDir, "ProgressImport");
        string newDir = Path.Combine(src, "חדש 22222222");
        Directory.CreateDirectory(newDir);
        File.WriteAllBytes(Path.Combine(newDir, "new1.pdf"), new byte[200]);

        var events = new List<PriEtzChaimImportProgress>();
        _service.ImportProgressChanged += (_, p) => events.Add(p);

        var result = await _service.ImportFromFolderAsync(src);
        Assert.True(result.Success);

        Assert.Contains(events, e => e.Phase == "copying" && e.TotalFiles == 1);
        Assert.Contains(events, e => e.Phase == "deleting" && e.TotalFiles == 2);
        Assert.Equal("completed", events.Last().Phase);
        Assert.Equal(100, events.Last().Percent);
    }
}
