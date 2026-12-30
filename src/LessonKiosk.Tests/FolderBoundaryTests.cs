using LessonKiosk.Core.Models;
using LessonKiosk.Core.Services;

namespace LessonKiosk.Tests;

public class FolderBoundaryTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _lessonsDir;
    private readonly string _usbRootDir;
    private readonly string _usbManagedDir;
    private readonly FolderPasswordService _passwordService;
    private readonly FolderTreeService _treeService;
    private readonly FileCopyService _copyService;

    public FolderBoundaryTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "LessonKiosk_BoundaryTests_" + Guid.NewGuid().ToString("N"));
        _lessonsDir = Path.Combine(_tempDir, "lessons");
        _usbRootDir = Path.Combine(_tempDir, "usb_drive");
        _usbManagedDir = Path.Combine(_usbRootDir, "שיעורים שהועתקו");

        Directory.CreateDirectory(_lessonsDir);
        Directory.CreateDirectory(_usbRootDir);
        Directory.CreateDirectory(_usbManagedDir);

        string pwdFile = Path.Combine(_tempDir, "passwords.json");
        _passwordService = new FolderPasswordService(pwdFile, _lessonsDir);
        _treeService = new FolderTreeService(_passwordService, _lessonsDir);

        var freeSpaceCalc = new FreeSpaceCalculator();
        var lockRegistry = new DestinationLockRegistry();
        var dupService = new DuplicateDetectionService();
        var recoveryService = new CopyRecoveryService();

        _copyService = new FileCopyService(freeSpaceCalc, lockRegistry, dupService, _passwordService, recoveryService, _lessonsDir);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, recursive: true);
            }
        }
        catch
        {
            // התעלמות
        }
    }

    [Fact]
    public async Task ResolveDestinationFolderAsync_CreatesAndReturnsManagedPath()
    {
        string resolved = await _copyService.ResolveDestinationFolderAsync(_usbRootDir);

        Assert.True(Directory.Exists(resolved));
        Assert.Equal(Path.GetFullPath(_usbManagedDir), Path.GetFullPath(resolved));
    }

    [Fact]
    public async Task CreateFolder_AsKioskUser_InsideManagedUsb_Succeeds()
    {
        await _treeService.CreateFolderAsync(
            parentPath: _usbManagedDir,
            folderName: "תשפו",
            isAdmin: false,
            allowedUsbRoot: _usbManagedDir);

        string created = Path.Combine(_usbManagedDir, "תשפו");
        Assert.True(Directory.Exists(created));
    }

    [Fact]
    public async Task CreateFolder_AsKioskUser_OutsideManagedUsb_ThrowsUnauthorized()
    {
        // ניסיון יצירה בשורש ה-USB מחוץ לתיקיית השיעורים שהועתקו
        await Assert.ThrowsAsync<UnauthorizedAccessException>(async () =>
        {
            await _treeService.CreateFolderAsync(
                parentPath: _usbRootDir,
                folderName: "פריצה",
                isAdmin: false,
                allowedUsbRoot: _usbManagedDir);
        });

        // ניסיון יצירה עם Path Traversal
        await Assert.ThrowsAsync<UnauthorizedAccessException>(async () =>
        {
            await _treeService.CreateFolderAsync(
                parentPath: Path.Combine(_usbManagedDir, ".."),
                folderName: "פריצה",
                isAdmin: false,
                allowedUsbRoot: _usbManagedDir);
        });
    }

    [Fact]
    public async Task Rename_AsKioskUser_InsideUsb_Succeeds_And_RootCannotBeRenamed()
    {
        string subDir = Path.Combine(_usbManagedDir, "ישן");
        Directory.CreateDirectory(subDir);

        await _treeService.RenameEntryAsync(
            targetPath: subDir,
            newName: "חדש",
            isAdmin: false,
            allowedUsbRoot: _usbManagedDir);

        Assert.False(Directory.Exists(subDir));
        Assert.True(Directory.Exists(Path.Combine(_usbManagedDir, "חדש")));

        // ניסיון שינוי שם של תיקיית היעד הראשית עצמה
        await Assert.ThrowsAsync<UnauthorizedAccessException>(async () =>
        {
            await _treeService.RenameEntryAsync(
                targetPath: _usbManagedDir,
                newName: "שם_אחר",
                isAdmin: false,
                allowedUsbRoot: _usbManagedDir);
        });
    }

    [Fact]
    public async Task Delete_AsKioskUser_InsideUsb_Succeeds_And_RootCannotBeDeleted()
    {
        string fileToDelete = Path.Combine(_usbManagedDir, "lesson.mp3");
        await File.WriteAllTextAsync(fileToDelete, "dummy");

        await _treeService.DeleteEntryAsync(
            targetPath: fileToDelete,
            isAdmin: false,
            allowedUsbRoot: _usbManagedDir);

        Assert.False(File.Exists(fileToDelete));

        // ניסיון מחיקת התיקייה הראשית עצמה
        await Assert.ThrowsAsync<UnauthorizedAccessException>(async () =>
        {
            await _treeService.DeleteEntryAsync(
                targetPath: _usbManagedDir,
                isAdmin: false,
                allowedUsbRoot: _usbManagedDir);
        });
    }

    [Fact]
    public async Task Admin_CanManageLessons_ButCannotEscapeLessonsRoot()
    {
        await _treeService.CreateFolderAsync(
            parentPath: _lessonsDir,
            folderName: "שיעורי_מוסר",
            isAdmin: true);

        string created = Path.Combine(_lessonsDir, "שיעורי_מוסר");
        Assert.True(Directory.Exists(created));

        // ניסיון מנהל לפרוץ מעל ספריית השיעורים
        await Assert.ThrowsAsync<UnauthorizedAccessException>(async () =>
        {
            await _treeService.CreateFolderAsync(
                parentPath: Path.Combine(_lessonsDir, ".."),
                folderName: "מחוץ_למערכת",
                isAdmin: true);
        });
    }

    [Fact]
    public async Task ValidatePathBoundary_SisterPrefixPath_ThrowsUnauthorized_ForAdminAndKiosk()
    {
        // 1. ניסיון מנהל לבצע פעולות בתיקייה החולקת קידומת מחרוזתית עם ספריית השיעורים (למשל lessons_evil)
        string sisterLessonsDir = _lessonsDir + "_evil";
        await Assert.ThrowsAsync<UnauthorizedAccessException>(async () =>
        {
            await _treeService.CreateFolderAsync(
                parentPath: sisterLessonsDir,
                folderName: "sub",
                isAdmin: true);
        });

        await Assert.ThrowsAsync<UnauthorizedAccessException>(async () =>
        {
            await _treeService.RenameEntryAsync(
                targetPath: sisterLessonsDir,
                newName: "renamed",
                isAdmin: true);
        });

        await Assert.ThrowsAsync<UnauthorizedAccessException>(async () =>
        {
            await _treeService.DeleteEntryAsync(
                targetPath: sisterLessonsDir,
                isAdmin: true);
        });

        // 2. ניסיון משתמש קיוסק לבצע פעולות בתיקייה החולקת קידומת מחרוזתית עם יעד ה-USB (למשל שיעורים שהועתקו_זדוני)
        string sisterUsbDir = _usbManagedDir + "_evil";
        await Assert.ThrowsAsync<UnauthorizedAccessException>(async () =>
        {
            await _treeService.CreateFolderAsync(
                parentPath: sisterUsbDir,
                folderName: "sub",
                isAdmin: false,
                allowedUsbRoot: _usbManagedDir);
        });

        await Assert.ThrowsAsync<UnauthorizedAccessException>(async () =>
        {
            await _treeService.RenameEntryAsync(
                targetPath: sisterUsbDir,
                newName: "renamed",
                isAdmin: false,
                allowedUsbRoot: _usbManagedDir);
        });

        await Assert.ThrowsAsync<UnauthorizedAccessException>(async () =>
        {
            await _treeService.DeleteEntryAsync(
                targetPath: sisterUsbDir,
                isAdmin: false,
                allowedUsbRoot: _usbManagedDir);
        });
    }

    [Fact]
    public async Task SearchAsync_FindsMatchingFiles_AndSkipsProtectedFolders()
    {
        // קובץ ציבורי
        string publicFolder = Path.Combine(_lessonsDir, "public");
        Directory.CreateDirectory(publicFolder);
        await File.WriteAllTextAsync(Path.Combine(publicFolder, "pesachim_01.mp3"), "audio");

        // קובץ בתיקייה מוגנת
        string secretFolder = Path.Combine(_lessonsDir, "secret");
        Directory.CreateDirectory(secretFolder);
        await File.WriteAllTextAsync(Path.Combine(secretFolder, "pesachim_secret.mp3"), "secret audio");
        await _passwordService.SetFolderPasswordAsync("secret", "1234");

        var results = await _treeService.SearchAsync("pesachim");

        // רק הקובץ הציבורי צריך להימצא
        Assert.Single(results);
        Assert.Equal("pesachim_01.mp3", results[0].FileName);
    }

    [Fact]
    public async Task SearchAsync_WithLessThan4Characters_ReturnsEmpty()
    {
        string publicFolder = Path.Combine(_lessonsDir, "public");
        Directory.CreateDirectory(publicFolder);
        await File.WriteAllTextAsync(Path.Combine(publicFolder, "pesachim_01.mp3"), "audio");

        // שאילתה עם 3 אותיות בלבד
        var resultsShort = await _treeService.SearchAllAsync("pes");
        Assert.Empty(resultsShort.Files);
        Assert.Empty(resultsShort.Folders);

        // שאילתה עם 4 אותיות
        var resultsValid = await _treeService.SearchAllAsync("pesa");
        Assert.Single(resultsValid.Files);
    }

    [Fact]
    public async Task SearchAsync_UsesInMemoryCache_AndInvalidatesOnCacheInvalidate()
    {
        string publicFolder = Path.Combine(_lessonsDir, "gemara");
        Directory.CreateDirectory(publicFolder);
        await File.WriteAllTextAsync(Path.Combine(publicFolder, "shabbat_01.mp3"), "audio");

        // קריאה ראשונה - בונה את המטמון
        var results1 = await _treeService.SearchAllAsync("shabbat");
        Assert.Single(results1.Files);

        // הוספת קובץ נוסף ישירות במערכת הקבצים ללא עדכון המטמון
        await File.WriteAllTextAsync(Path.Combine(publicFolder, "shabbat_02.mp3"), "audio");

        // קריאה שנייה - מחזירה תוצאה מהמטמון הקיים (עדיין רק 1)
        var resultsCached = await _treeService.SearchAllAsync("shabbat");
        Assert.Single(resultsCached.Files);

        // איפוס יזום של המטמון
        _treeService.InvalidateSearchCache();

        // קריאה שלישית לאחר איפוס - מוצאת את שני הקבצים
        var resultsRefreshed = await _treeService.SearchAllAsync("shabbat");
        Assert.Equal(2, resultsRefreshed.Files.Count);
    }

    [Fact]
    public async Task SearchAsync_InvalidatesCache_OnCreateFolder()
    {
        string publicFolder = Path.Combine(_lessonsDir, "halacha");
        Directory.CreateDirectory(publicFolder);

        // קריאה ראשונה - בונה מטמון
        var results1 = await _treeService.SearchAllAsync("kashrut");
        Assert.Empty(results1.Folders);

        // יצירת תיקייה דרך שירות העץ
        await _treeService.CreateFolderAsync("halacha", "kashrut", isAdmin: true);

        // קריאה חוזרת - המטמון אופס אוטומטית בעקבות CreateFolderAsync ולכן התיקייה נמצאת
        var results2 = await _treeService.SearchAllAsync("kashrut");
        Assert.Single(results2.Folders);
        Assert.Equal("kashrut", results2.Folders[0].Name);
    }
}
