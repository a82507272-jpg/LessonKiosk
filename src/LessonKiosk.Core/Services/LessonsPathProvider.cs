using LessonKiosk.Core.Models;

namespace LessonKiosk.Core.Services;

/// <summary>
/// שירות לניהול והספקת נתיב ספריית השיעורים הראשית במערכת.
/// שומר את הנתיב בקובץ התצורה config.json, מסנכרן את סיסמאות התיקיות
/// ומודיע לכלל רכיבי המערכת בעת שינוי נתיב השורש.
/// </summary>
public class LessonsPathProvider : ILessonsPathProvider
{
    private readonly IConfigService _configService;
    private readonly IFolderPasswordService _folderPasswordService;
    private readonly ILogService? _logService;
    private readonly string _defaultLessonsRoot;
    private readonly SemaphoreSlim _lock = new(1, 1);

    private volatile string _currentLessonsRoot;

    public string CurrentLessonsRoot => _currentLessonsRoot;

    public event Action<string>? LessonsRootChanged;

    public LessonsPathProvider(
        IConfigService configService,
        IFolderPasswordService folderPasswordService,
        string? defaultLessonsRoot = null,
        ILogService? logService = null,
        string? configFilePath = null)
    {
        _configService = configService ?? throw new ArgumentNullException(nameof(configService));
        _folderPasswordService = folderPasswordService ?? throw new ArgumentNullException(nameof(folderPasswordService));
        _logService = logService;
        _defaultLessonsRoot = !string.IsNullOrWhiteSpace(defaultLessonsRoot)
            ? Path.GetFullPath(defaultLessonsRoot)
            : Path.GetFullPath(AppDataPaths.GetDefaultLessonsDirectory());

        // טעינה ראשונית ישירה מקובץ התצורה ללא sync-over-async כדי למנוע קיפאון ב-UI Thread
        string initialRoot = _defaultLessonsRoot;
        string cfgPath = configFilePath ?? _configService.ConfigFilePath;
        try
        {
            if (File.Exists(cfgPath))
            {
                string json = File.ReadAllText(cfgPath);
                using var doc = System.Text.Json.JsonDocument.Parse(json);
                if (doc.RootElement.TryGetProperty("LessonsRootPath", out var prop) ||
                    doc.RootElement.TryGetProperty("lessonsRootPath", out prop))
                {
                    string? configured = prop.GetString();
                    if (!string.IsNullOrWhiteSpace(configured) &&
                        (string.IsNullOrWhiteSpace(defaultLessonsRoot) || configFilePath != null || cfgPath != AppDataPaths.GetDefaultConfigPath("config.json")))
                    {
                        initialRoot = Path.GetFullPath(configured);
                    }
                }
            }
        }
        catch
        {
            initialRoot = _defaultLessonsRoot;
        }

        _currentLessonsRoot = initialRoot;
        EnsureDirectoryExists(_currentLessonsRoot);
    }

    /// <inheritdoc />
    public async Task<LessonsRootUpdateResult> UpdateLessonsRootAsync(string newRootPath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(newRootPath))
        {
            return new LessonsRootUpdateResult
            {
                Success = false,
                ErrorMessage = "נתיב ספריית השיעורים אינו יכול להיות ריק."
            };
        }

        string normalizedNewRoot;
        try
        {
            normalizedNewRoot = Path.GetFullPath(newRootPath.Trim());
        }
        catch (Exception ex)
        {
            return new LessonsRootUpdateResult
            {
                Success = false,
                ErrorMessage = $"נתיב לא חוקי: {ex.Message}"
            };
        }

        await _lock.WaitAsync(cancellationToken);
        try
        {
            string oldRoot = _currentLessonsRoot;

            if (oldRoot.Equals(normalizedNewRoot, StringComparison.OrdinalIgnoreCase))
            {
                return new LessonsRootUpdateResult
                {
                    Success = true,
                    PreviousRoot = oldRoot,
                    NewRoot = normalizedNewRoot,
                    PasswordsPreserved = 0,
                    PasswordsRemapped = 0,
                    PasswordsRemoved = 0
                };
            }

            // וידוא או יצירת ספריית היעד
            EnsureDirectoryExists(normalizedNewRoot);

            // עדכון סיסמאות התיקיות
            var (preserved, remapped, removed) = await _folderPasswordService.UpdateLessonsRootAsync(oldRoot, normalizedNewRoot, cancellationToken);

            // שמירת הנתיב החדש בתצורה
            var config = await _configService.GetConfigAsync(cancellationToken);
            config.LessonsRootPath = normalizedNewRoot;
            await _configService.UpdateConfigAsync(config, cancellationToken);

            _currentLessonsRoot = normalizedNewRoot;

            // רישום ליומן המערכת (Audit Log)
            if (_logService != null)
            {
                await _logService.RecordAdminSessionAsync(
                    action: "UpdateLessonsRoot",
                    details: $"נתיב ספריית השיעורים הראשית עודכן מ-'{oldRoot}' ל-'{normalizedNewRoot}'. סיסמאות שנשמרו: {preserved}, הותאמו: {remapped}, הוסרו: {removed}.",
                    cancellationToken: cancellationToken);
            }

            // הודעה לכל המאזינים
            LessonsRootChanged?.Invoke(normalizedNewRoot);

            return new LessonsRootUpdateResult
            {
                Success = true,
                PreviousRoot = oldRoot,
                NewRoot = normalizedNewRoot,
                PasswordsPreserved = preserved,
                PasswordsRemapped = remapped,
                PasswordsRemoved = removed
            };
        }
        catch (Exception ex)
        {
            return new LessonsRootUpdateResult
            {
                Success = false,
                ErrorMessage = $"שגיאה בעדכון ספריית השיעורים: {ex.Message}"
            };
        }
        finally
        {
            _lock.Release();
        }
    }

    private static void EnsureDirectoryExists(string dirPath)
    {
        if (!Directory.Exists(dirPath))
        {
            Directory.CreateDirectory(dirPath);
        }
    }
}
