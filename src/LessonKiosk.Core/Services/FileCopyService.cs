using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using LessonKiosk.Core.Exceptions;
using LessonKiosk.Core.Models;

namespace LessonKiosk.Core.Services;

/// <summary>
/// מימוש שירות העתקת שיעורים לכונני USB באופן א-סינכרוני, מקבילי ולא חוסם.
/// כולל כתיבה אטומית (.tmp/.partial), נעילות קבצים יעד, Ledger מקום פנוי,
/// טיפול בכפילויות, אכיפת סיסמאות והתאוששות מתקלות.
/// </summary>
public class FileCopyService : IFileCopyService
{
    private const int BufferSizeBytes = 128 * 1024; // 128 KB buffer for fast sequential USB write

    private readonly IFreeSpaceCalculator _freeSpaceCalculator;
    private readonly IDestinationLockRegistry _lockRegistry;
    private readonly IDuplicateDetectionService _duplicateService;
    private readonly IFolderPasswordService _passwordService;
    private readonly ICopyRecoveryService _recoveryService;
    private readonly ILessonsPathProvider _pathProvider;
    private string _lessonsRootDirectory => _pathProvider.CurrentLessonsRoot;

    private const int MaxCompletedJobsToRetain = 10;
    private readonly ConcurrentDictionary<string, CopyJob> _jobs = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, CancellationTokenSource> _cancellationSources = new(StringComparer.OrdinalIgnoreCase);

    internal int TrackedJobsCount => _jobs.Count;

    public event EventHandler<CopyProgress>? ProgressChanged;
    public event EventHandler<CopyJob>? JobCompleted;

    private readonly IConfigService? _configService;
    private readonly ILogService? _logService;

    public FileCopyService(
        IFreeSpaceCalculator freeSpaceCalculator,
        IDestinationLockRegistry lockRegistry,
        IDuplicateDetectionService duplicateService,
        IFolderPasswordService passwordService,
        ICopyRecoveryService recoveryService,
        ILessonsPathProvider pathProvider,
        IConfigService? configService = null,
        ILogService? logService = null)
    {
        _freeSpaceCalculator = freeSpaceCalculator ?? throw new ArgumentNullException(nameof(freeSpaceCalculator));
        _lockRegistry = lockRegistry ?? throw new ArgumentNullException(nameof(lockRegistry));
        _duplicateService = duplicateService ?? throw new ArgumentNullException(nameof(duplicateService));
        _passwordService = passwordService ?? throw new ArgumentNullException(nameof(passwordService));
        _recoveryService = recoveryService ?? throw new ArgumentNullException(nameof(recoveryService));
        _pathProvider = pathProvider ?? throw new ArgumentNullException(nameof(pathProvider));
        _configService = configService;
        _logService = logService;
    }

    public FileCopyService(
        IFreeSpaceCalculator freeSpaceCalculator,
        IDestinationLockRegistry lockRegistry,
        IDuplicateDetectionService duplicateService,
        IFolderPasswordService passwordService,
        ICopyRecoveryService recoveryService,
        string? lessonsRootDirectory = null,
        IConfigService? configService = null,
        ILogService? logService = null)
        : this(
            freeSpaceCalculator,
            lockRegistry,
            duplicateService,
            passwordService,
            recoveryService,
            new SimpleLessonsPathProvider(lessonsRootDirectory ?? AppDataPaths.GetDefaultLessonsDirectory()),
            configService,
            logService)
    {
    }

