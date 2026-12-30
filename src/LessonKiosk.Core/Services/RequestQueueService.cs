using System.Text.Json;
using LessonKiosk.Core.Constants;
using LessonKiosk.Core.Extensibility;
using LessonKiosk.Core.Models;

namespace LessonKiosk.Core.Services;

/// <summary>
/// מימוש שירות תור הבקשות להוספת שיעור חדש.
/// </summary>
public class RequestQueueService : IRequestQueueService
{
    private static HashSet<string> SupportedAudioExtensions => AudioConstants.SupportedAudioExtensions;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private readonly ILogService _logService;
    private readonly IFolderPasswordService _passwordService;
    private readonly INoiseReductionEngine _noiseReductionEngine;
    private readonly IDuplicateDetectionService _duplicateService;
    private readonly IFileCopyService? _fileCopyService;
    private readonly string _pendingDirectory;
    private readonly ILessonsPathProvider _pathProvider;
    private string _lessonsRootDirectory => _pathProvider.CurrentLessonsRoot;
    private readonly string _metadataFilePath;

    private readonly SemaphoreSlim _lock = new(1, 1);
    private Dictionary<string, PendingRequest> _requests = new(StringComparer.OrdinalIgnoreCase);
    private bool _isLoaded;

    public RequestQueueService(
        ILogService logService,
        IFolderPasswordService passwordService,
        INoiseReductionEngine? noiseReductionEngine = null,
        IDuplicateDetectionService? duplicateService = null,
        string? pendingDirectory = null,
        ILessonsPathProvider? pathProvider = null,
        IFileCopyService? fileCopyService = null)
    {
        _logService = logService ?? throw new ArgumentNullException(nameof(logService));
        _passwordService = passwordService ?? throw new ArgumentNullException(nameof(passwordService));
        _noiseReductionEngine = noiseReductionEngine ?? new NullNoiseReductionEngine();
        _duplicateService = duplicateService ?? new DuplicateDetectionService();
        _fileCopyService = fileCopyService;

        _pendingDirectory = pendingDirectory ?? AppDataPaths.GetDefaultPendingDirectory();
        _pathProvider = pathProvider ?? new SimpleLessonsPathProvider(AppDataPaths.GetDefaultLessonsDirectory());
        _metadataFilePath = Path.Combine(_pendingDirectory, "requests.json");
    }

    public RequestQueueService(
        ILogService logService,
        IFolderPasswordService passwordService,
        INoiseReductionEngine? noiseReductionEngine = null,
        IDuplicateDetectionService? duplicateService = null,
        string? pendingDirectory = null,
        string? lessonsRootDirectory = null,
        IFileCopyService? fileCopyService = null)
        : this(
            logService,
            passwordService,
            noiseReductionEngine,
            duplicateService,
            pendingDirectory,
            new SimpleLessonsPathProvider(lessonsRootDirectory ?? AppDataPaths.GetDefaultLessonsDirectory()),
            fileCopyService)
    {
    }

