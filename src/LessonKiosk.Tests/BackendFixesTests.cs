using System.Text.Json;
using LessonKiosk.Core.Constants;
using LessonKiosk.Core.Models;
using LessonKiosk.Core.Services;
using LessonKiosk.Enforcement;
using Xunit;

namespace LessonKiosk.Tests;

public class BackendFixesTests : IDisposable
{
    private readonly string _testDir;

    public BackendFixesTests()
    {
        _testDir = Path.Combine(Path.GetTempPath(), "LessonKiosk_BackendFixes_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_testDir);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_testDir))
            {
                Directory.Delete(_testDir, recursive: true);
            }
        }
        catch
        {
            // Ignore cleanup errors
        }
    }

    [Fact]
    public void AudioConstants_ContainsRequiredExtensions_AndIsCaseInsensitive()
    {
        Assert.Contains(".mp3", AudioConstants.SupportedAudioExtensions);
        Assert.Contains(".MP3", AudioConstants.SupportedAudioExtensions);
        Assert.Contains(".wav", AudioConstants.SupportedAudioExtensions);
        Assert.Contains(".flac", AudioConstants.SupportedAudioExtensions);
        Assert.Contains(".aiff", AudioConstants.SupportedAudioExtensions);
        Assert.DoesNotContain(".exe", AudioConstants.SupportedAudioExtensions);
    }


    [Fact]
    public async Task ConfigService_AtomicWrite_AndCacheInvalidation_WorksCorrectly()
    {
        string configFile = Path.Combine(_testDir, "config.json");
        var service = new ConfigService(configFile);

        var config = await service.GetConfigAsync();
        Assert.NotNull(config);

        config.StudioName = "Updated Studio Name";
        await service.UpdateConfigAsync(config);

        // Verify file exists and was written
        Assert.True(File.Exists(configFile));
        string json = await File.ReadAllTextAsync(configFile);
        Assert.Contains("Updated Studio Name", json);

        // Invalidate cache and reload
        service.InvalidateCache();
        var reloaded = await service.GetConfigAsync();
        Assert.Equal("Updated Studio Name", reloaded.StudioName);
    }

    [Fact]
    public async Task AdminPasswordService_IsDefaultPasswordInUseAsync_DetectsDefaultPassword()
    {
        string storageFile = Path.Combine(_testDir, "admin_hash.json");
        var service = new AdminPasswordService(storageFile);

        // Initially default password "admin" is created
        bool isDefault = await service.IsDefaultPasswordInUseAsync();
        Assert.True(isDefault);

        bool verifiedDefault = await service.VerifyAdminPasswordAsync(AdminPasswordService.DefaultInitialPassword);
        Assert.True(verifiedDefault);

        // Change password
        await service.SetAdminPasswordAsync("NewSecurePassword123!");
        bool isDefaultAfterChange = await service.IsDefaultPasswordInUseAsync();
        Assert.False(isDefaultAfterChange);

        bool verifiedNew = await service.VerifyAdminPasswordAsync("NewSecurePassword123!");
        Assert.True(verifiedNew);
    }


    [Fact]
    public void InputGuard_BlockDangerousKeys_CanBeConfiguredForDevMode()
    {
        using var guard = new InputGuard();
        Assert.True(guard.BlockDangerousKeys);

        guard.BlockDangerousKeys = false;
        Assert.False(guard.BlockDangerousKeys);
    }
}
