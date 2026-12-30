using System.Text.Json;
using LessonKiosk.Core.Models;
using LessonKiosk.Core.Services;

namespace LessonKiosk.Tests;

public class HardeningResilienceTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _configFile;
    private readonly string _passwordFile;
    private readonly string _lessonsDir;
    private readonly string _logsDir;

    public HardeningResilienceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "LessonKioskHardening_" + Guid.NewGuid().ToString("N"));
        _configFile = Path.Combine(_tempDir, "config.json");
        _passwordFile = Path.Combine(_tempDir, "folder_passwords.json");
        _lessonsDir = Path.Combine(_tempDir, "lessons");
        _logsDir = Path.Combine(_tempDir, "logs");

        Directory.CreateDirectory(_tempDir);
        Directory.CreateDirectory(_lessonsDir);
        Directory.CreateDirectory(_logsDir);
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
        catch { }
    }

    [Fact]
    public async Task ConfigService_CreatesBakFile_AndRecoversWhenConfigCorrupted()
    {
        // Arrange
        var service1 = new ConfigService(_configFile);
        var originalConfig = await service1.GetConfigAsync();
        originalConfig.StudioName = "Custom Resilient Studio";
        await service1.UpdateConfigAsync(originalConfig);

        string bakFile = _configFile + ".bak";
        // Second update to ensure .bak is populated from previous valid config
        originalConfig.StudioName = "Updated Resilient Studio";
        await service1.UpdateConfigAsync(originalConfig);

        Assert.True(File.Exists(bakFile), "config.json.bak should be created on save");

        // Act: Corrupt the main config file (simulate power cut / partial write)
        await File.WriteAllTextAsync(_configFile, "CORRUPTED_JSON_DATA{{{");

        // Fresh service instance with empty in-memory cache
        var service2 = new ConfigService(_configFile);
        var recoveredConfig = await service2.GetConfigAsync();

        // Assert: Recovered successfully from .bak
        Assert.NotNull(recoveredConfig);
        Assert.Contains("Resilient Studio", recoveredConfig.StudioName);
    }

    [Fact]
    public async Task FolderPasswordService_CreatesBakFile_AndRecoversWhenPasswordFileCorrupted()
    {
        // Arrange
        var service1 = new FolderPasswordService(_passwordFile, _lessonsDir);
        await service1.SetFolderPasswordAsync("halacha", "Pass123!");
        await service1.SetFolderPasswordAsync("gemara", "Pass456!");

        string bakFile = _passwordFile + ".bak";
        Assert.True(File.Exists(bakFile), "folder_passwords.json.bak should be created on save");

        // Act: Corrupt main password file
        await File.WriteAllTextAsync(_passwordFile, ""); // 0-byte file

        // Fresh service instance
        var service2 = new FolderPasswordService(_passwordFile, _lessonsDir);
        bool isProtected = await service2.IsFolderProtectedAsync("halacha");
        bool verified = await service2.VerifyPasswordAsync("halacha", "Pass123!");

        // Assert: Restored passwords from .bak
        Assert.True(isProtected);
        Assert.True(verified);
    }

    [Fact]
    public async Task LogService_PruneOldLogsAsync_DeletesFilesOlderThanRetention_AndCapsTotalBytes()
    {
        // Arrange
        var logService = new LogService(_logsDir);

        // Create mock old log files
        string oldFile = Path.Combine(_logsDir, "events_2026-01-01.jsonl");
        await File.WriteAllTextAsync(oldFile, "{\"Message\":\"old log line\"}\n");
        File.SetLastWriteTimeUtc(oldFile, DateTime.UtcNow.AddDays(-40));

        string recentFile = Path.Combine(_logsDir, "events_2026-09-10.jsonl");
        await File.WriteAllTextAsync(recentFile, new string('A', 1024 * 1024)); // 1 MB file
        File.SetLastWriteTimeUtc(recentFile, DateTime.UtcNow.AddDays(-2));

        string todayFile = Path.Combine(_logsDir, $"events_{DateTime.UtcNow:yyyy-MM-dd}.jsonl");
        await File.WriteAllTextAsync(todayFile, new string('B', 1024 * 1024)); // 1 MB file
        File.SetLastWriteTimeUtc(todayFile, DateTime.UtcNow);

        // Act: Prune logs older than 30 days, or exceeding 1.5MB total
        await logService.PruneOldLogsAsync(retentionDays: 30, maxTotalBytes: 1500 * 1024);

        // Assert:
        // 1. oldFile should be deleted (older than 30 days)
        Assert.False(File.Exists(oldFile), "Old log file should be pruned");

        // 2. Total remaining bytes should not exceed maxTotalBytes (oldest large file pruned to fit)
        var remainingFiles = new DirectoryInfo(_logsDir).GetFiles("events_*.jsonl");
        long totalBytes = remainingFiles.Sum(f => f.Length);
        Assert.True(totalBytes <= 1500 * 1024, $"Total bytes ({totalBytes}) should be within 1.5MB limit");
    }

    [Fact]
    public void FolderTreeService_ImplementsIDisposable_AndCleansUpSafely()
    {
        var passwordService = new FolderPasswordService(_passwordFile, _lessonsDir);
        var treeService = new FolderTreeService(passwordService, _lessonsDir);

        Assert.IsAssignableFrom<IDisposable>(treeService);

        bool eventFired = false;
        EventHandler handler = (s, e) => { eventFired = true; };
        treeService.FolderTreeChanged += handler;
        treeService.FolderTreeChanged -= handler;

        // Dispose should be safe and idempotent
        var ex1 = Record.Exception(() => treeService.Dispose());
        var ex2 = Record.Exception(() => treeService.Dispose());
        Assert.Null(ex1);
        Assert.Null(ex2);
        Assert.False(eventFired);
    }

    [Fact]
    public async Task FolderTreeService_LargeLibrary_Benchmark()
    {
        string benchDir = Path.Combine(_tempDir, "bench_lessons");
        Directory.CreateDirectory(benchDir);

        for (int i = 0; i < 50; i++)
        {
            string sub = Path.Combine(benchDir, $"Rabbi_{i:D2}");
            Directory.CreateDirectory(sub);
            for (int j = 0; j < 100; j++)
            {
                File.WriteAllBytes(Path.Combine(sub, $"lesson_{j:D3}.mp3"), Array.Empty<byte>());
            }
        }

        var passwordService = new FolderPasswordService(_passwordFile, benchDir);
        using var treeService = new FolderTreeService(passwordService, benchDir);

        var sw = System.Diagnostics.Stopwatch.StartNew();
        var tree = await treeService.GetTreeAsync(includeFiles: false);
        sw.Stop();

        Assert.Equal(string.Empty, tree.RelativePath);
        Assert.Equal("ראשי", tree.Name);
        Assert.Equal(50, tree.SubFolders.Count);
        Assert.Equal("Rabbi_00", tree.SubFolders[0].RelativePath);
        Assert.Equal(-1, tree.SubFolders[0].FileCount);
        Assert.True(sw.ElapsedMilliseconds < 1500, $"GetTreeAsync took too long: {sw.ElapsedMilliseconds} ms");

        // בדיקת שליפת קבצים On-demand לתיקייה ספציפית
        sw.Restart();
        var files = await treeService.GetFilesAsync("Rabbi_00");
        sw.Stop();

        Assert.Equal(100, files.Count);
        Assert.Equal("Rabbi_00/lesson_000.mp3", files[0].RelativePath.Replace('\\', '/'));
        Assert.Null(files[0].Duration); // משך השמע לא חושב לצורך ביצועים גבוהים
        Assert.True(sw.ElapsedMilliseconds < 1000, $"GetFilesAsync took too long: {sw.ElapsedMilliseconds} ms");

        // בדיקת חיפוש קטלוג על ספרייה גדולה
        var searchResults = await treeService.SearchAllAsync("lesson_050");
        Assert.NotEmpty(searchResults.Files);
    }

    [Fact]
    public void AppIcon_IsDecodableByWpfIconDecoder()
    {
        string baseDir = AppContext.BaseDirectory;
        var dir = new DirectoryInfo(baseDir);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "LessonKiosk.sln")))
        {
            dir = dir.Parent;
        }

        if (dir == null)
        {
            // בדיקה זו מסתמכת על קובצי מקור של הפתרון; בסביבות הרצה מבודדות שבהן קובץ ה-sln אינו באבות הנתיב, נדלג על הבדיקה.
            return;
        }

        string uiIcoPath = Path.Combine(dir.FullName, "ui", "public", "assets", "app.ico");

        string[] icoPaths = new[]
        {
            Path.Combine(dir.FullName, "src", "LessonKiosk.Presentation", "app.ico"),
            Path.Combine(dir.FullName, "src", "LessonKiosk.App", "app.ico"),
            uiIcoPath
        };

        foreach (var icoPath in icoPaths)
        {
            Assert.True(File.Exists(icoPath), $"Icon file missing: {icoPath}");
            var uri = new Uri(icoPath);
            var decoder = new System.Windows.Media.Imaging.IconBitmapDecoder(
                uri,
                System.Windows.Media.Imaging.BitmapCreateOptions.None,
                System.Windows.Media.Imaging.BitmapCacheOption.Default);

            Assert.True(decoder.Frames.Count > 0, $"Icon has no frames: {icoPath}");
            var frame = System.Windows.Media.Imaging.BitmapFrame.Create(uri);
            Assert.True(frame.PixelWidth > 0, $"BitmapFrame failed for {icoPath}");
        }
    }

    [Fact]
    public async Task LicenseService_FirstRun_CreatesSignedTrialFile_AndReturnsTrialActive()
    {
        string licenseDir = Path.Combine(_tempDir, "license_trial_firstrun");
        Directory.CreateDirectory(licenseDir);

        var machineIdService = new MachineIdService();
        var service = new LicenseService(machineIdService, licenseDir);

        var result = await service.ValidateAsync();

        Assert.Equal(LicenseStatus.TrialActive, result.Status);
        Assert.Equal(5, result.TrialDaysRemaining);

        string trialPath = Path.Combine(licenseDir, "trial.json");
        Assert.True(File.Exists(trialPath));

        string json = await File.ReadAllTextAsync(trialPath);
        var trial = JsonSerializer.Deserialize<TrialFile>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        Assert.NotNull(trial);
        Assert.False(string.IsNullOrWhiteSpace(trial.Signature));

        string expectedSig = LicenseService.ComputeSignature(machineIdService.GetMachineId(), trial.FirstRunAt);
        Assert.Equal(expectedSig, trial.Signature);
    }

    [Fact]
    public async Task LicenseService_ExpiredTrial_ReturnsTrialExpired()
    {
        string licenseDir = Path.Combine(_tempDir, "license_trial_expired");
        Directory.CreateDirectory(licenseDir);

        var machineIdService = new MachineIdService();
        string firstRun = DateTimeOffset.UtcNow.AddDays(-6).ToString("O");
        string signature = LicenseService.ComputeSignature(machineIdService.GetMachineId(), firstRun);

        var trial = new TrialFile { FirstRunAt = firstRun, Signature = signature };
        await File.WriteAllTextAsync(Path.Combine(licenseDir, "trial.json"), JsonSerializer.Serialize(trial));

        var service = new LicenseService(machineIdService, licenseDir);
        var result = await service.ValidateAsync();

        Assert.Equal(LicenseStatus.TrialExpired, result.Status);
        Assert.Equal(0, result.TrialDaysRemaining);
    }

    [Fact]
    public async Task LicenseService_TamperedOrMissingSignature_ReturnsTrialExpired()
    {
        string licenseDir = Path.Combine(_tempDir, "license_trial_tampered");
        Directory.CreateDirectory(licenseDir);

        var machineIdService = new MachineIdService();
        var service = new LicenseService(machineIdService, licenseDir);

        // Case 1: Missing signature (legacy/unsigned)
        string unsignedJson = JsonSerializer.Serialize(new { firstRunAt = DateTimeOffset.UtcNow.ToString("O") });
        string trialPath = Path.Combine(licenseDir, "trial.json");
        await File.WriteAllTextAsync(trialPath, unsignedJson);

        var result1 = await service.ValidateAsync();
        Assert.Equal(LicenseStatus.TrialExpired, result1.Status);

        // Case 2: Tampered date with invalid signature
        var tampered = new TrialFile
        {
            FirstRunAt = DateTimeOffset.UtcNow.ToString("O"),
            Signature = "invalid_tampered_hmac_signature"
        };
        await File.WriteAllTextAsync(trialPath, JsonSerializer.Serialize(tampered));

        var result2 = await service.ValidateAsync();
        Assert.Equal(LicenseStatus.TrialExpired, result2.Status);

        // Case 3: Signed for a different machine ID
        string wrongMachineSig = LicenseService.ComputeSignature("DIFFERENT_MACHINE_ID", DateTimeOffset.UtcNow.ToString("O"));
        var wrongMachineTrial = new TrialFile
        {
            FirstRunAt = DateTimeOffset.UtcNow.ToString("O"),
            Signature = wrongMachineSig
        };
        await File.WriteAllTextAsync(trialPath, JsonSerializer.Serialize(wrongMachineTrial));

        var result3 = await service.ValidateAsync();
        Assert.Equal(LicenseStatus.TrialExpired, result3.Status);
    }
}