    /// <inheritdoc />
    public async Task<PendingRequest> SubmitRequestAsync(
        string sourceFilePath,
        string studentName,
        string? note = null,
        string? requestedTargetFolderPath = null,
        string? lessonName = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceFilePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(studentName);

        if (!File.Exists(sourceFilePath))
        {
            throw new FileNotFoundException($"קובץ המקור להוספה אינו קיים: {sourceFilePath}", sourceFilePath);
        }

        var fileInfo = new FileInfo(sourceFilePath);

        // וידוא העלאת קבצי שמע בלבד (סעיף 7.1 באפיון)
        if (!SupportedAudioExtensions.Contains(fileInfo.Extension))
        {
            throw new InvalidOperationException($"ניתן להעלות קובצי שמע בלבד ({string.Join(", ", SupportedAudioExtensions)}). הקובץ '{fileInfo.Name}' נדחה.");
        }

        EnsurePendingDirectoryExists();
        await EnsureLoadedAsync(cancellationToken);

        string requestId = Guid.NewGuid().ToString("N");
        string safeFileName = $"{requestId}_{Path.GetFileName(sourceFilePath)}";
        string pendingFilePath = Path.Combine(_pendingDirectory, safeFileName);

        string effectiveLessonName = !string.IsNullOrWhiteSpace(lessonName)
            ? lessonName.Trim()
            : Path.GetFileNameWithoutExtension(fileInfo.Name);

        // העתקת הקובץ לתיקיית Pending הפנימית המאובטחת דרך מנוע ההעתקה האחוד
        try
        {
            if (_fileCopyService != null)
            {
                await _fileCopyService.CopySingleFileAsync(sourceFilePath, pendingFilePath, effectiveLessonName, cancellationToken);
            }
            else
            {
                await using var sourceStream = new FileStream(sourceFilePath, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, true);
                await using var targetStream = new FileStream(pendingFilePath, FileMode.Create, FileAccess.Write, FileShare.None, 64 * 1024, true);
                await sourceStream.CopyToAsync(targetStream, cancellationToken);
            }
        }
        catch
        {
            if (File.Exists(pendingFilePath))
            {
                try { File.Delete(pendingFilePath); } catch { }
            }
            throw;
        }

        var request = new PendingRequest
        {
            Id = requestId,
            LessonName = effectiveLessonName,
            StudentName = studentName.Trim(),
            Note = note?.Trim(),
            RequestedTargetFolderPath = requestedTargetFolderPath?.Trim().Replace('\\', '/').Trim('/'),
            OriginalFileName = fileInfo.Name,
            PendingFilePath = pendingFilePath,
            FileSizeBytes = fileInfo.Length,
            SubmittedAt = DateTimeOffset.UtcNow,
            Status = RequestStatus.Pending
        };

        await _lock.WaitAsync(cancellationToken);
        try
        {
            _requests[request.Id] = request;
            await SaveMetadataAsync(cancellationToken);
        }
        finally
        {
            _lock.Release();
        }

        await _logService.RecordRequestSubmittedAsync(request, cancellationToken);
        return request;
    }

    /// <inheritdoc />
    public async Task<PendingRequest> ApproveRequestAsync(
        string requestId,
        string? overrideTargetFolderPath = null,
        string? adminPassword = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(requestId);

        await EnsureLoadedAsync(cancellationToken);

        PendingRequest request;
        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (!_requests.TryGetValue(requestId, out var req))
            {
                throw new KeyNotFoundException($"בקשה עם מזהה '{requestId}' לא נמצאה.");
            }

            if (req.Status != RequestStatus.Pending)
            {
                throw new InvalidOperationException($"הבקשה אינה במצב ממתין (סטטוס נוכחי: {req.Status}).");
            }

            request = req;
        }
        finally
        {
            _lock.Release();
        }

        // קביעת תיקיית היעד הסופית (אם המנהל בחר יעד חלופי, או יעד מבוקש, או תיקיית ברירת מחדל)
        string targetFolderRelative = overrideTargetFolderPath
            ?? request.RequestedTargetFolderPath
            ?? string.Empty;

        targetFolderRelative = targetFolderRelative.Replace('\\', '/').Trim('/');

        // אכיפת Invariant: בדיקת הרשאת סיסמה על תיקיית היעד לפני העברת הקובץ!
        await _passwordService.EnsureAuthorizedAsync(targetFolderRelative, adminPassword, cancellationToken);

        string finalTargetDir = string.IsNullOrEmpty(targetFolderRelative)
            ? _lessonsRootDirectory
            : Path.Combine(_lessonsRootDirectory, targetFolderRelative.Replace('/', Path.DirectorySeparatorChar));

        ValidateInsideLessonsRoot(finalTargetDir);

        // יצירת שם ייחודי במידה וקובץ באותו שם כבר קיים בתיקיית היעד (שימוש בשם השיעור או בשם הקובץ המקורי)
        string ext = Path.GetExtension(request.OriginalFileName);
        string lessonFileName = !string.IsNullOrWhiteSpace(request.LessonName)
            ? (request.LessonName.EndsWith(ext, StringComparison.OrdinalIgnoreCase) ? request.LessonName : $"{request.LessonName}{ext}")
            : request.OriginalFileName;

