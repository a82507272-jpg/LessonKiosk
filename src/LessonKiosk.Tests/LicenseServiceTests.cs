using System.Security.Cryptography;
using System.Text.Json;
using LessonKiosk.Core.Models;
using LessonKiosk.Core.Services;

namespace LessonKiosk.Tests;

public class LicenseServiceTests : IDisposable
{
    private readonly string _tempDir;

    public LicenseServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "LicenseServiceTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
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
    public async Task ValidateAsync_WithValidLicenseFile_ReturnsValid()
    {
        string machineId = "TEST_MACHINE_ALPHA_001";
        var machineService = new MachineIdService(machineId);
        string configDir = Path.Combine(_tempDir, "valid_license");
        Directory.CreateDirectory(configDir);

        string issuedAt = "2026-10-01T12:00:00.0000000Z";
        string signature = LicenseService.ComputeSignature(machineId, issuedAt);

        var license = new LicenseFile
        {
            MachineId = machineId,
            IssuedAt = issuedAt,
            Signature = signature
        };
        await File.WriteAllTextAsync(Path.Combine(configDir, "license.json"), JsonSerializer.Serialize(license));

        var licenseService = new LicenseService(machineService, configDir);
        var result = await licenseService.ValidateAsync();

        Assert.Equal(LicenseStatus.Valid, result.Status);
    }

    [Fact]
    public async Task ValidateAsync_WithLicenseSignedForDifferentMachine_ReturnsInvalidMachine()
    {
        string actualMachine = "TEST_MACHINE_ALPHA_001";
        string licensedMachine = "OTHER_MACHINE_BETA_999";
        var machineService = new MachineIdService(actualMachine);
        string configDir = Path.Combine(_tempDir, "diff_machine");
        Directory.CreateDirectory(configDir);

        string issuedAt = "2026-10-01T12:00:00.0000000Z";
        string signature = LicenseService.ComputeSignature(licensedMachine, issuedAt);

        var license = new LicenseFile
        {
            MachineId = licensedMachine,
            IssuedAt = issuedAt,
            Signature = signature
        };
        await File.WriteAllTextAsync(Path.Combine(configDir, "license.json"), JsonSerializer.Serialize(license));

        var licenseService = new LicenseService(machineService, configDir);
        var result = await licenseService.ValidateAsync();

        Assert.Equal(LicenseStatus.InvalidMachine, result.Status);
    }

    [Fact]
    public async Task ValidateAsync_WithTamperedLicenseSignature_ReturnsInvalidMachine()
    {
        string machineId = "TEST_MACHINE_ALPHA_001";
        var machineService = new MachineIdService(machineId);
        string configDir = Path.Combine(_tempDir, "tampered_license");
        Directory.CreateDirectory(configDir);

        var license = new LicenseFile
        {
            MachineId = machineId,
            IssuedAt = "2026-10-01T12:00:00.0000000Z",
            Signature = "tampered_signature_12345"
        };
        await File.WriteAllTextAsync(Path.Combine(configDir, "license.json"), JsonSerializer.Serialize(license));

        var licenseService = new LicenseService(machineService, configDir);
        var result = await licenseService.ValidateAsync();

        Assert.Equal(LicenseStatus.InvalidMachine, result.Status);
    }

    [Fact]
    public async Task ValidateAsync_WithCorruptOrMalformedLicenseFile_ReturnsInvalidMachine()
    {
        var machineService = new MachineIdService("TEST_MACHINE_001");
        string configDir = Path.Combine(_tempDir, "corrupt_license");
        Directory.CreateDirectory(configDir);

        await File.WriteAllTextAsync(Path.Combine(configDir, "license.json"), "{ corrupt json [{{");

        var licenseService = new LicenseService(machineService, configDir);
        var result = await licenseService.ValidateAsync();

        Assert.Equal(LicenseStatus.InvalidMachine, result.Status);
    }

    [Fact]
    public async Task ValidateAsync_FirstRun_CreatesDirectoryAndAtomicTrialFile_ReturnsActive()
    {
        string machineId = "TEST_MACHINE_FIRST_RUN";
        var machineService = new MachineIdService(machineId);
        // Nested subfolder that does not exist yet to test auto-creation
        string configDir = Path.Combine(_tempDir, "nested", "license_config");

        DateTimeOffset fixedNow = new DateTimeOffset(2026, 10, 20, 10, 0, 0, TimeSpan.Zero);
        var licenseService = new LicenseService(machineService, configDir, () => fixedNow);

        var result = await licenseService.ValidateAsync();

        Assert.Equal(LicenseStatus.TrialActive, result.Status);
        Assert.Equal(5, result.TrialDaysRemaining);

        string trialPath = Path.Combine(configDir, "trial.json");
        Assert.True(File.Exists(trialPath));
        Assert.False(File.Exists(trialPath + ".tmp"));

        string json = await File.ReadAllTextAsync(trialPath);
        var trial = JsonSerializer.Deserialize<TrialFile>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        Assert.NotNull(trial);
        Assert.Equal(fixedNow.ToString("O"), trial.FirstRunAt);

        string expectedSig = LicenseService.ComputeSignature(machineId, trial.FirstRunAt);
        Assert.Equal(expectedSig, trial.Signature);
    }

