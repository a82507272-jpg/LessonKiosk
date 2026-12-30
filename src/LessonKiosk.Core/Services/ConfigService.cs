using System.Text.Json;
using LessonKiosk.Core.Models;

namespace LessonKiosk.Core.Services;

/// <summary>
/// מימוש שירות ניהול הגדרות תצורה מקומיות.
/// </summary>
public class ConfigService : IConfigService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly string _configFilePath;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private AppDesignConfig? _cachedConfig;

    public ConfigService(string? configFilePath = null)
    {
        _configFilePath = configFilePath ?? AppDataPaths.GetDefaultConfigPath("config.json");
    }

    /// <inheritdoc />
    public string ConfigFilePath => _configFilePath;

    /// <inheritdoc />
    /// <remarks>
    /// התצורה נשמרת בזיכרון (In-Memory Cache) לאחר הטעינה הראשונה.
    /// עדכונים שבוצעו דרך <see cref="UpdateConfigAsync"/> מעדכנים את ה-Cache מיידית.
    /// במידה והקובץ בדיסק נערך באופן חיצוני, ניתן לקרוא ל-<see cref="InvalidateCache"/> כדי לטעון מחדש.
    /// </remarks>
    public async Task<AppDesignConfig> GetConfigAsync(CancellationToken cancellationToken = default)
    {
        if (_cachedConfig != null)
            return _cachedConfig;

        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (_cachedConfig != null)
                return _cachedConfig;

            string bakPath = _configFilePath + ".bak";
            AppDesignConfig? config = null;

            if (File.Exists(_configFilePath))
            {
                try
                {
                    var fileInfo = new FileInfo(_configFilePath);
                    if (fileInfo.Length > 0)
                    {
                        string json = await File.ReadAllTextAsync(_configFilePath, cancellationToken);
                        config = JsonSerializer.Deserialize<AppDesignConfig>(json, JsonOptions);
                    }
                }
                catch
                {
                    // קובץ פגום — ננסה לשחזר מהגיבוי
                }
            }

            // שחזור מקובץ .bak אם הקובץ הראשי לא קיים או פגום
            if (config == null && File.Exists(bakPath))
            {
                try
                {
                    var bakInfo = new FileInfo(bakPath);
                    if (bakInfo.Length > 0)
                    {
                        string bakJson = await File.ReadAllTextAsync(bakPath, cancellationToken);
                        config = JsonSerializer.Deserialize<AppDesignConfig>(bakJson, JsonOptions);
                        if (config != null)
                        {
                            try
                            {
                                File.Copy(bakPath, _configFilePath, overwrite: true);
                            }
                            catch { }
                        }
                    }
                }
                catch { }
            }

            if (config != null)
            {
                if (config.LogoPath == "../shared/assets/crest.png" || config.LogoPath == "shared/assets/crest.png" || config.LogoPath == "assets/crest.png")
                {
                    config.LogoPath = "/assets/crest.png";
                }
                _cachedConfig = config;
            }
            else
            {
                _cachedConfig = new AppDesignConfig();
                await SaveConfigInternalAsync(_cachedConfig, cancellationToken);
            }

            return _cachedConfig;
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <inheritdoc />
    public void InvalidateCache()
    {
        _lock.Wait();
        try
        {
            _cachedConfig = null;
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <inheritdoc />
    public async Task UpdateConfigAsync(AppDesignConfig config, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(config);

        await _lock.WaitAsync(cancellationToken);
        try
        {
            _cachedConfig = config;
            await SaveConfigInternalAsync(config, cancellationToken);
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <inheritdoc />
    public async Task<bool> IsNoiseReductionEnabledForFolderAsync(string folderPath, CancellationToken cancellationToken = default)
    {
        var config = await GetConfigAsync(cancellationToken);
        if (config.NoiseReductionFolders == null || config.NoiseReductionFolders.Count == 0)
            return false;

        string normalized = folderPath.Trim().Replace('\\', '/').Trim('/');

        string current = normalized;
        while (!string.IsNullOrEmpty(current))
        {
            if (config.NoiseReductionFolders.Any(f => f.Trim().Replace('\\', '/').Trim('/').Equals(current, StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }

            int lastSlash = current.LastIndexOf('/');
            current = lastSlash > 0 ? current[..lastSlash] : string.Empty;
        }

        return false;
    }

    private async Task SaveConfigInternalAsync(AppDesignConfig config, CancellationToken cancellationToken)
    {
        string? dir = Path.GetDirectoryName(_configFilePath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }

        string bakPath = _configFilePath + ".bak";
        if (File.Exists(_configFilePath))
        {
            try
            {
                var currentInfo = new FileInfo(_configFilePath);
                if (currentInfo.Length > 0)
                {
                    File.Copy(_configFilePath, bakPath, overwrite: true);
                }
            }
            catch { }
        }

        string json = JsonSerializer.Serialize(config, JsonOptions);
        string tempPath = _configFilePath + ".tmp";
        await File.WriteAllTextAsync(tempPath, json, cancellationToken);
        File.Move(tempPath, _configFilePath, overwrite: true);
    }
}