        foreach (char c in Path.GetInvalidFileNameChars())
        {
            lessonFileName = lessonFileName.Replace(c, '_');
        }

        string destinationCandidate = Path.Combine(finalTargetDir, lessonFileName);
        string finalDestinationPath;

        // אם הקובץ לא קיים ב-pending, בודקים אם כבר הועבר בהצלחה ליעד בניסיון קודם שקרס לפני שמירת מטא-דאטה
        if (!File.Exists(request.PendingFilePath))
        {
            if (!string.IsNullOrEmpty(request.FinalTargetPath) && File.Exists(request.FinalTargetPath))
            {
                finalDestinationPath = request.FinalTargetPath;
            }
            else if (File.Exists(destinationCandidate))
            {
                finalDestinationPath = destinationCandidate;
            }
            else
            {
                throw new FileNotFoundException($"קובץ הבקשה הזמני לא נמצא בדיסק: {request.PendingFilePath}");
            }
        }
        else
        {
            if (!Directory.Exists(finalTargetDir))
            {
                Directory.CreateDirectory(finalTargetDir);
            }

            // הפעלת Hook להסרת רעשים במידה ומוגדרת עבור התיקייה (סעיף 10 באפיון)
            string fileToMove = request.PendingFilePath;
            if (_noiseReductionEngine.IsEnabledForFolder(targetFolderRelative))
            {
                fileToMove = await _noiseReductionEngine.ProcessAsync(request.PendingFilePath);
            }

            finalDestinationPath = _duplicateService.GenerateUniqueFilePath(destinationCandidate);
            File.Move(fileToMove, finalDestinationPath, overwrite: false);

            // אם היה קובץ זמני שעבר עיבוד רעשים ונשאר קובץ ה-Pending המקורי, מנקים אותו
            if (!fileToMove.Equals(request.PendingFilePath, StringComparison.OrdinalIgnoreCase) && File.Exists(request.PendingFilePath))
            {
                try { File.Delete(request.PendingFilePath); } catch { }
            }
        }

        await _lock.WaitAsync(cancellationToken);
        try
        {
            request.Status = RequestStatus.Approved;
            request.ReviewedAt = DateTimeOffset.UtcNow;
            request.FinalTargetPath = finalDestinationPath;

            await SaveMetadataAsync(cancellationToken);
        }
        finally
        {
            _lock.Release();
        }

