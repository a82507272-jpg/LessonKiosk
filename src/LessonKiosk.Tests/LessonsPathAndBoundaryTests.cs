using System.Text.Json;
using LessonKiosk.Core.Models;
using LessonKiosk.Core.Services;
using LessonKiosk.Presentation.WebBridge.Commands;

namespace LessonKiosk.Tests;

public class LessonsPathAndBoundaryTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _lessonsDirA;
    private readonly string _lessonsDirB;
    private readonly string _outsideDir;
    private readonly string _configFile;
    private readonly string _passwordsFile;

    public LessonsPathAndBoundaryTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "LessonKiosk_LessonsPathTests_" + Guid.NewGuid().ToString("N"));
        _lessonsDirA = Path.Combine(_tempDir, "lessonsA");
        _lessonsDirB = Path.Combine(_tempDir, "lessonsB");
        _outsideDir = Path.Combine(_tempDir, "outside_private");
        _configFile = Path.Combine(_tempDir, "config.json");
        _passwordsFile = Path.Combine(_tempDir, "folder_passwords.json");

        Directory.CreateDirectory(_lessonsDirA);
        Directory.CreateDirectory(_lessonsDirB);
        Directory.CreateDirectory(_outsideDir);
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
    public async Task LessonsPathProvider_DynamicallySwitchesRoot_AndPersistsConfig()
    {
        var configService = new ConfigService(_configFile);
        var passwordService = new FolderPasswordService(_passwordsFile, _lessonsDirA);
        var provider = new LessonsPathProvider(configService, passwordService, _lessonsDirA);

        Assert.Equal(Path.GetFullPath(_lessonsDirA), Path.GetFullPath(provider.CurrentLessonsRoot));

        bool eventFired = false;
        string? eventNewPath = null;
        provider.LessonsRootChanged += path =>
        {
            eventFired = true;
            eventNewPath = path;
        };

        var result = await provider.UpdateLessonsRootAsync(_lessonsDirB);

        Assert.True(result.Success);
        Assert.Equal(Path.GetFullPath(_lessonsDirB), Path.GetFullPath(provider.CurrentLessonsRoot));
        Assert.True(eventFired);
        Assert.Equal(Path.GetFullPath(_lessonsDirB), Path.GetFullPath(eventNewPath!));

        // בדיקה שהתצורה נשמרה בקובץ
        var savedConfig = await configService.GetConfigAsync();
        Assert.Equal(Path.GetFullPath(_lessonsDirB), Path.GetFullPath(savedConfig.LessonsRootPath));
    }

    [Fact]
    public async Task FolderPasswordService_UpdateLessonsRoot_RemapsAndCleansIrrelevantFolders()
    {
        // מבנה ב-lessonsDirA:
        // lessonsA/Torah/Secret (מוגן)
        // lessonsA/Irrelevant/Private (מוגן - לא קיים ב-lessonsDirB)
        string torahA = Path.Combine(_lessonsDirA, "Torah");
        string secretA = Path.Combine(torahA, "Secret");
        string irrelevantA = Path.Combine(_lessonsDirA, "Irrelevant");
        string privateA = Path.Combine(irrelevantA, "Private");

        Directory.CreateDirectory(secretA);
        Directory.CreateDirectory(privateA);

        var passwordService = new FolderPasswordService(_passwordsFile, _lessonsDirA);
        await passwordService.SetFolderPasswordAsync("Torah/Secret", "1234");
        await passwordService.SetFolderPasswordAsync("Irrelevant/Private", "5678");

        var initialList = await passwordService.GetProtectedFolderPathsAsync();
        Assert.Equal(2, initialList.Count);

        // העברת השורש ישירות ל-Torah (צמצום נתיב)
        // עכשיו תיקיית Secret נמצאת ישירות תחת השורש החדש -> צריכה לעבור Remap ל-Secret
        // תיקיית Irrelevant/Private נמצאת מחוץ לשורש החדש ואינה קיימת בו -> צריכה להימחק
        var (preserved, remapped, removed) = await passwordService.UpdateLessonsRootAsync(_lessonsDirA, torahA);

        Assert.Equal(1, remapped);
        Assert.Equal(1, removed);

        var updatedList = await passwordService.GetProtectedFolderPathsAsync();
        Assert.Single(updatedList);
        Assert.Equal("Secret", updatedList[0]);

        // אימות שהסיסמה עדיין תקיפה עם הנתיב היחסי החדש
        bool isSecretProtected = await passwordService.IsFolderProtectedAsync("Secret");
        Assert.True(isSecretProtected);
        bool authOk = await passwordService.VerifyPasswordAsync("Secret", "1234");
        Assert.True(authOk);

        // אימות שהתיקייה שהוסרה איננה מוגנת עוד
        bool isPrivateProtected = await passwordService.IsFolderProtectedAsync("Irrelevant/Private");
        Assert.False(isPrivateProtected);
    }

    [Fact]
    public async Task FolderTreeService_AccessOutsideLessonsRoot_ThrowsUnauthorized()
    {
        var passwordService = new FolderPasswordService(_passwordsFile, _lessonsDirA);
        var provider = new SimpleLessonsPathProvider(_lessonsDirA);
        var treeService = new FolderTreeService(passwordService, provider);

        // יצירת קובץ מחוץ לספריית השיעורים
        string secretFileOutside = Path.Combine(_outsideDir, "passwords.txt");
        await File.WriteAllTextAsync(secretFileOutside, "top secret");

        // ניסיון Path Traversal לקבלת תיקייה מחוץ לשורש
        await Assert.ThrowsAsync<UnauthorizedAccessException>(async () =>
        {
            await treeService.GetFolderAsync("../outside_private");
        });

        // ניסיון Path Traversal לקבלת קבצים מחוץ לשורש
        await Assert.ThrowsAsync<UnauthorizedAccessException>(async () =>
        {
            await treeService.GetFilesAsync("../outside_private");
        });

        // ניסיון Path Traversal לקבלת קובץ בודד
        await Assert.ThrowsAsync<UnauthorizedAccessException>(async () =>
        {
            await treeService.GetFileAsync("../outside_private/passwords.txt");
        });
    }

    [Fact]
    public async Task FileCopyService_CopyingFromOutsideLessonsRoot_ThrowsUnauthorized()
    {
        var freeSpaceCalc = new FreeSpaceCalculator();
        var lockRegistry = new DestinationLockRegistry();
        var dupService = new DuplicateDetectionService();
        var recoveryService = new CopyRecoveryService();
        var passwordService = new FolderPasswordService(_passwordsFile, _lessonsDirA);
        var provider = new SimpleLessonsPathProvider(_lessonsDirA);

        var copyService = new FileCopyService(freeSpaceCalc, lockRegistry, dupService, passwordService, recoveryService, provider);

        string secretFileOutside = Path.Combine(_outsideDir, "secret_audio.mp3");
        await File.WriteAllTextAsync(secretFileOutside, "audio data");

        string usbTarget = Path.Combine(_tempDir, "usb_dest");
        Directory.CreateDirectory(usbTarget);

        // ניסיון העתקת קובץ מוחלט שמחוץ לספריית השיעורים המוגדרת
        var files = new List<(string SourcePath, string RelativeDestinationPath)>
        {
            (secretFileOutside, "secret_audio.mp3")
        };

        await Assert.ThrowsAsync<UnauthorizedAccessException>(async () =>
        {
            await copyService.StartCopyJobAsync(usbTarget, files);
        });

        // ניסיון העתקה עם Path Traversal יחסי
        var traversalFiles = new List<(string SourcePath, string RelativeDestinationPath)>
        {
            ("../outside_private/secret_audio.mp3", "secret_audio.mp3")
        };

        await Assert.ThrowsAsync<UnauthorizedAccessException>(async () =>
        {
            await copyService.StartCopyJobAsync(usbTarget, traversalFiles);
        });
    }

    [Fact]
    public async Task SetLessonsRootCommand_ExecutesAndReturnsDetailedResult()
    {
        var configService = new ConfigService(_configFile);
        var passwordService = new FolderPasswordService(_passwordsFile, _lessonsDirA);
        var provider = new LessonsPathProvider(configService, passwordService, _lessonsDirA);
        var command = new SetLessonsRootCommand(provider);

        var payload = JsonSerializer.Deserialize<JsonElement>($"{{\"newPath\": \"{_lessonsDirB.Replace("\\", "\\\\")}\"}}");

        var result = await command.ExecuteAsync(payload);
        Assert.NotNull(result);

        string json = JsonSerializer.Serialize(result);
        Assert.Contains("\"success\":true", json);
        Assert.Equal(Path.GetFullPath(_lessonsDirB), Path.GetFullPath(provider.CurrentLessonsRoot));
    }
}
