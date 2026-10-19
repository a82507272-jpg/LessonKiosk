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

    public LicenseService(MachineIdService machineIdService, string configDir)
    {
        _machineIdService = machineIdService;
        _licenseFilePath  = Path.Combine(configDir, "license.json");
        _trialFilePath    = Path.Combine(configDir, "trial.json");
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

            if (license is null)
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

        if (File.Exists(_trialFilePath))
        {
            // קריאת תאריך הפעלה ראשונה
            try
            {
                string json = await File.ReadAllTextAsync(_trialFilePath, ct);
                var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                var trial = JsonSerializer.Deserialize<TrialFile>(json, options);
                if (trial is null || !DateTimeOffset.TryParse(trial.FirstRunAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out firstRun))
                    firstRun = DateTimeOffset.UtcNow;
            }
            catch
            {
                firstRun = DateTimeOffset.UtcNow;
            }
        }
        else
        {
            // יצירת קובץ trial.json — הפעלה ראשונה
            firstRun = DateTimeOffset.UtcNow;
            await WriteTrialFileAsync(firstRun, ct);
        }

        int daysElapsed = (int)(DateTimeOffset.UtcNow - firstRun).TotalDays;
        int daysRemaining = Math.Max(0, TrialDays - daysElapsed);

        if (daysRemaining > 0)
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

    private async Task WriteTrialFileAsync(DateTimeOffset firstRun, CancellationToken ct)
    {
        var trial = new TrialFile { FirstRunAt = firstRun.ToString("O", CultureInfo.InvariantCulture) };
        string json = JsonSerializer.Serialize(trial, new JsonSerializerOptions { WriteIndented = true });
        await File.WriteAllTextAsync(_trialFilePath, json, ct);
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