    [Fact]
    public async Task ValidateAsync_ActiveTrial_CalculatesDaysRemainingCorrectly()
    {
        string machineId = "TEST_MACHINE_TIMELINE";
        var machineService = new MachineIdService(machineId);
        string configDir = Path.Combine(_tempDir, "timeline_trial");

        DateTimeOffset firstRun = new DateTimeOffset(2026, 10, 20, 12, 0, 0, TimeSpan.Zero);
        DateTimeOffset currentTime = firstRun;

        var licenseService = new LicenseService(machineService, configDir, () => currentTime);

        // Day 0
        var res0 = await licenseService.ValidateAsync();
        Assert.Equal(LicenseStatus.TrialActive, res0.Status);
        Assert.Equal(5, res0.TrialDaysRemaining);

        // Advance 2 days
        currentTime = firstRun.AddDays(2);
        var res2 = await licenseService.ValidateAsync();
        Assert.Equal(LicenseStatus.TrialActive, res2.Status);
        Assert.Equal(3, res2.TrialDaysRemaining);

        // Advance 4 days
        currentTime = firstRun.AddDays(4);
        var res4 = await licenseService.ValidateAsync();
        Assert.Equal(LicenseStatus.TrialActive, res4.Status);
        Assert.Equal(1, res4.TrialDaysRemaining);
    }

    [Fact]
    public async Task ValidateAsync_ExpiredTrial_AfterFiveDays_ReturnsTrialExpired()
    {
        string machineId = "TEST_MACHINE_EXPIRY";
        var machineService = new MachineIdService(machineId);
        string configDir = Path.Combine(_tempDir, "expired_trial");

        DateTimeOffset firstRun = new DateTimeOffset(2026, 10, 20, 12, 0, 0, TimeSpan.Zero);
        DateTimeOffset currentTime = firstRun;

        var licenseService = new LicenseService(machineService, configDir, () => currentTime);
        await licenseService.ValidateAsync();

        // Advance to 5 days and 1 hour
        currentTime = firstRun.AddDays(5).AddHours(1);
        var resExpired = await licenseService.ValidateAsync();
        Assert.Equal(LicenseStatus.TrialExpired, resExpired.Status);
        Assert.Equal(0, resExpired.TrialDaysRemaining);
    }

    [Fact]
    public async Task ValidateAsync_ClockRolledBackwards_ReturnsTrialExpired()
    {
        string machineId = "TEST_MACHINE_CLOCK_MANIPULATION";
        var machineService = new MachineIdService(machineId);
        string configDir = Path.Combine(_tempDir, "clock_backwards_trial");

        DateTimeOffset firstRun = new DateTimeOffset(2026, 10, 20, 12, 0, 0, TimeSpan.Zero);
        DateTimeOffset currentTime = firstRun;

        var licenseService = new LicenseService(machineService, configDir, () => currentTime);
        var initial = await licenseService.ValidateAsync();
        Assert.Equal(LicenseStatus.TrialActive, initial.Status);

        // User rolls clock backwards to before firstRun
        currentTime = firstRun.AddDays(-2);
        var manipulated = await licenseService.ValidateAsync();

        Assert.Equal(LicenseStatus.TrialExpired, manipulated.Status);
        Assert.Equal(0, manipulated.TrialDaysRemaining);
    }

    [Fact]
    public void MachineIdService_WithFixedId_ReturnsCustomId()
    {
        var fixedService = new MachineIdService("MY_DETERMINISTIC_ID_123");
        Assert.Equal("MY_DETERMINISTIC_ID_123", fixedService.GetMachineId());
    }

    [Fact]
    public void MachineIdService_Default_ReturnsNonEmptySha256Hex()
    {
        var service = new MachineIdService();
        string id = service.GetMachineId();

        Assert.False(string.IsNullOrWhiteSpace(id));
        Assert.Equal(64, id.Length); // SHA-256 hex string length
        Assert.True(id.All(c => (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f')));
    }
}
