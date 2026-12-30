using System.Text.Json;

namespace LessonKiosk.Core.Services;

/// <summary>
/// מימוש שירות סיסמת מנהל עם גיבוב PBKDF2-HMAC-SHA256 (100,000 איטרציות ו-Salt אקראי).
/// שומר את הגיבוב המאובטח בקובץ JSON מקומי ללא שמירת סיסמה גלויה.
/// </summary>
public class AdminPasswordService : IAdminPasswordService
{
    /// <summary>
    /// אזהרת אבטחה: סיסמת ברירת המחדל הראשונית של המערכת.
    /// מומלץ מאוד לשנות סיסמה זו לאחר ההתקנה הראשונית באמצעות SetAdminPasswordAsync.
    /// </summary>
    public const string DefaultInitialPassword = "admin";

    private readonly string _storageFilePath;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private string? _cachedHash;
    private bool _isLoaded;

    public AdminPasswordService(string? storageFilePath = null)
    {
        _storageFilePath = storageFilePath ?? AppDataPaths.GetDefaultConfigPath("admin_hash.json");
    }

    public async Task<bool> VerifyAdminPasswordAsync(string password, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(password))
            return false;

        await EnsureLoadedAsync(cancellationToken);

        string? currentHash;
        await _lock.WaitAsync(cancellationToken);
        try
        {
            currentHash = _cachedHash;
        }
        finally
        {
            _lock.Release();
        }

        if (string.IsNullOrEmpty(currentHash))
            return false;

        return FolderPasswordService.VerifyPasswordHash(password, currentHash);
    }

    /// <inheritdoc />
    public async Task<bool> IsDefaultPasswordInUseAsync(CancellationToken cancellationToken = default)
    {
        await EnsureLoadedAsync(cancellationToken);

        string? currentHash;
        await _lock.WaitAsync(cancellationToken);
        try
        {
            currentHash = _cachedHash;
        }
        finally
        {
            _lock.Release();
        }

        if (string.IsNullOrEmpty(currentHash))
            return false;

        return FolderPasswordService.VerifyPasswordHash(DefaultInitialPassword, currentHash);
    }

    public async Task SetAdminPasswordAsync(string newPassword, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newPassword);

        string hash = FolderPasswordService.HashPassword(newPassword);

        await _lock.WaitAsync(cancellationToken);
        try
        {
            _cachedHash = hash;
            await SaveToFileAsync(hash, cancellationToken);
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task EnsureLoadedAsync(CancellationToken cancellationToken)
    {
        if (_isLoaded)
            return;

        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (_isLoaded)
                return;

            string bakPath = _storageFilePath + ".bak";
            string? parsedHash = null;

            if (File.Exists(_storageFilePath))
            {
                try
                {
                    var fileInfo = new FileInfo(_storageFilePath);
                    if (fileInfo.Length > 0)
                    {
                        string json = await File.ReadAllTextAsync(_storageFilePath, cancellationToken);
                        using var doc = JsonDocument.Parse(json);
                        if (doc.RootElement.TryGetProperty("passwordHash", out var hashProp))
                        {
                            parsedHash = hashProp.GetString();
                        }
                    }
                }
                catch
                {
                    // קובץ ראשי פגום — ננסה לשחזר מקובץ הגיבוי
                }
            }

            // שחזור מקובץ .bak אם הקובץ הראשי פגום או ריק
            if (string.IsNullOrEmpty(parsedHash) && File.Exists(bakPath))
            {
                try
                {
                    var bakInfo = new FileInfo(bakPath);
                    if (bakInfo.Length > 0)
                    {
                        string bakJson = await File.ReadAllTextAsync(bakPath, cancellationToken);
                        using var doc = JsonDocument.Parse(bakJson);
                        if (doc.RootElement.TryGetProperty("passwordHash", out var hashProp))
                        {
                            parsedHash = hashProp.GetString();
                            if (!string.IsNullOrEmpty(parsedHash))
                            {
                                try { File.Copy(bakPath, _storageFilePath, overwrite: true); } catch { }
                            }
                        }
                    }
                }
                catch { }
            }

            if (!string.IsNullOrEmpty(parsedHash))
            {
                _cachedHash = parsedHash;
            }
            else
            {
                // אתחול ברירת מחדל בטוח אם הקובץ לא קיים עדיין או אם שני הקבצים פגומים
                _cachedHash = FolderPasswordService.HashPassword(DefaultInitialPassword);
                await SaveToFileAsync(_cachedHash, cancellationToken);
            }

            _isLoaded = true;
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task SaveToFileAsync(string hash, CancellationToken cancellationToken)
    {
        string? dir = Path.GetDirectoryName(_storageFilePath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }

        string bakPath = _storageFilePath + ".bak";
        if (File.Exists(_storageFilePath))
        {
            try
            {
                var fileInfo = new FileInfo(_storageFilePath);
                if (fileInfo.Length > 0)
                {
                    File.Copy(_storageFilePath, bakPath, overwrite: true);
                }
            }
            catch { }
        }

        var data = new { passwordHash = hash, updatedAt = DateTimeOffset.UtcNow };
        string json = JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true });
        string tempPath = _storageFilePath + ".tmp";
        await File.WriteAllTextAsync(tempPath, json, cancellationToken);
        File.Move(tempPath, _storageFilePath, overwrite: true);
    }
}
