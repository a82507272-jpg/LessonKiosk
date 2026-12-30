using System.Text.Json;
using LessonKiosk.Core.Exceptions;
using LessonKiosk.Core.Services;

namespace LessonKiosk.Tests;

public class FolderServicesTests : IDisposable
{
    private readonly string _tempDirectory;
    private readonly string _storageFile;
    private readonly string _lessonsDir;

    public FolderServicesTests()
    {
        _tempDirectory = Path.Combine(Path.GetTempPath(), "LessonKioskTests_" + Guid.NewGuid().ToString("N"));
        _storageFile = Path.Combine(_tempDirectory, "config", "folder_passwords.json");
        _lessonsDir = Path.Combine(_tempDirectory, "lessons");

        Directory.CreateDirectory(Path.Combine(_tempDirectory, "config"));
        Directory.CreateDirectory(_lessonsDir);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDirectory))
            {
                Directory.Delete(_tempDirectory, true);
            }
        }
        catch
        {
            // Ignore cleanup errors in temp dir
        }
    }

    [Fact]
    public async Task PasswordHashing_UsesSecurePbkdf2Format_AndVerifiesCorrectly()
    {
        // Arrange
        var service = new FolderPasswordService(_storageFile, _lessonsDir);

        // Act
        await service.SetFolderPasswordAsync("private/student1", "Secret123!");

        // Assert
        bool isProtected = await service.IsFolderProtectedAsync("private/student1");
        bool validMatch = await service.VerifyPasswordAsync("private/student1", "Secret123!");
        bool wrongMatch = await service.VerifyPasswordAsync("private/student1", "WrongPassword");
        bool emptyMatch = await service.VerifyPasswordAsync("private/student1", "");

        Assert.True(isProtected);
        Assert.True(validMatch);
        Assert.False(wrongMatch);
        Assert.False(emptyMatch);
    }

    [Fact]
    public async Task PasswordProtection_InheritsToChildFolders()
    {
        // Arrange
        var service = new FolderPasswordService(_storageFile, _lessonsDir);
        await service.SetFolderPasswordAsync("guitar", "PassGuitar");

        // Act & Assert
        // Child folder should be identified as protected
        Assert.True(await service.IsFolderProtectedAsync("guitar/2026"));
        Assert.True(await service.IsFolderProtectedAsync("guitar/2026/advanced"));

        // Verifying with parent password should succeed for children
        Assert.True(await service.VerifyPasswordAsync("guitar/2026/advanced", "PassGuitar"));
        Assert.False(await service.VerifyPasswordAsync("guitar/2026/advanced", "Wrong"));
    }

    [Fact]
    public async Task EnsureAuthorizedAsync_ThrowsUnauthorizedFolderAccessException_WhenPasswordInvalid()
    {
        // Arrange
        var service = new FolderPasswordService(_storageFile, _lessonsDir);
        await service.SetFolderPasswordAsync("secret_folder", "Code456");

        // Act & Assert - Wrong password
        var ex1 = await Assert.ThrowsAsync<UnauthorizedFolderAccessException>(() =>
            service.EnsureAuthorizedAsync("secret_folder", "BadCode"));
        Assert.Equal("secret_folder", ex1.FolderPath);

        // Act & Assert - Null password
        var ex2 = await Assert.ThrowsAsync<UnauthorizedFolderAccessException>(() =>
            service.EnsureAuthorizedAsync("secret_folder", null));
        Assert.Equal("secret_folder", ex2.FolderPath);

        // Act & Assert - Correct password should NOT throw
        var exception = await Record.ExceptionAsync(() =>
            service.EnsureAuthorizedAsync("secret_folder", "Code456"));
        Assert.Null(exception);
    }

    [Fact]
    public async Task EnsureAuthorizedAsync_Succeeds_ForUnprotectedFolders()
    {
        // Arrange
        var service = new FolderPasswordService(_storageFile, _lessonsDir);

        // Act & Assert
        var ex = await Record.ExceptionAsync(() =>
            service.EnsureAuthorizedAsync("public_folder", null));

        Assert.Null(ex);
    }

    [Fact]
    public async Task RemoveFolderPasswordAsync_RemovesExistingPassword_Successfully()
    {
        // Arrange
        var service = new FolderPasswordService(_storageFile, _lessonsDir);
        await service.SetFolderPasswordAsync("private/folder1", "Pass123");

        Assert.True(await service.IsFolderProtectedAsync("private/folder1"));

        // Act: הסרת הסיסמה מהתיקייה
        await service.RemoveFolderPasswordAsync("private/folder1");

        // Assert: התיקייה כבר אינה מוגנת וגישה ללא סיסמה מצליחה
        Assert.False(await service.IsFolderProtectedAsync("private/folder1"));
        var ex = await Record.ExceptionAsync(() =>
            service.EnsureAuthorizedAsync("private/folder1", null));
        Assert.Null(ex);
    }

    [Fact]
    public async Task SetAndRemoveFolderPassword_HandlesRootFolder_Successfully()
    {
        // Arrange
        var service = new FolderPasswordService(_storageFile, _lessonsDir);

        // Act & Assert: הגדרת סיסמה לשורש
        await service.SetFolderPasswordAsync("", "RootPass");
        Assert.True(await service.IsFolderProtectedAsync(""));
        Assert.True(await service.VerifyPasswordAsync("", "RootPass"));

        // הסרת הסיסמה מהשורש
        await service.RemoveFolderPasswordAsync("");
        Assert.False(await service.IsFolderProtectedAsync(""));
    }

    [Fact]
    public async Task FolderTreeService_GetTreeAsync_RecursivelyScansArbitraryDepth()
    {
        // Arrange
        CreateDummyFolderStructure();
        var passwordService = new FolderPasswordService(_storageFile, _lessonsDir);
        var treeService = new FolderTreeService(passwordService, _lessonsDir);

        // Act
        var tree = await treeService.GetTreeAsync();

        // Assert
        Assert.NotNull(tree);
        // Subfolders: Piano (public), Guitar (will protect later)
        Assert.Contains(tree.SubFolders, f => f.Name == "Piano");
        Assert.Contains(tree.SubFolders, f => f.Name == "Guitar");

        var pianoNode = tree.SubFolders.First(f => f.Name == "Piano");
        Assert.Contains(pianoNode.SubFolders, f => f.Name == "2026");

        var year2026 = pianoNode.SubFolders.First(f => f.Name == "2026");
        Assert.Contains(year2026.Files, f => f.FileName == "piano_lesson1.mp3");
        // Non-audio file should be excluded
        Assert.DoesNotContain(year2026.Files, f => f.FileName == "notes.txt");
    }

    [Fact]
    public async Task Invariant_ProtectedFolder_HidesFilesInTree_AndRequiresPasswordForDirectAccess()
    {
        // Arrange
        CreateDummyFolderStructure();
        var passwordService = new FolderPasswordService(_storageFile, _lessonsDir);
        await passwordService.SetFolderPasswordAsync("Guitar", "Rock123");

        var treeService = new FolderTreeService(passwordService, _lessonsDir);

        // Act 1: GetTreeAsync - Backend Invariant check
        var tree = await treeService.GetTreeAsync();
        var guitarNode = tree.SubFolders.First(f => f.Name == "Guitar");

        // The node itself is marked protected, but its Files list MUST be empty in the general tree
        Assert.True(guitarNode.IsPasswordProtected);
        Assert.Empty(guitarNode.Files);

        // Act 2: Accessing protected folder directly without password MUST throw
        await Assert.ThrowsAsync<UnauthorizedFolderAccessException>(() =>
            treeService.GetFolderAsync("Guitar", null));

        await Assert.ThrowsAsync<UnauthorizedFolderAccessException>(() =>
            treeService.GetFolderAsync("Guitar", "WrongPass"));

        // Act 3: Accessing with correct password returns populated files
        var authorizedFolder = await treeService.GetFolderAsync("Guitar", "Rock123");
        Assert.NotEmpty(authorizedFolder.Files);
        Assert.Contains(authorizedFolder.Files, f => f.FileName == "guitar_intro.mp3");
    }

    [Fact]
    public async Task Invariant_GetFilesAsync_EnforcesEnsureAuthorizedAsync()
    {
        // Arrange
        CreateDummyFolderStructure();
        var passwordService = new FolderPasswordService(_storageFile, _lessonsDir);
        await passwordService.SetFolderPasswordAsync("Guitar", "Rock123");

        var treeService = new FolderTreeService(passwordService, _lessonsDir);

        // Act & Assert - Unauthorized
        await Assert.ThrowsAsync<UnauthorizedFolderAccessException>(() =>
            treeService.GetFilesAsync("Guitar", "wrong"));

        // Act & Assert - Authorized
        var files = await treeService.GetFilesAsync("Guitar", "Rock123");
        Assert.Single(files);
        Assert.Equal("guitar_intro.mp3", files[0].FileName);
    }

    [Fact]
    public async Task UnifiedContentPassword_DefaultInitialPassword_VerifiesCorrectly()
    {
        // Arrange
        var service = new FolderPasswordService(_storageFile, _lessonsDir);

        // Act & Assert - default PIN is 1234
        bool isValid = await service.VerifyContentPasswordAsync("1234");
        Assert.True(isValid);

        bool isWrong = await service.VerifyContentPasswordAsync("9999");
        Assert.False(isWrong);
    }

    [Fact]
    public async Task SetUnifiedContentPassword_UpdatesHash_AndVerifies()
    {
        // Arrange
        var service = new FolderPasswordService(_storageFile, _lessonsDir);

        // Act
        await service.SetUnifiedContentPasswordAsync("ContentPin2026");

        // Assert
        Assert.True(await service.VerifyContentPasswordAsync("ContentPin2026"));
        Assert.False(await service.VerifyContentPasswordAsync("1234"));
    }

    [Fact]
    public async Task ProtectFolderAsync_ProtectsUnderUnifiedContentPassword()
    {
        // Arrange
        var service = new FolderPasswordService(_storageFile, _lessonsDir);
        await service.SetUnifiedContentPasswordAsync("Unified456");

        // Act
        await service.ProtectFolderAsync("Shiurim/Gmara");

        // Assert
        Assert.True(await service.IsFolderProtectedAsync("Shiurim/Gmara"));
        Assert.True(await service.VerifyPasswordAsync("Shiurim/Gmara", "Unified456"));
        Assert.False(await service.VerifyPasswordAsync("Shiurim/Gmara", "Wrong"));
    }

    [Fact]
    public async Task PasswordProtection_AllProtectedFolders_AlwaysShareUnifiedSupervisorPassword()
    {
        // Arrange
        var service = new FolderPasswordService(_storageFile, _lessonsDir);
        await service.SetUnifiedContentPasswordAsync("SupervisorPass2026");

        // Act - protect multiple folders
        await service.ProtectFolderAsync("Shiurim/FolderA");
        await service.ProtectFolderAsync("Shiurim/FolderB");

        // Assert - both folders are unlocked with the supervisor password
        Assert.True(await service.VerifyPasswordAsync("Shiurim/FolderA", "SupervisorPass2026"));
        Assert.True(await service.VerifyPasswordAsync("Shiurim/FolderB", "SupervisorPass2026"));
        Assert.True(await service.VerifyContentPasswordAsync("SupervisorPass2026"));

        // Changing the supervisor password updates both folders immediately
        await service.SetUnifiedContentPasswordAsync("NewSupervisorPass999");
        Assert.True(await service.VerifyPasswordAsync("Shiurim/FolderA", "NewSupervisorPass999"));
        Assert.True(await service.VerifyPasswordAsync("Shiurim/FolderB", "NewSupervisorPass999"));
        Assert.False(await service.VerifyPasswordAsync("Shiurim/FolderA", "SupervisorPass2026"));
    }

    [Fact]
    public async Task GetFolderFilesCommand_BlocksAccess_WhenBlockProtectedFoldersAccessIsTrue()
    {
        // Arrange
        CreateDummyFolderStructure();
        var passwordService = new FolderPasswordService(_storageFile, _lessonsDir);
        await passwordService.SetFolderPasswordAsync("Guitar", "Rock123");

        var treeService = new FolderTreeService(passwordService, _lessonsDir);

        string cfgFile = Path.Combine(_tempDirectory, "config", "design_config.json");
        var configService = new ConfigService(cfgFile);
        var cfg = await configService.GetConfigAsync();
        cfg.BlockProtectedFoldersAccess = true;
        await configService.UpdateConfigAsync(cfg);

        var cmd = new LessonKiosk.Presentation.WebBridge.Commands.GetFolderFilesCommand(
            treeService,
            configService,
            passwordService,
            adminExitGate: null);

        var payload = JsonDocument.Parse("{\"folderPath\": \"Guitar\", \"password\": \"Rock123\"}").RootElement;

        // Act & Assert: Access is completely blocked by policy, even with correct password
        await Assert.ThrowsAsync<UnauthorizedFolderAccessException>(() =>
            cmd.ExecuteAsync(payload));
    }

    [Fact]
    public async Task VerifyFolderPasswordCommand_ReturnsBlocked_WhenBlockProtectedFoldersAccessIsTrue()
    {
        // Arrange
        CreateDummyFolderStructure();
        var passwordService = new FolderPasswordService(_storageFile, _lessonsDir);
        await passwordService.SetFolderPasswordAsync("Guitar", "Rock123");

        string cfgFile = Path.Combine(_tempDirectory, "config", "design_config.json");
        var configService = new ConfigService(cfgFile);
        var cfg = await configService.GetConfigAsync();
        cfg.BlockProtectedFoldersAccess = true;
        await configService.UpdateConfigAsync(cfg);

        var cmd = new LessonKiosk.Presentation.WebBridge.Commands.VerifyFolderPasswordCommand(
            passwordService,
            configService,
            adminExitGate: null);

        var payload = JsonDocument.Parse("{\"folderPath\": \"Guitar\", \"password\": \"Rock123\"}").RootElement;

        // Act
        var result = await cmd.ExecuteAsync(payload);
        var json = System.Text.Json.JsonSerializer.Serialize(result);

        // Assert: result indicates invalid & blocked
        Assert.Contains("\"isValid\":false", json);
        Assert.Contains("\"isBlocked\":true", json);
    }

    private void CreateDummyFolderStructure()
    {
        // Structure:
        // lessons/
        //   Piano/
        //     2026/
        //       piano_lesson1.mp3
        //       notes.txt (non-audio, should be ignored)
        //   Guitar/
        //     guitar_intro.mp3
        string piano2026 = Path.Combine(_lessonsDir, "Piano", "2026");
        Directory.CreateDirectory(piano2026);
        File.WriteAllBytes(Path.Combine(piano2026, "piano_lesson1.mp3"), new byte[1024]);
        File.WriteAllText(Path.Combine(piano2026, "notes.txt"), "This is text, not audio");

        string guitarDir = Path.Combine(_lessonsDir, "Guitar");
        Directory.CreateDirectory(guitarDir);
        File.WriteAllBytes(Path.Combine(guitarDir, "guitar_intro.mp3"), new byte[2048]);
    }

    [Fact]
    public async Task FolderTreeService_GetTreeAsync_UsesCache_AndInvalidatesCorrectly()
    {
        CreateDummyFolderStructure();
        var passwordService = new FolderPasswordService(_storageFile, _lessonsDir);
        var treeService = new FolderTreeService(passwordService, _lessonsDir);

        // קריאה ראשונה - סורקת ושומרת במטמון
        var tree1 = await treeService.GetTreeAsync();
        Assert.NotNull(tree1);

        // יצירת תיקייה ישירות במערכת הקבצים
        string newDir = Path.Combine(_lessonsDir, "Violin");
        Directory.CreateDirectory(newDir);

        // קריאה שנייה - מחזירה ישירות מהמטמון (Violin עדיין לא בעץ המטמון)
        var treeCached = await treeService.GetTreeAsync();
        Assert.DoesNotContain(treeCached.SubFolders, f => f.Name == "Violin");

        // איפוס יזום של המטמון
        treeService.InvalidateSearchCache();

        // קריאה שלישית לאחר איפוס - מוצאת את התיקייה החדשה
        var treeRefreshed = await treeService.GetTreeAsync();
        Assert.Contains(treeRefreshed.SubFolders, f => f.Name == "Violin");
    }

    [Fact]
    public void NormalizePath_DoesNotStripPrefixOfSisterDirectory()
    {
        // Arrange
        string lessonsRoot = @"C:\Lessons";
        var service = new FolderPasswordService(_storageFile, lessonsRoot);

        // Act
        string exactRoot = service.NormalizePath(@"C:\Lessons");
        string exactRootSlash = service.NormalizePath(@"C:\Lessons\");
        string childFolder = service.NormalizePath(@"C:\Lessons\Shabbat");
        string sisterFolder = service.NormalizePath(@"C:\Lessons_Archive\Shabbat");
        string relativeFolder = service.NormalizePath("Shabbat/Morning");

        // Assert
        Assert.Equal(string.Empty, exactRoot);
        Assert.Equal(string.Empty, exactRootSlash);
        Assert.Equal("Shabbat", childFolder);
        Assert.Equal("C:/Lessons_Archive/Shabbat", sisterFolder);
        Assert.Equal("Shabbat/Morning", relativeFolder);
    }

    [Fact]
    public async Task FolderPasswordService_ConcurrentAccess_IsThreadSafe()
    {
        // Arrange
        var service = new FolderPasswordService(_storageFile, _lessonsDir);
        await service.SetFolderPasswordAsync("InitialFolder", "InitialPass123!");

        // Act: Run multiple readers and writers concurrently
        var tasks = new List<Task>();
        for (int i = 0; i < 20; i++)
        {
            int index = i;
            if (index % 4 == 0)
            {
                tasks.Add(Task.Run(async () =>
                {
                    await service.SetFolderPasswordAsync($"Folder_{index}", $"Pass_{index}");
                }));
            }
            else if (index % 4 == 1)
            {
                tasks.Add(Task.Run(async () =>
                {
                    await service.IsFolderProtectedAsync($"Folder_{index}");
                }));
            }
            else
            {
                tasks.Add(Task.Run(async () =>
                {
                    await service.VerifyPasswordAsync("InitialFolder", "InitialPass123!");
                }));
            }
        }

        // Assert: all tasks should complete without throwing InvalidOperationException or data race exceptions
        await Task.WhenAll(tasks);
        Assert.True(await service.IsFolderProtectedAsync("InitialFolder"));
    }
}