        await _logService.RecordRequestReviewedAsync(request, approved: true, cancellationToken);
        return request;
    }

    /// <inheritdoc />
    public async Task<PendingRequest> RejectRequestAsync(string requestId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(requestId);

        await EnsureLoadedAsync(cancellationToken);

        PendingRequest request;
        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (!_requests.TryGetValue(requestId, out var req))
            {
                throw new KeyNotFoundException($"בקשה עם מזהה '{requestId}' לא נמצאה.");
            }

            if (req.Status != RequestStatus.Pending)
            {
                throw new InvalidOperationException($"הבקשה אינה במצב ממתין (סטטוס נוכחי: {req.Status}).");
            }

            request = req;

            // מחיקת הקובץ מתיקיית ה-pending
            if (File.Exists(request.PendingFilePath))
            {
                try
                {
                    File.Delete(request.PendingFilePath);
                }
                catch
                {
                    // התעלמות משגיאות מחיקה
                }
            }

            request.Status = RequestStatus.Rejected;
            request.ReviewedAt = DateTimeOffset.UtcNow;

            await SaveMetadataAsync(cancellationToken);
        }
        finally
        {
            _lock.Release();
        }

        await _logService.RecordRequestReviewedAsync(request, approved: false, cancellationToken);
        return request;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<PendingRequest>> GetPendingRequestsAsync(CancellationToken cancellationToken = default)
    {
        await EnsureLoadedAsync(cancellationToken);

        await _lock.WaitAsync(cancellationToken);
        try
        {
            return _requests.Values
                .Where(r => r.Status == RequestStatus.Pending)
                .OrderByDescending(r => r.SubmittedAt)
                .ToList();
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<PendingRequest>> GetAllRequestsAsync(CancellationToken cancellationToken = default)
    {
        await EnsureLoadedAsync(cancellationToken);

        await _lock.WaitAsync(cancellationToken);
        try
        {
            return _requests.Values
                .OrderByDescending(r => r.SubmittedAt)
                .ToList();
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <inheritdoc />
    public async Task<PendingRequest?> GetRequestAsync(string requestId, CancellationToken cancellationToken = default)
    {
        await EnsureLoadedAsync(cancellationToken);

        await _lock.WaitAsync(cancellationToken);
        try
        {
            _requests.TryGetValue(requestId, out var request);
            return request;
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

            string bakPath = _metadataFilePath + ".bak";
            bool loadedFromPrimary = false;

            if (File.Exists(_metadataFilePath))
            {
                try
                {
                    string json = await File.ReadAllTextAsync(_metadataFilePath, cancellationToken);
                    var data = JsonSerializer.Deserialize<Dictionary<string, PendingRequest>>(json, JsonOptions);
                    if (data != null)
                    {
                        _requests = new Dictionary<string, PendingRequest>(data, StringComparer.OrdinalIgnoreCase);
                        loadedFromPrimary = true;
                    }
                }
                catch (JsonException)
                {
                    // קובץ ראשי פגום - ננסה שחזור מקובץ הגיבוי
                }
            }

            if (!loadedFromPrimary)
            {
                if (File.Exists(bakPath))
                {
                    try
                    {
                        string bakJson = await File.ReadAllTextAsync(bakPath, cancellationToken);
                        var data = JsonSerializer.Deserialize<Dictionary<string, PendingRequest>>(bakJson, JsonOptions);
                        _requests = data != null
                            ? new Dictionary<string, PendingRequest>(data, StringComparer.OrdinalIgnoreCase)
                            : new Dictionary<string, PendingRequest>(StringComparer.OrdinalIgnoreCase);
                    }
                    catch
                    {
                        _requests = new Dictionary<string, PendingRequest>(StringComparer.OrdinalIgnoreCase);
                    }
                }
                else
                {
                    _requests = new Dictionary<string, PendingRequest>(StringComparer.OrdinalIgnoreCase);
                }
            }

            _isLoaded = true;
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task SaveMetadataAsync(CancellationToken cancellationToken)
    {
        EnsurePendingDirectoryExists();
        string json = JsonSerializer.Serialize(_requests, JsonOptions);
        string tempPath = _metadataFilePath + ".tmp";
        string bakPath = _metadataFilePath + ".bak";

        await File.WriteAllTextAsync(tempPath, json, cancellationToken);

        if (File.Exists(_metadataFilePath))
        {
            try
            {
                File.Copy(_metadataFilePath, bakPath, overwrite: true);
            }
            catch
            {
                // גיבוי בשיטת Best Effort
            }
        }

        File.Move(tempPath, _metadataFilePath, overwrite: true);
    }

    private void EnsurePendingDirectoryExists()
    {
        if (!Directory.Exists(_pendingDirectory))
        {
            Directory.CreateDirectory(_pendingDirectory);
        }
    }

    private void ValidateInsideLessonsRoot(string fullPath)
    {
        string normalizedTarget = Path.GetFullPath(fullPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string normalizedLessonsRoot = Path.GetFullPath(_lessonsRootDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (!normalizedTarget.StartsWith(normalizedLessonsRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) &&
            !normalizedTarget.Equals(normalizedLessonsRoot, StringComparison.OrdinalIgnoreCase))
        {
            throw new UnauthorizedAccessException("חריגת הרשאה: מותר להעביר שיעורים מאושרים אך ורק לתוך ספריית השיעורים.");
        }
    }
}