    /// <inheritdoc />
    public async Task<CopyJob> StartCopyJobAsync(
        string targetDrive,
        IReadOnlyList<(string SourcePath, string RelativeDestinationPath)> files,
        string? folderPassword = null,
        DuplicateAction duplicateAction = DuplicateAction.Overwrite,
        IProgress<CopyProgress>? progress = null,
        IReadOnlyDictionary<string, string>? folderPasswords = null,
        string? destinationFolder = null,
        string? allowedSourceRoot = null,
        string? overrideManagedDestFolderName = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(targetDrive);
        if (files == null || files.Count == 0)
        {
            throw new ArgumentException("רשימת הקבצים להעתקה ריקה.", nameof(files));
        }

        bool hasCustomSourceRoot = !string.IsNullOrWhiteSpace(allowedSourceRoot);
        string effectiveSourceRoot = hasCustomSourceRoot
            ? Path.GetFullPath(allowedSourceRoot!)
            : _lessonsRootDirectory;

        string managedDestFolder = await ResolveDestinationFolderAsync(targetDrive, overrideManagedDestFolderName);
        string destFolder = managedDestFolder;

        if (!string.IsNullOrWhiteSpace(destinationFolder))
        {
            string normTarget = Path.GetFullPath(destinationFolder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string normManaged = Path.GetFullPath(managedDestFolder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            if (!normTarget.Equals(normManaged, StringComparison.OrdinalIgnoreCase) &&
                !normTarget.StartsWith(normManaged + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                throw new UnauthorizedAccessException("חריגת הרשאה: יעד ההעתקה חייב להיות בתוך תיקיית היעד המורשית ב-USB.");
            }

            if (!Directory.Exists(normTarget))
            {
                Directory.CreateDirectory(normTarget);
            }
            destFolder = normTarget;
        }

        string managedName = Path.GetFileName(managedDestFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        string folderName = Path.GetFileName(destFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));

        // בניית פריטי העבודה
        var items = new List<CopyFileItem>();
        foreach (var (src, relDest) in files)
        {
            string fullSource = Path.IsPathRooted(src)
                ? Path.GetFullPath(src)
                : Path.GetFullPath(Path.Combine(effectiveSourceRoot, src.Replace('/', Path.DirectorySeparatorChar)));

            ValidateSourceInsideRoot(fullSource, effectiveSourceRoot);

            if (!File.Exists(fullSource))
            {
                throw new FileNotFoundException($"קובץ המקור לא נמצא: {src}", fullSource);
            }

            if (!hasCustomSourceRoot)
            {
                // אכיפת Invariant: בדיקת הרשאת סיסמה על תיקיית המקור לפני יציאה לדרך
                string relativeSourceDir = GetRelativeDirectory(fullSource);
                if (_configService != null)
                {
                    var cfg = await _configService.GetConfigAsync();
                    if (cfg.BlockProtectedFoldersAccess && await _passwordService.IsFolderProtectedAsync(relativeSourceDir))
                    {
                        throw new UnauthorizedFolderAccessException(relativeSourceDir);
                    }
                }
                string? pwdToUse = ResolvePassword(relativeSourceDir, fullSource, folderPasswords) ?? folderPassword;
                await _passwordService.EnsureAuthorizedAsync(relativeSourceDir, pwdToUse);
            }

            var fileInfo = new FileInfo(fullSource);
            string cleanRelDest = relDest.Replace('/', Path.DirectorySeparatorChar).TrimStart(Path.DirectorySeparatorChar);

            // מניעת כפילות אם הנתיב היחסי כבר מתחיל בשם תיקיית היעד המנוהלת או תיקיית היעד הנבחרת
            if (!string.IsNullOrEmpty(managedName))
            {
                string managedPrefix = managedName + Path.DirectorySeparatorChar;
                if (cleanRelDest.StartsWith(managedPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    cleanRelDest = cleanRelDest[managedPrefix.Length..];
                }
                else if (cleanRelDest.Equals(managedName, StringComparison.OrdinalIgnoreCase))
                {
                    cleanRelDest = Path.GetFileName(fullSource);
                }
            }

            if (!string.IsNullOrEmpty(folderName) && !folderName.Equals(managedName, StringComparison.OrdinalIgnoreCase))
            {
                string folderPrefix = folderName + Path.DirectorySeparatorChar;
                if (cleanRelDest.StartsWith(folderPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    cleanRelDest = cleanRelDest[folderPrefix.Length..];
                }
                else if (cleanRelDest.Equals(folderName, StringComparison.OrdinalIgnoreCase))
                {
                    cleanRelDest = Path.GetFileName(fullSource);
                }
            }

            string fullDest = Path.GetFullPath(Path.Combine(destFolder, cleanRelDest));
            string normManagedDest = Path.GetFullPath(managedDestFolder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (!fullDest.StartsWith(normManagedDest + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) &&
                !fullDest.Equals(normManagedDest, StringComparison.OrdinalIgnoreCase))
            {
                throw new UnauthorizedAccessException("חריגת הרשאה: יעד ההעתקה של הקובץ חייב להיות בתוך תיקיית השיעורים שהועתקו ב-USB.");
            }

            items.Add(new CopyFileItem
            {
                SourcePath = fullSource,
                RelativeDestinationPath = cleanRelDest,
                DestinationPath = fullDest,
                SizeBytes = fileInfo.Length,
                Status = CopyFileStatus.Pending
            });
        }

        string normalizedTargetDrive = targetDrive.Trim();
        if (!normalizedTargetDrive.EndsWith(Path.DirectorySeparatorChar) && !normalizedTargetDrive.EndsWith(Path.AltDirectorySeparatorChar))
        {
            normalizedTargetDrive += Path.DirectorySeparatorChar;
        }

        var job = new CopyJob
        {
            TargetDrive = normalizedTargetDrive,
            DestinationFolder = destFolder,
            Items = items,
            Status = CopyJobStatus.Queued,
            CreatedAt = DateTimeOffset.UtcNow
        };

        // בדיקת שטח ורישום בספר ההחזקות (Ledger)
        long totalBytes = job.TotalBytes;
        bool reserved = _freeSpaceCalculator.TryReserveSpace(targetDrive, job.Id, totalBytes);
        if (!reserved)
        {
            throw new InvalidOperationException($"אין מספיק שטח פנוי זמין בכונן {targetDrive} עבור עבודה זו (נדרשים {job.TotalBytes} בתים).");
        }

        try
        {
            var cts = new CancellationTokenSource();
            _jobs[job.Id] = job;
            _cancellationSources[job.Id] = cts;

            // הפעלת ההעתקה ברקע באופן לא חוסם (Non-blocking) עם הגנה מפני קריסות Task
            _ = _logService?.WriteLogAsync(new LogEntry
            {
                Category = LogCategory.System,
                Action = "CopyJobStarted",
                Message = $"החלה העתקת {job.TotalFiles} קבצים לכונן {job.TargetDrive}",
                Details = new Dictionary<string, string>
                {
                    ["jobId"] = job.Id,
                    ["targetDrive"] = job.TargetDrive,
                    ["totalFiles"] = job.TotalFiles.ToString(),
                    ["totalBytes"] = job.TotalBytes.ToString()
                }
            });

            _ = Task.Run(() => ExecuteCopyJobAsync(job, duplicateAction, progress, cts.Token))
                .ContinueWith(t =>
                {
                    if (t.IsFaulted && t.Exception != null)
                    {
                        job.Status = CopyJobStatus.Faulted;
                        job.ErrorMessage = t.Exception.InnerException?.Message ?? t.Exception.Message;
                        job.CompletedAt = DateTimeOffset.UtcNow;
                        _freeSpaceCalculator.ReleaseSpace(targetDrive, job.Id);
                        _cancellationSources.TryRemove(job.Id, out _);

                        _ = _logService?.WriteLogAsync(new LogEntry
                        {
                            Category = LogCategory.System,
                            Severity = LogSeverity.Error,
                            Action = "CopyJobFaulted",
                            Message = $"קריסת משימת העתקה: {job.ErrorMessage}",
                            Details = new Dictionary<string, string>
                            {
                                ["jobId"] = job.Id,
                                ["error"] = t.Exception.ToString()
                            }
                        });

                        try
                        {
                            JobCompleted?.Invoke(this, job);
                        }
                        catch { }
                    }
                }, TaskContinuationOptions.OnlyOnFaulted);

            return job;
        }
        catch
        {
            _freeSpaceCalculator.ReleaseSpace(targetDrive, job.Id);
            _cancellationSources.TryRemove(job.Id, out _);
            _jobs.TryRemove(job.Id, out _);
            throw;
        }
    }

    /// <inheritdoc />
    public async Task<CopyJob> StartCopyFolderJobAsync(
        string sourceFolderPath,
        string targetDrive,
        string relativeTargetRoot = "",
        string? folderPassword = null,
        DuplicateAction duplicateAction = DuplicateAction.Overwrite,
        IProgress<CopyProgress>? progress = null)
    {
        string fullSourceDir = Path.IsPathRooted(sourceFolderPath)
            ? Path.GetFullPath(sourceFolderPath)
            : Path.GetFullPath(Path.Combine(_lessonsRootDirectory, sourceFolderPath.Replace('/', Path.DirectorySeparatorChar)));

        ValidateSourceInsideLessonsRoot(fullSourceDir);

        if (!Directory.Exists(fullSourceDir))
        {
            throw new DirectoryNotFoundException($"תיקיית המקור לא נמצאה: {sourceFolderPath}");
        }

        // אכיפת Invariant: בדיקת הרשאת סיסמה
        string relDir = GetRelativeDirectory(fullSourceDir);
        AppDesignConfig? cfg = null;
        if (_configService != null)
        {
            cfg = await _configService.GetConfigAsync();
            if (cfg.BlockProtectedFoldersAccess && await _passwordService.IsFolderProtectedAsync(relDir))
            {
                throw new UnauthorizedFolderAccessException(relDir);
            }
        }
        await _passwordService.EnsureAuthorizedAsync(relDir, folderPassword);

        var dirInfo = new DirectoryInfo(fullSourceDir);
        var filesToCopy = new List<(string SourcePath, string RelativeDestinationPath)>();

        foreach (var file in EnumerateFilesSafe(dirInfo))
        {
            if (file.Attributes.HasFlag(FileAttributes.Hidden) || file.Name.StartsWith('.'))
                continue;

            string fileRelDir = GetRelativeDirectory(file.FullName);
            if (!string.Equals(fileRelDir, relDir, StringComparison.OrdinalIgnoreCase))
            {
                if (await _passwordService.IsFolderProtectedAsync(fileRelDir))
                {
                    if (cfg != null && cfg.BlockProtectedFoldersAccess)
                    {
                        continue;
                    }
                    bool authorized = await _passwordService.VerifyPasswordAsync(fileRelDir, folderPassword);
                    if (!authorized)
                    {
                        continue;
                    }
                }
            }

            string relativeFromSource = Path.GetRelativePath(fullSourceDir, file.FullName);
            string relDest = string.IsNullOrEmpty(relativeTargetRoot)
                ? Path.Combine(dirInfo.Name, relativeFromSource)
                : Path.Combine(relativeTargetRoot, dirInfo.Name, relativeFromSource);

            filesToCopy.Add((file.FullName, relDest));
        }

        if (filesToCopy.Count == 0)
        {
            throw new InvalidOperationException("לא נמצאו קבצים מורשים להעתקה");
        }

        return await StartCopyJobAsync(targetDrive, filesToCopy, folderPassword, duplicateAction, progress);
    }

    private static IEnumerable<FileInfo> EnumerateFilesSafe(DirectoryInfo rootDir)
    {
        var stack = new Stack<DirectoryInfo>();
        stack.Push(rootDir);

        while (stack.Count > 0)
        {
            var current = stack.Pop();
            IEnumerable<FileInfo>? files = null;
            try
            {
                files = current.EnumerateFiles();
            }
            catch (UnauthorizedAccessException) { }
            catch (DirectoryNotFoundException) { }

            if (files != null)
            {
                foreach (var f in files)
                {
                    yield return f;
                }
            }

            IEnumerable<DirectoryInfo>? subDirs = null;
            try
            {
                subDirs = current.EnumerateDirectories();
            }
            catch (UnauthorizedAccessException) { }
            catch (DirectoryNotFoundException) { }

            if (subDirs != null)
            {
                foreach (var d in subDirs)
                {
                    if (d.Attributes.HasFlag(FileAttributes.ReparsePoint) ||
                        d.Attributes.HasFlag(FileAttributes.Hidden) ||
                        d.Name.StartsWith('.'))
                    {
                        continue;
                    }
                    stack.Push(d);
                }
            }
        }
    }

    /// <inheritdoc />
    public bool CancelJob(string jobId)
    {
        if (_cancellationSources.TryGetValue(jobId, out var cts))
        {
            cts.Cancel();
            return true;
        }
        return false;
    }

    /// <inheritdoc />
    public IReadOnlyList<CopyJob> GetActiveJobs()
    {
        return _jobs.Values.Where(j => j.IsActive).ToList();
    }

    /// <inheritdoc />
    public CopyJob? GetJob(string jobId)
    {
        _jobs.TryGetValue(jobId, out var job);
        return job;
    }

    /// <inheritdoc />
    public async Task<CopyJob> AppendFilesToJobAsync(
        string? jobId,
        string targetDrive,
        IReadOnlyList<(string SourcePath, string RelativeDestinationPath)> files,
        string? folderPassword = null,
        IReadOnlyDictionary<string, string>? folderPasswords = null,
        string? destinationFolder = null,
        DuplicateAction duplicateAction = DuplicateAction.Overwrite,
        string? allowedSourceRoot = null,
        string? overrideManagedDestFolderName = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(targetDrive);
        if (files == null || files.Count == 0)
        {
            throw new ArgumentException("רשימת הקבצים להעתקה ריקה.", nameof(files));
        }

        CopyJob? existingJob = null;
        if (!string.IsNullOrWhiteSpace(jobId) && _jobs.TryGetValue(jobId, out var foundJob) && foundJob.IsActive)
        {
            existingJob = foundJob;
        }

        // אם אין עבודה פעילה קיימת - יוצרים עבודה חדשה
        if (existingJob == null)
        {
            return await StartCopyJobAsync(targetDrive, files, folderPassword, duplicateAction, null, folderPasswords, destinationFolder, allowedSourceRoot, overrideManagedDestFolderName);
        }

        bool hasCustomSourceRoot = !string.IsNullOrWhiteSpace(allowedSourceRoot);
        string effectiveSourceRoot = hasCustomSourceRoot
            ? Path.GetFullPath(allowedSourceRoot!)
            : _lessonsRootDirectory;

        string managedDestFolder = await ResolveDestinationFolderAsync(targetDrive, overrideManagedDestFolderName);
        string destFolder = managedDestFolder;

        string? targetCustomDest = !string.IsNullOrWhiteSpace(destinationFolder)
            ? destinationFolder
            : existingJob.DestinationFolder;

        if (!string.IsNullOrWhiteSpace(targetCustomDest))
        {
            string normTarget = Path.GetFullPath(targetCustomDest).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string normManaged = Path.GetFullPath(managedDestFolder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            if (!normTarget.Equals(normManaged, StringComparison.OrdinalIgnoreCase) &&
                !normTarget.StartsWith(normManaged + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                throw new UnauthorizedAccessException("חריגת הרשאה: יעד ההעתקה חייב להיות בתוך תיקיית היעד המורשית ב-USB.");
            }

            if (!Directory.Exists(normTarget))
            {
                Directory.CreateDirectory(normTarget);
            }
            destFolder = normTarget;
        }

        string managedName = Path.GetFileName(managedDestFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        string folderName = Path.GetFileName(destFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));

        var newItems = new List<CopyFileItem>();
        foreach (var (src, relDest) in files)
        {
            string fullSource = Path.IsPathRooted(src)
                ? Path.GetFullPath(src)
                : Path.GetFullPath(Path.Combine(effectiveSourceRoot, src.Replace('/', Path.DirectorySeparatorChar)));

            ValidateSourceInsideRoot(fullSource, effectiveSourceRoot);

            if (!File.Exists(fullSource))
            {
                throw new FileNotFoundException($"קובץ המקור לא נמצא: {src}", fullSource);
            }

            if (!hasCustomSourceRoot)
            {
                string relativeSourceDir = GetRelativeDirectory(fullSource);
                if (_configService != null)
                {
                    var cfg = await _configService.GetConfigAsync();
                    if (cfg.BlockProtectedFoldersAccess && await _passwordService.IsFolderProtectedAsync(relativeSourceDir))
                    {
                        throw new UnauthorizedFolderAccessException(relativeSourceDir);
                    }
                }
                string? pwdToUse = ResolvePassword(relativeSourceDir, fullSource, folderPasswords) ?? folderPassword;
                await _passwordService.EnsureAuthorizedAsync(relativeSourceDir, pwdToUse);
            }

            var fileInfo = new FileInfo(fullSource);
            string cleanRelDest = relDest.Replace('/', Path.DirectorySeparatorChar).TrimStart(Path.DirectorySeparatorChar);

            if (!string.IsNullOrEmpty(managedName))
            {
                string managedPrefix = managedName + Path.DirectorySeparatorChar;
                if (cleanRelDest.StartsWith(managedPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    cleanRelDest = cleanRelDest[managedPrefix.Length..];
                }
                else if (cleanRelDest.Equals(managedName, StringComparison.OrdinalIgnoreCase))
                {
                    cleanRelDest = Path.GetFileName(fullSource);
                }
            }

            if (!string.IsNullOrEmpty(folderName) && !folderName.Equals(managedName, StringComparison.OrdinalIgnoreCase))
            {
                string folderPrefix = folderName + Path.DirectorySeparatorChar;
                if (cleanRelDest.StartsWith(folderPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    cleanRelDest = cleanRelDest[folderPrefix.Length..];
                }
                else if (cleanRelDest.Equals(folderName, StringComparison.OrdinalIgnoreCase))
                {
                    cleanRelDest = Path.GetFileName(fullSource);
                }
            }

            string fullDest = Path.GetFullPath(Path.Combine(destFolder, cleanRelDest));
            string normManagedDest = Path.GetFullPath(managedDestFolder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (!fullDest.StartsWith(normManagedDest + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) &&
                !fullDest.Equals(normManagedDest, StringComparison.OrdinalIgnoreCase))
            {
                throw new UnauthorizedAccessException("חריגת הרשאה: יעד ההעתקה של הקובץ חייב להיות בתוך תיקיית השיעורים שהועתקו ב-USB.");
            }

            newItems.Add(new CopyFileItem
            {
                SourcePath = fullSource,
                RelativeDestinationPath = cleanRelDest,
                DestinationPath = fullDest,
                SizeBytes = fileInfo.Length,
                Status = CopyFileStatus.Pending
            });
        }

        long additionalBytes = newItems.Sum(i => i.SizeBytes);

        // בדיקת שטח ורישום בספר ההחזקות (Ledger) עבור הבתים הנוספים
        bool reserved = _freeSpaceCalculator.TryReserveSpace(targetDrive, existingJob.Id, additionalBytes);
        if (!reserved)
        {
            throw new InvalidOperationException($"אין מספיק שטח פנוי זמין בכונן {targetDrive} עבור הוספת קבצים אלו (נדרשים {additionalBytes} בתים).");
        }

        bool needNewJob = false;
        lock (existingJob.SyncRoot)
        {
            if (!existingJob.IsActive)
            {
                needNewJob = true;
            }
            else
            {
                existingJob.AddItems(newItems);
            }
        }

        if (needNewJob)
        {
            _freeSpaceCalculator.ReleaseSpace(targetDrive, existingJob.Id);
            return await StartCopyJobAsync(targetDrive, files, folderPassword, duplicateAction, null, folderPasswords, destinationFolder, allowedSourceRoot, overrideManagedDestFolderName);
        }

        _ = _logService?.WriteLogAsync(new LogEntry
        {
            Category = LogCategory.System,
            Action = "CopyJobFilesAppended",
            Message = $"נוספו {newItems.Count} קבצים לעבודת העתקה {existingJob.Id}",
            Details = new Dictionary<string, string>
            {
                ["jobId"] = existingJob.Id,
                ["addedFiles"] = newItems.Count.ToString(),
                ["addedBytes"] = additionalBytes.ToString(),
                ["totalFiles"] = existingJob.TotalFiles.ToString(),
                ["totalBytes"] = existingJob.TotalBytes.ToString()
            }
        });

        // עדכון התקדמות מיידי כדי שה-UI יציג את כמות הקבצים והבתים המעודכנת
        NotifyProgress(existingJob, newItems.FirstOrDefault(), existingJob.FilesCompleted + 1, 0, $"{newItems.Count} קבצים נוספו להעתקה", null);

        return existingJob;
    }

    private async Task ExecuteCopyJobAsync(
        CopyJob job,
        DuplicateAction duplicateAction,
        IProgress<CopyProgress>? progress,
        CancellationToken cancellationToken)
    {
        job.Status = CopyJobStatus.Running;
        job.StartedAt = DateTimeOffset.UtcNow;

        NotifyProgress(job, job.Items.FirstOrDefault(), 1, 0, "מתחיל העתקה...", progress);

        string tempJobDir = Path.Combine(job.TargetDrive, ".tmp", job.Id);
        Directory.CreateDirectory(tempJobDir);

        var stopwatch = Stopwatch.StartNew();
        var speedTracker = new RollingSpeedTracker(windowSeconds: 3.5);
        long currentSpeedBytesPerSec = 0;

        try
        {
            for (int i = 0; ; i++)
            {
                CopyFileItem? item;
                lock (job.SyncRoot)
                {
                    item = job.GetItem(i);
                    if (item == null)
                    {
                        // כל הפריטים בתור טופלו - קביעת סטטוס סופי בתוך הנעילה
                        if (cancellationToken.IsCancellationRequested)
                        {
                            job.Status = CopyJobStatus.Cancelled;
                        }
                        else if (job.FilesFailed > 0 && job.FilesCompleted > 0)
                        {
                            job.Status = CopyJobStatus.CompletedWithErrors;
                            job.ErrorMessage = string.Join("; ", job.Items
                                .Where(it => it.Status == CopyFileStatus.Failed && !string.IsNullOrEmpty(it.ErrorMessage))
                                .Select(it => it.ErrorMessage)
                                .Distinct());
                        }
                        else if (job.FilesFailed > 0 && job.FilesCompleted == 0)
                        {
                            job.Status = CopyJobStatus.Faulted;
                            job.ErrorMessage = string.Join("; ", job.Items
                                .Where(it => it.Status == CopyFileStatus.Failed && !string.IsNullOrEmpty(it.ErrorMessage))
                                .Select(it => it.ErrorMessage)
                                .Distinct());
                        }
                        else
                        {
                            job.Status = CopyJobStatus.Completed;
                        }
                        job.CompletedAt = DateTimeOffset.UtcNow;
                        break;
                    }
                }

                if (cancellationToken.IsCancellationRequested)
                {
                    lock (job.SyncRoot)
                    {
                        for (int k = i; k < job.Items.Count; k++)
                        {
                            if (job.Items[k].Status == CopyFileStatus.Pending)
                            {
                                job.Items[k].Status = CopyFileStatus.Failed;
                                job.Items[k].ErrorMessage = "העבודה בוטלה ע\"י המשתמש.";
                            }
                        }
                    }
                    break;
                }

                item.Status = CopyFileStatus.Copying;
                NotifyProgress(job, item, i + 1, currentSpeedBytesPerSec, null, progress);

                string tempPartialPath = Path.Combine(tempJobDir, $"{Path.GetFileName(item.SourcePath)}.partial");

                // רכישת נעילת קובץ היעד (IDestinationLockRegistry)
                IDisposable fileLock = await _lockRegistry.AcquireLockAsync(item.DestinationPath, cancellationToken);

                try
                {
                    // בדיקת כפילויות (DuplicateDetectionService)
                    var dupResult = await _duplicateService.CheckDuplicateAsync(item.SourcePath, item.DestinationPath, cancellationToken);
                    string finalDestination = item.DestinationPath;

                    if (dupResult.Exists)
                    {
                        if (duplicateAction == DuplicateAction.Skip)
                        {
                            item.Status = CopyFileStatus.Skipped;
                            item.BytesTransferred = item.SizeBytes; // נחשב כהושלם לצורך Ledger
                            NotifyProgress(job, item, i + 1, currentSpeedBytesPerSec, "קובץ קיים - דולג", progress);
                            continue;
                        }
                        else if (duplicateAction == DuplicateAction.KeepBoth)
                        {
                            // שחרור נעילה על קובץ היעד המקורי ורכישת נעילה בלעדית על השם החלופי החדש
                            fileLock.Dispose();

                            while (true)
                            {
                                finalDestination = _duplicateService.GenerateUniqueFilePath(item.DestinationPath);
                                fileLock = await _lockRegistry.AcquireLockAsync(finalDestination, cancellationToken);
                                if (!File.Exists(finalDestination))
                                {
                                    break;
                                }
                                fileLock.Dispose();
                            }

                            item.DestinationPath = finalDestination;
                        }
                    }

                    // העתקה לקובץ זמני עם דיווח התקדמות
                    await CopyFileWithProgressAsync(
                        sourcePath: item.SourcePath,
                        tempPath: tempPartialPath,
                        item: item,
                        job: job,
                        fileIndex: i + 1,
                        stopwatch: stopwatch,
                        speedTracker: speedTracker,
                        onSpeedUpdate: (speed) => currentSpeedBytesPerSec = speed,
                        progress: progress,
                        cancellationToken: cancellationToken);

                    // ווידוא תקינות גודל הקובץ הזמני
                    var tempInfo = new FileInfo(tempPartialPath);
                    if (tempInfo.Length != item.SizeBytes)
                    {
                        throw new IOException($"שגיאת תקינות בהעתקה: גודל הקובץ הזמני ({tempInfo.Length}) אינו תואם למקור ({item.SizeBytes}).");
                    }

                    // יצירת תיקיית היעד במידת הצורך
                    string? targetDir = Path.GetDirectoryName(finalDestination);
                    if (!string.IsNullOrEmpty(targetDir) && !Directory.Exists(targetDir))
                    {
                        Directory.CreateDirectory(targetDir);
                    }

                    if (File.Exists(finalDestination))
                    {
                        var attrs = File.GetAttributes(finalDestination);
                        if (attrs.HasFlag(FileAttributes.ReadOnly))
                        {
                            File.SetAttributes(finalDestination, attrs & ~FileAttributes.ReadOnly);
                        }
                    }

                    // ביצוע File.Move אטומי מהקובץ הזמני ליעד הסופי עם מנגנון גיבוי (Copy+Delete)
                    try
                    {
                        File.Move(tempPartialPath, finalDestination, overwrite: true);
                    }
                    catch (IOException)
                    {
                        File.Copy(tempPartialPath, finalDestination, overwrite: true);
                        File.Delete(tempPartialPath);
                    }

                    item.Status = CopyFileStatus.Completed;
                    item.BytesTransferred = item.SizeBytes;
                }
                catch (OperationCanceledException)
                {
                    item.Status = CopyFileStatus.Failed;
                    item.ErrorMessage = "העבודה בוטלה.";
                    CleanPartialFile(tempPartialPath);
                    throw;
                }
                catch (Exception ex)
                {
                    // כשל ברמת קובץ בודד - אינו מפיל את כל העבודה (סעיף 8 באפיון)
                    string friendlyError = FormatFriendlyIoErrorMessage(ex, job.TargetDrive);
                    item.Status = CopyFileStatus.Failed;
                    item.ErrorMessage = friendlyError;
                    CleanPartialFile(tempPartialPath);

                    _ = _logService?.WriteLogAsync(new LogEntry
                    {
                        Category = LogCategory.System,
                        Severity = LogSeverity.Error,
                        Action = "CopyFileFailed",
                        Message = $"כשל בהעתקת קובץ {item.SourcePath}: {friendlyError}",
                        Details = new Dictionary<string, string>
                        {
                            ["jobId"] = job.Id,
                            ["sourcePath"] = item.SourcePath,
                            ["destinationPath"] = item.DestinationPath,
                            ["error"] = ex.ToString()
                        }
                    });

                    // בדיקה האם הכונן נותק לחלוטין mid-job
                    if (IsDriveDisconnectedException(ex, job.TargetDrive))
                    {
                        lock (job.SyncRoot)
                        {
                            for (int nextIdx = i + 1; nextIdx < job.Items.Count; nextIdx++)
                            {
                                if (job.Items[nextIdx].Status == CopyFileStatus.Pending)
                                {
                                    job.Items[nextIdx].Status = CopyFileStatus.Failed;
                                    job.Items[nextIdx].ErrorMessage = friendlyError;
                                }
                            }
                        }
                        NotifyProgress(job, item, i + 1, currentSpeedBytesPerSec, null, progress);
                        break;
                    }
                }
                finally
                {
                    fileLock.Dispose();

                    // עדכון ספר ההחזקות: הפחתת שטח הקבצים שכבר הושלמו או נכשלו
                    long remainingBytesToCopy = job.GetRemainingPendingBytes();
                    _freeSpaceCalculator.UpdateReservedSpace(job.TargetDrive, job.Id, remainingBytesToCopy);
                }

                NotifyProgress(job, item, i + 1, currentSpeedBytesPerSec, null, progress);
            }
        }
        catch (OperationCanceledException)
        {
            job.Status = CopyJobStatus.Cancelled;
        }
        catch (Exception ex)
        {
            job.Status = CopyJobStatus.Faulted;
            job.ErrorMessage = ex.Message;
        }
        finally
        {
            job.CompletedAt = DateTimeOffset.UtcNow;

            // שחרור מלא של השטח השמור ב-Ledger
            _freeSpaceCalculator.ReleaseSpace(job.TargetDrive, job.Id);

            // ניקוי תיקיית ה-tmp של העבודה
            await _recoveryService.CleanJobTempFolderAsync(job.TargetDrive, job.Id, CancellationToken.None);

            _cancellationSources.TryRemove(job.Id, out _);

            _ = _logService?.WriteLogAsync(new LogEntry
            {
                Category = LogCategory.System,
                Severity = job.Status == CopyJobStatus.Faulted ? LogSeverity.Error : LogSeverity.Info,
                Action = "CopyJobCompleted",
                Message = $"סיום העתקה: {job.FilesCompleted} הצליחו, {job.FilesFailed} נכשלו (סטטוס: {job.Status})",
                Details = new Dictionary<string, string>
                {
                    ["jobId"] = job.Id,
                    ["status"] = job.Status.ToString(),
                    ["filesCompleted"] = job.FilesCompleted.ToString(),
                    ["filesFailed"] = job.FilesFailed.ToString(),
                    ["errorMessage"] = job.ErrorMessage ?? string.Empty
                }
            });

            CopyFileItem? lastItem;
            lock (job.SyncRoot)
            {
                lastItem = job.Items.LastOrDefault();
            }
            NotifyProgress(job, lastItem, job.TotalFiles, 0, "העבודה הסתיימה", progress);

            try
            {
                JobCompleted?.Invoke(this, job);
            }
            catch { }

            TrimCompletedJobs();
        }
    }

    private void TrimCompletedJobs()
    {
        var completedJobs = _jobs.Values
            .Where(j => !j.IsActive && j.CompletedAt != null)
            .OrderByDescending(j => j.CompletedAt)
            .ToList();

        if (completedJobs.Count > MaxCompletedJobsToRetain)
        {
            var toRemove = completedJobs.Skip(MaxCompletedJobsToRetain);
            foreach (var job in toRemove)
            {
                _jobs.TryRemove(job.Id, out _);
            }
        }
    }

    private async Task CopyFileWithProgressAsync(
        string sourcePath,
        string tempPath,
        CopyFileItem item,
        CopyJob job,
        int fileIndex,
        Stopwatch stopwatch,
        RollingSpeedTracker speedTracker,
        Action<long> onSpeedUpdate,
        IProgress<CopyProgress>? progress,
        CancellationToken cancellationToken)
    {
        byte[] buffer = new byte[BufferSizeBytes];
        long fileTransferred = 0;
        long lastTicks = stopwatch.ElapsedTicks;

        await using var sourceStream = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSizeBytes, true);
        await using var tempStream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, BufferSizeBytes, true);

        int bytesRead;
        while ((bytesRead = await sourceStream.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken)) > 0)
        {
            await tempStream.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken);
            fileTransferred += bytesRead;
            item.BytesTransferred = fileTransferred;

            // חישוב מהירות תקופתי על בסיס ממוצע נע של השניות האחרונות (כל 80ms או בהשלמת הקובץ)
            long currentTicks = stopwatch.ElapsedTicks;
            double elapsedSeconds = (double)(currentTicks - lastTicks) / Stopwatch.Frequency;
            if (elapsedSeconds >= 0.08 || fileTransferred >= item.SizeBytes)
            {
                long speed = speedTracker.Update(currentTicks, job.BytesTransferred);
                onSpeedUpdate(speed);

                lastTicks = currentTicks;

                NotifyProgress(job, item, fileIndex, speed, null, progress);
            }
        }

        await tempStream.FlushAsync(cancellationToken);
        tempStream.Flush(flushToDisk: true);

        if (OperatingSystem.IsWindows() && !tempStream.SafeFileHandle.IsInvalid && !tempStream.SafeFileHandle.IsClosed)
        {
            try
            {
                FlushFileBuffers(tempStream.SafeFileHandle);
            }
            catch { }
        }

        item.BytesTransferred = item.SizeBytes;
        long finalSpeed = speedTracker.Update(stopwatch.ElapsedTicks, job.BytesTransferred);
        onSpeedUpdate(finalSpeed);
        NotifyProgress(job, item, fileIndex, finalSpeed, null, progress);
    }

    private void NotifyProgress(
        CopyJob job,
        CopyFileItem? currentItem,
        int fileIndex,
        long speedBytesPerSec,
        string? message,
        IProgress<CopyProgress>? progress)
    {
        var progressUpdate = new CopyProgress
        {
            JobId = job.Id,
            Status = job.Status,
            CopyMode = "download",
            CurrentFileName = currentItem != null ? Path.GetFileName(currentItem.SourcePath) : string.Empty,
            CurrentFileIndex = fileIndex,
            TotalFiles = job.TotalFiles,
            CurrentFileBytesTransferred = currentItem?.BytesTransferred ?? 0,
            CurrentFileTotalBytes = currentItem?.SizeBytes ?? 0,
            TotalBytesTransferred = job.BytesTransferred,
            TotalBytes = job.TotalBytes,
            BytesPerSecond = speedBytesPerSec,
            Message = message
        };

        try
        {
            progress?.Report(progressUpdate);
        }
        catch { }

        try
        {
            ProgressChanged?.Invoke(this, progressUpdate);
        }
        catch { }
    }

    private string GetRelativeDirectory(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return string.Empty;

        string dir = Directory.Exists(path) ? path : (Path.GetDirectoryName(path) ?? string.Empty);
        if (!string.IsNullOrEmpty(_lessonsRootDirectory) &&
            dir.StartsWith(_lessonsRootDirectory, StringComparison.OrdinalIgnoreCase))
        {
            dir = dir[_lessonsRootDirectory.Length..];
        }
        else
        {
            return string.Empty;
        }

        return dir.Replace('\\', '/').Trim('/');
    }

    private static string? ResolvePassword(string relativeDir, string fullSourcePath, IReadOnlyDictionary<string, string>? folderPasswords)
    {
        if (folderPasswords == null || folderPasswords.Count == 0) return null;

        string normalized = relativeDir.Replace('\\', '/').Trim('/');
        if (folderPasswords.TryGetValue(normalized, out var pwd) && !string.IsNullOrEmpty(pwd))
            return pwd;

        if (folderPasswords.TryGetValue(fullSourcePath, out var filePwd) && !string.IsNullOrEmpty(filePwd))
            return filePwd;

        string current = normalized;
        while (!string.IsNullOrEmpty(current))
        {
            if (folderPasswords.TryGetValue(current, out var parentPwd) && !string.IsNullOrEmpty(parentPwd))
                return parentPwd;

            int lastSlash = current.LastIndexOf('/');
            if (lastSlash == -1) break;
            current = current[..lastSlash];
        }

        if (folderPasswords.TryGetValue(string.Empty, out var rootPwd) && !string.IsNullOrEmpty(rootPwd))
            return rootPwd;

        return null;
    }

    private void ValidateSourceInsideLessonsRoot(string fullPath)
    {
        ValidateSourceInsideRoot(fullPath, _lessonsRootDirectory);
    }

    private static void ValidateSourceInsideRoot(string fullPath, string allowedRoot)
    {
        string normalizedTarget = Path.GetFullPath(fullPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string normalizedRoot = Path.GetFullPath(allowedRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (!normalizedTarget.StartsWith(normalizedRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) &&
            !normalizedTarget.Equals(normalizedRoot, StringComparison.OrdinalIgnoreCase))
        {
            throw new UnauthorizedAccessException("חריגת הרשאה: מותר להעתיק קבצים אך ורק מתוך ספריית המקור המורשית.");
        }
    }

    private static void CleanPartialFile(string partialPath)
    {
        try
        {
            if (File.Exists(partialPath))
            {
                File.Delete(partialPath);
            }
        }
        catch
        {
            // התעלמות משגיאות ניקוי
        }
    }

    /// <inheritdoc />
    public Task<string> ResolveDestinationFolderAsync(string targetDrive, CancellationToken cancellationToken = default)
    {
        return ResolveDestinationFolderAsync(targetDrive, overrideDestFolderName: null, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<string> ResolveDestinationFolderAsync(
        string targetDrive,
        string? overrideDestFolderName,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(targetDrive);
        string folderName = "שיעורים שהועתקו";
        if (!string.IsNullOrWhiteSpace(overrideDestFolderName))
        {
            folderName = overrideDestFolderName.Trim();
        }
        else if (_configService != null)
        {
            var config = await _configService.GetConfigAsync(cancellationToken);
            if (!string.IsNullOrWhiteSpace(config.DestinationFolderName))
            {
                folderName = config.DestinationFolderName.Trim();
            }
        }

        string root = targetDrive.Trim();
        if (!root.EndsWith(Path.DirectorySeparatorChar) && !root.EndsWith(Path.AltDirectorySeparatorChar))
        {
            root += Path.DirectorySeparatorChar;
        }

        string fullPath = Path.GetFullPath(Path.Combine(root, folderName));
        string normRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (!fullPath.StartsWith(normRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            throw new UnauthorizedAccessException("חריגת הרשאה: שם תיקיית היעד ב-USB אינו תקין.");
        }

        if (!Directory.Exists(fullPath))
        {
            Directory.CreateDirectory(fullPath);
        }

        return fullPath;
    }

    /// <inheritdoc />
    public Task<string> ResolveDestinationFolderAsync(UsbDriveInfo driveInfo, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(driveInfo);
        return ResolveDestinationFolderAsync(driveInfo.DriveLetter, cancellationToken);
    }

    /// <inheritdoc />
    public async Task CopySingleFileAsync(
        string sourceFilePath,
        string destinationFilePath,
        string? displayFileName = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceFilePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationFilePath);

        if (!File.Exists(sourceFilePath))
        {
            throw new FileNotFoundException($"קובץ המקור להעתקה אינו קיים: {sourceFilePath}", sourceFilePath);
        }

        var sourceInfo = new FileInfo(sourceFilePath);
        long fileSize = sourceInfo.Length;
        string effectiveName = !string.IsNullOrWhiteSpace(displayFileName)
            ? displayFileName
            : sourceInfo.Name;

        string jobId = $"req_{Guid.NewGuid():N}";
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _cancellationSources[jobId] = cts;

        string? destDir = Path.GetDirectoryName(destinationFilePath);
        if (!string.IsNullOrEmpty(destDir) && !Directory.Exists(destDir))
        {
            Directory.CreateDirectory(destDir);
        }

        string destDrive = Path.GetPathRoot(Path.GetFullPath(destinationFilePath)) ?? string.Empty;
        bool reserved = _freeSpaceCalculator.TryReserveSpace(destDrive, jobId, fileSize);
        if (!reserved)
        {
            throw new InvalidOperationException($"אין מספיק שטח פנוי זמין בכונן {destDrive} עבור העלאת הקובץ (נדרשים {fileSize} בתים).");
        }

        string tempJobDir = Path.Combine(destDrive, ".tmp", jobId);
        string tempPartialPath = Path.Combine(tempJobDir, $"{Path.GetFileName(destinationFilePath)}.partial");

        var stopwatch = Stopwatch.StartNew();
        var speedTracker = new RollingSpeedTracker(windowSeconds: 3.5);
        long lastTicks = stopwatch.ElapsedTicks;
        long currentSpeedBytesPerSec = 0;
        long fileTransferred = 0;

        void ReportProgress(long transferred, long speed, CopyJobStatus status, string? message)
        {
            var update = new CopyProgress
            {
                JobId = jobId,
                Status = status,
                CopyMode = "upload",
                CurrentFileName = effectiveName,
                CurrentFileIndex = 1,
                TotalFiles = 1,
                CurrentFileBytesTransferred = transferred,
                CurrentFileTotalBytes = fileSize,
                TotalBytesTransferred = transferred,
                TotalBytes = fileSize,
                BytesPerSecond = speed,
                Message = message
            };

            try
            {
                ProgressChanged?.Invoke(this, update);
            }
            catch { }
        }

        byte[] buffer = new byte[BufferSizeBytes];

        try
        {
            using var fileLock = await _lockRegistry.AcquireLockAsync(destinationFilePath, cts.Token);

            try
            {
                Directory.CreateDirectory(tempJobDir);
            }
            catch
            {
                tempJobDir = Path.Combine(destDir ?? Path.GetTempPath(), ".tmp", jobId);
                Directory.CreateDirectory(tempJobDir);
                tempPartialPath = Path.Combine(tempJobDir, $"{Path.GetFileName(destinationFilePath)}.partial");
            }

            ReportProgress(0, 0, CopyJobStatus.Running, "מתחיל העלאה...");
            await using (var sourceStream = new FileStream(sourceFilePath, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSizeBytes, true))
            await using (var tempStream = new FileStream(tempPartialPath, FileMode.Create, FileAccess.Write, FileShare.None, BufferSizeBytes, true))
            {
                int bytesRead;
                while ((bytesRead = await sourceStream.ReadAsync(buffer.AsMemory(0, buffer.Length), cts.Token)) > 0)
                {
                    await tempStream.WriteAsync(buffer.AsMemory(0, bytesRead), cts.Token);
                    fileTransferred += bytesRead;

                    long currentTicks = stopwatch.ElapsedTicks;
                    double elapsedSeconds = (double)(currentTicks - lastTicks) / Stopwatch.Frequency;
                    if (elapsedSeconds >= 0.08 || fileTransferred >= fileSize)
                    {
                        currentSpeedBytesPerSec = speedTracker.Update(currentTicks, fileTransferred);
                        lastTicks = currentTicks;

                        ReportProgress(fileTransferred, currentSpeedBytesPerSec, CopyJobStatus.Running, null);
                    }
                }

                await tempStream.FlushAsync(cts.Token);
                tempStream.Flush(flushToDisk: true);

                if (OperatingSystem.IsWindows() && !tempStream.SafeFileHandle.IsInvalid && !tempStream.SafeFileHandle.IsClosed)
                {
                    try
                    {
                        FlushFileBuffers(tempStream.SafeFileHandle);
                    }
                    catch { }
                }
            }

            if (File.Exists(destinationFilePath))
            {
                File.Delete(destinationFilePath);
            }
            try
            {
                File.Move(tempPartialPath, destinationFilePath, overwrite: true);
            }
            catch (IOException)
            {
                File.Copy(tempPartialPath, destinationFilePath, overwrite: true);
                File.Delete(tempPartialPath);
            }

            ReportProgress(fileSize, 0, CopyJobStatus.Completed, "ההעלאה הושלמה בהצלחה");
        }
        catch (OperationCanceledException)
        {
            CleanPartialFile(tempPartialPath);
            ReportProgress(fileTransferred, 0, CopyJobStatus.Cancelled, "ההעלאה בוטלה");
            throw;
        }
        catch (Exception ex)
        {
            CleanPartialFile(tempPartialPath);
            ReportProgress(fileTransferred, 0, CopyJobStatus.Faulted, ex.Message);
            throw;
        }
        finally
        {
            _freeSpaceCalculator.ReleaseSpace(destDrive, jobId);
            await _recoveryService.CleanJobTempFolderAsync(destDrive, jobId, CancellationToken.None);
            try
            {
                if (Directory.Exists(tempJobDir))
                {
                    Directory.Delete(tempJobDir, recursive: true);
                }
            }
            catch { }

            _cancellationSources.TryRemove(jobId, out _);
        }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool FlushFileBuffers(SafeFileHandle hFile);

    private static string FormatFriendlyIoErrorMessage(Exception ex, string targetDrive)
    {
        if (!Directory.Exists(targetDrive))
        {
            return "ההתקן נותק או אינו זמין (נא לחבר מחדש את כונן ה-USB)";
        }

        if (ex is IOException ioEx)
        {
            int hr = ioEx.HResult;
            // ERROR_WRITE_PROTECT = 19 (0x80070013)
            if (hr == unchecked((int)0x80070013))
            {
                return "התקן ה-USB מוגן מפני כתיבה (Read-Only) או נעול ע\"י מתג חומרה";
            }
            // ERROR_DISK_FULL = 112 (0x80070070) or ERROR_HANDLE_DISK_FULL = 39 (0x80070027)
            if (hr == unchecked((int)0x80070070) || hr == unchecked((int)0x80070027))
            {
                return "אין מספיק מקום פנוי בכונן ה-USB להשלמת ההעתקה";
            }
            // ERROR_DEVICE_NOT_CONNECTED = 1167 (0x8007048F), ERROR_NOT_READY = 21 (0x80070015), ERROR_DEV_NOT_EXIST = 55 (0x80070037)
            if (hr == unchecked((int)0x8007048F) || hr == unchecked((int)0x80070015) || hr == unchecked((int)0x80070037))
            {
                return "ההתקן נותק או אינו זמין (נא לחבר מחדש את כונן ה-USB)";
            }
        }

        if (ex is UnauthorizedAccessException)
        {
            return "הגישה לכונן ה-USB נדחתה או שההתקן מוגן מפני כתיבה";
        }

        return ex.Message;
    }

    private static bool IsDriveDisconnectedException(Exception ex, string targetDrive)
    {
        if (!Directory.Exists(targetDrive))
        {
            return true;
        }

        if (ex is IOException ioEx)
        {
            int hr = ioEx.HResult;
            if (hr == unchecked((int)0x8007048F) || hr == unchecked((int)0x80070015) || hr == unchecked((int)0x80070037))
            {
                return true;
            }
        }

        return false;
    }
}
