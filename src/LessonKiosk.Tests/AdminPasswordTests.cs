using LessonKiosk.Core.Services;
using LessonKiosk.Enforcement;

namespace LessonKiosk.Tests;

public class AdminPasswordTests : IDisposable
{
    private readonly string _testRoot;
    private readonly string _hashFile;

    public AdminPasswordTests()
    {
        _testRoot = Path.Combine(Path.GetTempPath(), "LessonKioskAdminPwdTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_testRoot);
        _hashFile = Path.Combine(_testRoot, "admin_hash.json");
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_testRoot))
            {
                Directory.Delete(_testRoot, recursive: true);
            }
        }
        catch
        {
            // Ignore cleanup
        }
    }

    [Fact]
    public async Task AdminPasswordService_InitializesWithDefaultPassword_AndVerifiesCorrectly()
    {
        // Arrange
        var service = new AdminPasswordService(_hashFile);

        // Act & Assert
        bool isValid = await service.VerifyAdminPasswordAsync("admin");
        Assert.True(isValid);

        bool isWrong = await service.VerifyAdminPasswordAsync("wrong");
        Assert.False(isWrong);

        // Hash file should exist and NOT contain plaintext "admin"
        Assert.True(File.Exists(_hashFile));
        string content = File.ReadAllText(_hashFile);
        Assert.DoesNotContain("\"admin\"", content);
        Assert.Contains("$pbkdf2-sha256$", content);
    }

    [Fact]
    public async Task AdminPasswordService_SetPassword_UpdatesHashAndVerifies()
    {
        // Arrange
        var service = new AdminPasswordService(_hashFile);

        // Act
        await service.SetAdminPasswordAsync("SuperSecretAdminPass2026!");

        // Assert
        Assert.True(await service.VerifyAdminPasswordAsync("SuperSecretAdminPass2026!"));
        Assert.False(await service.VerifyAdminPasswordAsync("admin"));
    }

    [Fact]
    public async Task AdminExitGate_WorksWithAsyncVerifier()
    {
        // Arrange
        var service = new AdminPasswordService(_hashFile);
        await service.SetAdminPasswordAsync("MasterKey99");
        var gate = new AdminExitGate(pwd => service.VerifyAdminPasswordAsync(pwd));

        // Act 1: Wrong pass
        bool failed = await gate.TryEnterAdminModeAsync("Wrong");
        Assert.False(failed);
        Assert.False(gate.IsInAdminMode);

        // Act 2: Correct pass
        bool success = await gate.TryEnterAdminModeAsync("MasterKey99");
        Assert.True(success);
        Assert.True(gate.IsInAdminMode);
    }

    [Fact]
    public async Task AdminPasswordService_CorruptedMainFile_RecoversFromBackupFile()
    {
        // Arrange: initialize service and set password (which also creates .bak on next save)
        var service1 = new AdminPasswordService(_hashFile);
        await service1.SetAdminPasswordAsync("Pass123!");
        await service1.SetAdminPasswordAsync("Pass456!"); // This creates .bak with Pass123! or updates it

        string bakFile = _hashFile + ".bak";
        Assert.True(File.Exists(bakFile));

        // Corrupt main file
        await File.WriteAllTextAsync(_hashFile, "{ invalid json corrupt content !!! ");

        // Act: create new service instance to trigger load
        var service2 = new AdminPasswordService(_hashFile);
        bool canLogin = await service2.VerifyAdminPasswordAsync("Pass123!");

        // Assert: recovers from backup instead of failing
        Assert.True(canLogin);
    }

    [Fact]
    public async Task AdminPasswordService_BothFilesCorrupted_FallsBackToDefaultPassword()
    {
        // Arrange: write corrupted content to both main and bak files
        string bakFile = _hashFile + ".bak";
        await File.WriteAllTextAsync(_hashFile, "CORRUPTED_MAIN");
        await File.WriteAllTextAsync(bakFile, "CORRUPTED_BAK");

        // Act: load service
        var service = new AdminPasswordService(_hashFile);
        bool isDefault = await service.VerifyAdminPasswordAsync(AdminPasswordService.DefaultInitialPassword);

        // Assert: falls back to default admin password
        Assert.True(isDefault);
        Assert.True(await service.IsDefaultPasswordInUseAsync());
    }
}
