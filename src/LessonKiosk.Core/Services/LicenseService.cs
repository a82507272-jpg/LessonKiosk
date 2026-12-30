using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LessonKiosk.Core.Models;

namespace LessonKiosk.Core.Services;

/// <summary>
/// מימוש שירות אימות רישיון חומרה ותקופת ניסיון.
/// </summary>
public class LicenseService : ILicenseService
{
    // מפתח סודי לחתימת HMAC — ייוסתר ע"י Obfuscar (HideStrings=true)
    // חובה לשנות מפתח זה לפני הפצה!
    private const string HmacSecret = "I SWEAR BY MY LIFE AND MY LOVE OF IT THAT I WILL NEVER LIVE FOR THE SAKE OF ANOTHER MAN, NOR ASK ANOTHER MAN TO LIVE FOR MINE.";

    private const int TrialDays = 5;

    private readonly MachineIdService _machineIdService;
    private readonly string _licenseFilePath;
    private readonly string _trialFilePath;
    private readonly Func<DateTimeOffset> _timeProvider;

    public LicenseService(MachineIdService machineIdService, string configDir, Func<DateTimeOffset>? timeProvider = null)
    {
        _machineIdService = machineIdService;
        _licenseFilePath  = Path.Combine(configDir, "license.json");
        _trialFilePath    = Path.Combine(configDir, "trial.json");
        _timeProvider     = timeProvider ?? (() => DateTimeOffset.UtcNow);
    }

    /// <inheritdoc />
    public string GetCurrentMachineId() => _machineIdService.GetMachineId();

    /// <inheritdoc />
    public async Task<LicenseValidationResult> ValidateAsync(CancellationToken cancellationToken = default)
    {
        // --- נסיון אימות רישיון ---
        if (File.Exists(_licenseFilePath))
        {
            return await ValidateLicenseFileAsync(cancellationToken);
        }

        // --- אין רישיון: בדיקת תקופת ניסיון ---
        return await ValidateTrialAsync(cancellationToken);
    }

    // ────────────────────────────────────────────────
    // License File Validation
    // ────────────────────────────────────────────────

    private async Task<LicenseValidationResult> ValidateLicenseFileAsync(CancellationToken ct)
    {
        try
        {
            string json = await File.ReadAllTextAsync(_licenseFilePath, ct);
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var license = JsonSerializer.Deserialize<LicenseFile>(json, options);

            if (license is null || string.IsNullOrWhiteSpace(license.Signature) || string.IsNullOrWhiteSpace(license.MachineId))
                return Invalid();

            // בדיקת שלמות ה-Signature
            string expectedSig = ComputeSignature(license.MachineId, license.IssuedAt);
            if (!CryptographicOperations.FixedTimeEquals(
                    Encoding.UTF8.GetBytes(expectedSig),
                    Encoding.UTF8.GetBytes(license.Signature)))
            {
                return Invalid();
            }

            // בדיקה שה-MachineId תואם למחשב הנוכחי
            string currentId = _machineIdService.GetMachineId();
            if (!CryptographicOperations.FixedTimeEquals(
                    Encoding.UTF8.GetBytes(currentId),
                    Encoding.UTF8.GetBytes(license.MachineId)))
            {
                return Invalid();
            }

            return new LicenseValidationResult { Status = LicenseStatus.Valid };
        }
        catch
        {
            return Invalid();
        }
    }

    // ────────────────────────────────────────────────
    // Trial Validation
    // ────────────────────────────────────────────────

    private async Task<LicenseValidationResult> ValidateTrialAsync(CancellationToken ct)
    {
        DateTimeOffset firstRun;
        string currentId = _machineIdService.GetMachineId();

        if (File.Exists(_trialFilePath))
        {
            // קריאת תאריך הפעלה ראשונה ואימות חתימת HMAC
            try
            {
                string json = await File.ReadAllTextAsync(_trialFilePath, ct);
                var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                var trial = JsonSerializer.Deserialize<TrialFile>(json, options);
                if (trial is null ||
                    string.IsNullOrWhiteSpace(trial.Signature) ||
                    !DateTimeOffset.TryParse(trial.FirstRunAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out firstRun))
                {
                    return new LicenseValidationResult { Status = LicenseStatus.TrialExpired, TrialDaysRemaining = 0 };
                }

                string expectedSig = ComputeSignature(currentId, trial.FirstRunAt);
                if (!CryptographicOperations.FixedTimeEquals(
                        Encoding.UTF8.GetBytes(expectedSig),
                        Encoding.UTF8.GetBytes(trial.Signature)))
                {
                    return new LicenseValidationResult { Status = LicenseStatus.TrialExpired, TrialDaysRemaining = 0 };
                }
            }
            catch
            {
                return new LicenseValidationResult { Status = LicenseStatus.TrialExpired, TrialDaysRemaining = 0 };
            }
        }
        else
        {
            // יצירת קובץ trial.json — הפעלה ראשונה עם חתימה מאובטחת
            firstRun = _timeProvider();
            await WriteTrialFileAsync(firstRun, currentId, ct);
        }

        DateTimeOffset now = _timeProvider();
        if (now < firstRun)
        {
            // זוהתה הזזת שעון המערכת לאחור לפני תאריך ההפעלה הראשונה
            return new LicenseValidationResult
            {
                Status = LicenseStatus.TrialExpired,
                TrialDaysRemaining = 0
            };
        }

        int daysElapsed = (int)(now - firstRun).TotalDays;
        int daysRemaining = Math.Clamp(TrialDays - daysElapsed, 0, TrialDays);

        if (daysRemaining > 0 && daysElapsed < TrialDays)
        {
            return new LicenseValidationResult
            {
                Status = LicenseStatus.TrialActive,
                TrialDaysRemaining = daysRemaining
            };
        }

        return new LicenseValidationResult
        {
            Status = LicenseStatus.TrialExpired,
            TrialDaysRemaining = 0
        };
    }

    private async Task WriteTrialFileAsync(DateTimeOffset firstRun, string machineId, CancellationToken ct)
    {
        string? dir = Path.GetDirectoryName(_trialFilePath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        string firstRunStr = firstRun.ToString("O", CultureInfo.InvariantCulture);
        var trial = new TrialFile
        {
            FirstRunAt = firstRunStr,
            Signature = ComputeSignature(machineId, firstRunStr)
        };
        string json = JsonSerializer.Serialize(trial, new JsonSerializerOptions { WriteIndented = true });

        string tempPath = _trialFilePath + ".tmp";
        try
        {
            await File.WriteAllTextAsync(tempPath, json, ct);
            File.Move(tempPath, _trialFilePath, overwrite: true);
        }
        catch
        {
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
            throw;
        }
    }

    // ────────────────────────────────────────────────
    // HMAC Signature
    // ────────────────────────────────────────────────

    /// <summary>
    /// מחשב חתימת HMAC-SHA256 עבור machineId + issuedAt.
    /// משמש הן לחתימה (GenerateLicense.ps1) והן לאימות (כאן).
    /// </summary>
    public static string ComputeSignature(string machineId, string issuedAt)
    {
        byte[] key     = Encoding.UTF8.GetBytes(HmacSecret);
        byte[] payload = Encoding.UTF8.GetBytes($"{machineId}:{issuedAt}");
        byte[] mac     = HMACSHA256.HashData(key, payload);
        return Convert.ToHexString(mac).ToLowerInvariant();
    }

    private static LicenseValidationResult Invalid() =>
        new() { Status = LicenseStatus.InvalidMachine };
}
