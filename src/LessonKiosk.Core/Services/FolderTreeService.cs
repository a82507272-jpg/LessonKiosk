using System.Text.Json;
using LessonKiosk.Core.Constants;
using LessonKiosk.Core.Exceptions;
using LessonKiosk.Core.Models;
using LessonKiosk.Core.Utilities;

namespace LessonKiosk.Core.Services;

/// <summary>
/// מימוש שירות סריקת עץ התיקיות של שיעורי השמע בעומק משתנה.
/// מבטיח אכיפת הרשאות סיסמה ברמת ה-Core (Backend Invariant) בכל גישה לתוכן קבצים.
/// </summary>
public class FolderTreeService : IFolderTreeService, IDisposable
{
    private static HashSet<string> SupportedAudioExtensions => AudioConstants.SupportedAudioExtensions;

    private readonly IFolderPasswordService _passwordService;
    private readonly ILessonsPathProvider _pathProvider;
    private readonly LibraryIndexService _index;
    private string _lessonsRootDirectory => _pathProvider.CurrentLessonsRoot;

    public LibraryIndexService Index => _index;

    public event EventHandler? FolderTreeChanged;

    private FileSystemWatcher? _watcher;
    private Timer? _debounceTimer;
    private readonly object _watcherLock = new();

    private sealed class SearchCatalogCache
    {
        public string RootPath { get; }
        public DateTime CreatedAtUtc { get; }
        public IReadOnlyList<LessonFile> Files { get; }
        public IReadOnlyList<FolderSearchResult> Folders { get; }

        public SearchCatalogCache(string rootPath, IReadOnlyList<LessonFile> files, IReadOnlyList<FolderSearchResult> folders)
        {
            RootPath = rootPath;
            CreatedAtUtc = DateTime.UtcNow;
            Files = files;
            Folders = folders;
        }
    }

    private SearchCatalogCache? _searchCache;
    private readonly SemaphoreSlim _cacheLock = new(1, 1);
    private static readonly TimeSpan SearchCacheDuration = TimeSpan.FromMinutes(5);

    private sealed class TreeCacheEntry
    {
        public string RootPath { get; }
        public DateTime CreatedAtUtc { get; }
        public FolderNode Tree { get; }
        public bool IncludeFiles { get; }

        public TreeCacheEntry(string rootPath, FolderNode tree, bool includeFiles)
        {
            RootPath = rootPath;
            CreatedAtUtc = DateTime.UtcNow;
            Tree = tree;
            IncludeFiles = includeFiles;
        }
    }

    private TreeCacheEntry? _treeCache;
    private readonly SemaphoreSlim _treeCacheLock = new(1, 1);
    private static readonly TimeSpan TreeCacheDuration = TimeSpan.FromMinutes(5);

    /// <inheritdoc />
    public void InvalidateSearchCache()
    {
        _searchCache = null;
        _treeCache = null;
    }

    /// <summary>
    /// בנאי התומך בספק נתיב שורש דינמי.
    /// </summary>
    public FolderTreeService(IFolderPasswordService passwordService, ILessonsPathProvider pathProvider)
    {
        _passwordService = passwordService ?? throw new ArgumentNullException(nameof(passwordService));
        _pathProvider = pathProvider ?? throw new ArgumentNullException(nameof(pathProvider));
        _index = new LibraryIndexService(_passwordService, _pathProvider);
        _pathProvider.LessonsRootChanged += OnLessonsRootChanged;
        _passwordService.PasswordSettingsChanged += OnPasswordSettingsChanged;
        SetupWatcher();
        _index.StartBackgroundWarmup();
    }

    private void OnPasswordSettingsChanged()
    {
        InvalidateSearchCache();
        _ = Task.Run(async () =>
        {
            await _index.PruneProtectedFoldersAsync();
            _index.RequestFullRebuild();
        });
    }

    /// <summary>
    /// בנאי לתאימות לאחור (ברירת מחדל: data/lessons או נתיב מותאם).
    /// </summary>
    public FolderTreeService(IFolderPasswordService passwordService, string? lessonsRootDirectory = null)
        : this(passwordService, new SimpleLessonsPathProvider(lessonsRootDirectory ?? AppDataPaths.GetDefaultLessonsDirectory()))
    {
    }

    private void OnLessonsRootChanged(string newRoot)
    {
        InvalidateSearchCache();
        SetupWatcher();
        _index.RequestFullRebuild();
        TriggerDebouncedChange();
    }

    private void SetupWatcher()
    {
        lock (_watcherLock)
        {
            try
            {
                _watcher?.Dispose();
                _watcher = null;

                string root = _lessonsRootDirectory;
                if (!Directory.Exists(root))
                {
                    return;
                }

                _watcher = new FileSystemWatcher(root)
                {
                    IncludeSubdirectories = true,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite,
                    EnableRaisingEvents = true
                };

                _watcher.Created += OnFileSystemChanged;
                _watcher.Deleted += OnFileSystemChanged;
                _watcher.Renamed += OnFileSystemRenamed;
                _watcher.Changed += OnFileSystemChanged;
                _watcher.Error += (s, e) =>
                {
                    lock (_watcherLock)
                    {
                        SetupWatcher();
                    }
                    _index.RequestFullRebuild();
                    TriggerDebouncedChange();
                };
            }
            catch
            {
                // ספרייה אינה זמינה לניטור או שגיאת הרשאות
            }
        }
    }

    private void OnFileSystemChanged(object sender, FileSystemEventArgs e)
    {
        if (e.Name != null && (e.Name.StartsWith('.') || e.Name.Contains(".tmp", StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        _ = _index.ApplyPathChangeAsync(e.FullPath, e.ChangeType);
        TriggerDebouncedChange();
    }

    private void OnFileSystemRenamed(object sender, RenamedEventArgs e)
    {
        if (e.Name != null && (e.Name.StartsWith('.') || e.Name.Contains(".tmp", StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        _ = _index.ApplyPathChangeAsync(e.FullPath, WatcherChangeTypes.Renamed, e.OldFullPath);
        TriggerDebouncedChange();
    }

    private void TriggerDebouncedChange()
    {
        lock (_watcherLock)
        {
            _debounceTimer?.Dispose();
            _debounceTimer = new Timer(_ =>
            {
                try
                {
                    // מאפסים רק את cache עץ המבנה; האינדקס מתעדכן בהדרגה (delta)
                    _treeCache = null;
                    FolderTreeChanged?.Invoke(this, EventArgs.Empty);
                }
                catch { }
            }, null, TimeSpan.FromSeconds(2), Timeout.InfiniteTimeSpan);
        }
    }

    /// <inheritdoc />
    public Task<FolderNode> GetTreeAsync(CancellationToken cancellationToken = default)
    {
        return GetTreeAsync(includeFiles: true, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<FolderNode> GetTreeAsync(bool includeFiles, CancellationToken cancellationToken = default)
    {
        var currentRoot = _lessonsRootDirectory;
        var existing = _treeCache;
        if (existing != null &&
            existing.IncludeFiles == includeFiles &&
            string.Equals(existing.RootPath, currentRoot, StringComparison.OrdinalIgnoreCase) &&
            DateTime.UtcNow - existing.CreatedAtUtc < TreeCacheDuration)
        {
            return existing.Tree;
        }

        await _treeCacheLock.WaitAsync(cancellationToken);
        try
        {
            existing = _treeCache;
            if (existing != null &&
                existing.IncludeFiles == includeFiles &&
                string.Equals(existing.RootPath, currentRoot, StringComparison.OrdinalIgnoreCase) &&
                DateTime.UtcNow - existing.CreatedAtUtc < TreeCacheDuration)
            {
                return existing.Tree;
            }

            EnsureRootDirectoryExists();

            var tree = await ScanFolderRecursiveAsync(
                directoryPath: currentRoot,
                relativeParentPath: string.Empty,
                includeFiles: includeFiles,
                cancellationToken: cancellationToken);

            _treeCache = new TreeCacheEntry(currentRoot, tree, includeFiles);
            return tree;
        }
        finally
        {
            _treeCacheLock.Release();
        }
    }

    /// <inheritdoc />
    public Task<FolderNode> GetFolderAsync(string folderPath, string? password = null, CancellationToken cancellationToken = default)
    {
        return GetFolderAsync(folderPath, password, bypassPassword: false, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<FolderNode> GetFolderAsync(string folderPath, string? password, bool bypassPassword, CancellationToken cancellationToken = default)
    {
        string relativePath = NormalizeRelativePath(folderPath);

        // אכיפת Invariant: בדיקת הרשאה לפני כל פעולת I/O על תוכן התיקייה (עוקף רק למנהל מלא)
        if (!bypassPassword)
        {
            await _passwordService.EnsureAuthorizedAsync(relativePath, password, cancellationToken);
        }

        string fullPath = Path.Combine(_lessonsRootDirectory, relativePath.Replace('/', Path.DirectorySeparatorChar));
        ValidateInsideLessonsRoot(fullPath);
        if (!Directory.Exists(fullPath))
        {
            throw new DirectoryNotFoundException($"תיקיית השיעורים לא נמצאה: {relativePath}");
        }

        var dirInfo = new DirectoryInfo(fullPath);
        bool isProtected = await _passwordService.IsFolderProtectedAsync(relativePath, cancellationToken);

        var node = new FolderNode
        {
            Name = string.IsNullOrEmpty(relativePath) ? "ראשי" : dirInfo.Name,
            RelativePath = relativePath,
            FullPath = fullPath,
            IsPasswordProtected = isProtected
        };

        // טעינת קבצי השיעורים בתיקייה זו ללא חסימה על פענוח אורך שמע (אסינכרוני מה-UI)
        node.Files = LoadAudioFilesFromDirectory(fullPath, relativePath, includeDuration: false);

        if (!isProtected && _index.TryGetFolderStats(relativePath, out long curSize, out int curCount))
        {
            node.IndexedSizeBytes = curSize;
            node.IndexedFileCount = curCount;
        }

        // טעינת תתי-התיקיות הישירות (ללא קבצים פנימיים; גודל ב-O(1) מהאינדקס עבור תיקיות לא מוגנות)
        foreach (var subDir in dirInfo.EnumerateDirectories())
        {
            cancellationToken.ThrowIfCancellationRequested();
            string subRelativePath = string.IsNullOrEmpty(relativePath)
                ? subDir.Name
                : $"{relativePath}/{subDir.Name}";

            bool subProtected = await _passwordService.IsFolderProtectedAsync(subRelativePath, cancellationToken);
            long? indexedSize = null;
            int? indexedCount = null;
            if (!subProtected && _index.TryGetFolderStats(subRelativePath, out long sBytes, out int sCount))
            {
                indexedSize = sBytes;
                indexedCount = sCount;
            }

            node.SubFolders.Add(new FolderNode
            {
                Name = subDir.Name,
                RelativePath = subRelativePath,
                FullPath = subDir.FullName,
                IsPasswordProtected = subProtected,
                IndexedSizeBytes = indexedSize,
                IndexedFileCount = indexedCount
            });
        }

        return node;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<LessonFile>> GetFilesAsync(string folderPath, string? password = null, CancellationToken cancellationToken = default)
    {
        return GetFilesAsync(folderPath, password, recursive: false, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<LessonFile>> GetFilesAsync(string folderPath, string? password, bool recursive, CancellationToken cancellationToken = default)
    {
        string relativePath = NormalizeRelativePath(folderPath);

        // אכיפת Invariant: בדיקת הרשאה לפני כל פעולת I/O
        await _passwordService.EnsureAuthorizedAsync(relativePath, password, cancellationToken);

        string fullPath = Path.Combine(_lessonsRootDirectory, relativePath.Replace('/', Path.DirectorySeparatorChar));
        ValidateInsideLessonsRoot(fullPath);
        if (!Directory.Exists(fullPath))
        {
            throw new DirectoryNotFoundException($"התיקייה לא נמצאה: {relativePath}");
        }

        if (!recursive)
        {
            return LoadAudioFilesFromDirectory(fullPath, relativePath, includeDuration: true);
        }

        // חילוץ רקורסיבי של כל הקבצים בתיקייה ובתתי-התיקיות (עבור העתקה ל-USB)
        var allFiles = new List<LessonFile>();
        await CollectFilesRecursiveAsync(fullPath, relativePath, allFiles, cancellationToken);
        return allFiles;
    }

    private async Task CollectFilesRecursiveAsync(string dirPath, string relPath, List<LessonFile> result, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var dirInfo = new DirectoryInfo(dirPath);
        if (!dirInfo.Exists) return;

        bool isProtected = await _passwordService.IsFolderProtectedAsync(relPath, cancellationToken);
        if (isProtected)
        {
            // תת-תיקייה מוגנת - אינה נחשפת אוטומטית ברקורסיה ללא סיסמה
            return;
        }

        result.AddRange(LoadAudioFilesFromDirectory(dirPath, relPath, includeDuration: false));

        try
        {
            foreach (var subDir in dirInfo.EnumerateDirectories())
            {
                if (subDir.Attributes.HasFlag(FileAttributes.ReparsePoint) ||
                    subDir.Attributes.HasFlag(FileAttributes.Hidden) ||
                    subDir.Name.StartsWith('.'))
                    continue;

                string subRel = string.IsNullOrEmpty(relPath) ? subDir.Name : $"{relPath}/{subDir.Name}";
                await CollectFilesRecursiveAsync(subDir.FullName, subRel, result, cancellationToken);
            }
        }
        catch (UnauthorizedAccessException) { }
        catch (DirectoryNotFoundException) { }
        catch (PathTooLongException) { }
        catch (IOException) { }
    }

    /// <inheritdoc />
    public async Task<LessonFile?> GetFileAsync(string relativeFilePath, string? folderPassword = null, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(relativeFilePath);

        string normalizedPath = relativeFilePath.Trim().Replace('\\', '/').Trim('/');
        int lastSlash = normalizedPath.LastIndexOf('/');
        string parentFolder = lastSlash >= 0 ? normalizedPath[..lastSlash] : string.Empty;

        // אכיפת Invariant: בדיקת הרשאת תיקיית האב לפני גישה לקובץ
        await _passwordService.EnsureAuthorizedAsync(parentFolder, folderPassword, cancellationToken);

        string fullPath = Path.Combine(_lessonsRootDirectory, normalizedPath.Replace('/', Path.DirectorySeparatorChar));
        ValidateInsideLessonsRoot(fullPath);
        if (!File.Exists(fullPath))
        {
            return null;
        }

        var fileInfo = new FileInfo(fullPath);
        if (!SupportedAudioExtensions.Contains(fileInfo.Extension))
        {
            return null;
        }

        return new LessonFile
        {
            FileName = fileInfo.Name,
            RelativePath = normalizedPath,
            FullPath = fileInfo.FullName,
            SizeBytes = fileInfo.Length,
            FileExtension = fileInfo.Extension,
            LastModified = fileInfo.LastWriteTimeUtc,
            Duration = AudioDurationHelper.GetDuration(fileInfo.FullName)
        };
    }

    /// <summary>
    /// סורק תיקייה באופן רקורסיבי לכל עומק נדרש.
    /// עבור תיקייה מוגנת בסיסמה, לא נטענים קבצים (Files = []) על מנת למנוע זליגת מידע למשתמש לא מורשה.
    /// כאשר includeFiles = false, רשימת ה-Files תהיה ריקה ו-FileCount יוגדר ל- -1 (טעינה לפי דרישה לביצועי על במאגרים של 50,000+ קבצים).
    /// </summary>
    private async Task<FolderNode> ScanFolderRecursiveAsync(string directoryPath, string relativeParentPath, bool includeFiles, CancellationToken cancellationToken)
    {
        var dirInfo = new DirectoryInfo(directoryPath);
        string normalizedDirectory = Path.GetFullPath(directoryPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string normalizedRoot = Path.GetFullPath(_lessonsRootDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        bool isRoot = string.Equals(normalizedDirectory, normalizedRoot, StringComparison.OrdinalIgnoreCase);

        string currentRelativePath = isRoot
            ? string.Empty
            : (string.IsNullOrEmpty(relativeParentPath) ? dirInfo.Name : $"{relativeParentPath}/{dirInfo.Name}");

        bool isProtected = await _passwordService.IsFolderProtectedAsync(currentRelativePath, cancellationToken);

        var node = new FolderNode
        {
            Name = isRoot ? "ראשי" : dirInfo.Name,
            RelativePath = currentRelativePath,
            FullPath = dirInfo.FullName,
            IsPasswordProtected = isProtected
        };

        if (!isProtected)
        {
            if (includeFiles)
            {
                node.Files = LoadAudioFilesFromDirectory(dirInfo.FullName, currentRelativePath, includeDuration: false);
                node.FileCount = node.Files.Count;
            }
            else
            {
                node.Files = [];
                node.FileCount = -1;
            }
        }

        // המשך סריקת תתי-תיקיות באופן רקורסיבי בעומק משתנה
        try
        {
            foreach (var subDir in dirInfo.EnumerateDirectories())
            {
                cancellationToken.ThrowIfCancellationRequested();

                // דילוג על קיצורי דרך (ReparsePoint), תיקיות נסתרות ותיקיות מערכת
                if (subDir.Attributes.HasFlag(FileAttributes.ReparsePoint) ||
                    subDir.Attributes.HasFlag(FileAttributes.Hidden) ||
                    subDir.Name.StartsWith('.'))
                    continue;

                var subNode = await ScanFolderRecursiveAsync(subDir.FullName, currentRelativePath, includeFiles, cancellationToken);
                node.SubFolders.Add(subNode);
            }
        }
        catch (UnauthorizedAccessException) { }
        catch (DirectoryNotFoundException) { }
        catch (PathTooLongException) { }
        catch (IOException) { }

        return node;
    }


    private static List<LessonFile> LoadAudioFilesFromDirectory(string fullDirectoryPath, string relativeFolderPath, bool includeDuration = false)
    {
        var result = new List<LessonFile>();
        try
        {
            var dirInfo = new DirectoryInfo(fullDirectoryPath);

            foreach (var file in dirInfo.EnumerateFiles())
            {
                if (file.Attributes.HasFlag(FileAttributes.Hidden) || file.Name.StartsWith('.'))
                    continue;

                if (SupportedAudioExtensions.Contains(file.Extension))
                {
                    string relFilePath = string.IsNullOrEmpty(relativeFolderPath)
                        ? file.Name
                        : $"{relativeFolderPath}/{file.Name}";

                    result.Add(new LessonFile
                    {
                        FileName = file.Name,
                        RelativePath = relFilePath,
                        FullPath = file.FullName,
                        SizeBytes = file.Length,
                        FileExtension = file.Extension,
                        LastModified = file.LastWriteTimeUtc,
                        Duration = includeDuration ? AudioDurationHelper.GetDuration(file.FullName) : null
                    });
                }
            }

            // מיון אלפביתי של הקבצים לנוחות המשתמש
            result.Sort((a, b) => string.Compare(a.FileName, b.FileName, StringComparison.OrdinalIgnoreCase));
        }
        catch (UnauthorizedAccessException) { }
        catch (DirectoryNotFoundException) { }
        catch (PathTooLongException) { }
        catch (IOException) { }

        return result;
    }

    private string NormalizeRelativePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return string.Empty;

        string trimmed = path.Trim();
        string normalizedRoot = Path.GetFullPath(_lessonsRootDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        if (trimmed.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase))
        {
            trimmed = trimmed[normalizedRoot.Length..];
        }
        else if (trimmed.StartsWith(_lessonsRootDirectory, StringComparison.OrdinalIgnoreCase))
        {
            trimmed = trimmed[_lessonsRootDirectory.Length..];
        }

        return trimmed.Replace('\\', '/').Trim('/');
    }

    private void EnsureRootDirectoryExists()
    {
        if (!Directory.Exists(_lessonsRootDirectory))
        {
            Directory.CreateDirectory(_lessonsRootDirectory);
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<LessonFile>> SearchAsync(string query, CancellationToken cancellationToken = default)
    {
        var result = await SearchAllAsync(query, cancellationToken);
        return result.Files;
    }

    /// <inheritdoc />
    public async Task<SearchTreeResult> SearchAllAsync(string query, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query))
            return new SearchTreeResult();

        string trimmedQuery = query.Trim();
        // דרישת מינימום: 4 אותיות ומעלה לחיפוש
        if (trimmedQuery.Length < 4)
        {
            return new SearchTreeResult();
        }

        // אם האינדקס המרכזי כבר מוכן - מחזירים ישירות ממנו ב-O(1)
        if (_index.HasSnapshot)
        {
            return _index.Search(trimmedQuery);
        }

        var catalog = await GetOrBuildSearchCatalogAsync(cancellationToken);

        var matchingFolders = catalog.Folders
            .Where(f => f.Name.Contains(trimmedQuery, StringComparison.OrdinalIgnoreCase))
            .ToList();

        var matchingFiles = catalog.Files
            .Where(f => f.FileName.Contains(trimmedQuery, StringComparison.OrdinalIgnoreCase))
            .ToList();

        return new SearchTreeResult
        {
            Files = matchingFiles,
            Folders = matchingFolders
        };
    }

    private sealed class DiskSearchCatalogModel
    {
        public string RootPath { get; set; } = string.Empty;
        public DateTime SavedAtUtc { get; set; }
        public List<LessonFile> Files { get; set; } = [];
        public List<FolderSearchResult> Folders { get; set; } = [];
    }

    private async Task<SearchCatalogCache> GetOrBuildSearchCatalogAsync(CancellationToken cancellationToken)
    {
        var currentRoot = _lessonsRootDirectory;
        var existing = _searchCache;
        if (existing != null &&
            string.Equals(existing.RootPath, currentRoot, StringComparison.OrdinalIgnoreCase) &&
            DateTime.UtcNow - existing.CreatedAtUtc < SearchCacheDuration)
        {
            return existing;
        }

        string indexFilePath = Path.Combine(AppDataPaths.GetDefaultConfigPath("lessons_search_index.json"));
        if (existing == null && File.Exists(indexFilePath))
        {
            try
            {
                string json = await File.ReadAllTextAsync(indexFilePath, cancellationToken);
                var diskCatalog = JsonSerializer.Deserialize<DiskSearchCatalogModel>(json);
                if (diskCatalog != null && string.Equals(diskCatalog.RootPath, currentRoot, StringComparison.OrdinalIgnoreCase))
                {
                    var cached = new SearchCatalogCache(currentRoot, diskCatalog.Files, diskCatalog.Folders);
                    _searchCache = cached;
                    _ = Task.Run(() => RefreshSearchCatalogInBackgroundAsync(currentRoot, indexFilePath));
                    return cached;
                }
            }
            catch
            {
                // שגיאה בקריאת קובץ אינדקס - נמשיך לסריקה רגילה
            }
        }

        await _cacheLock.WaitAsync(cancellationToken);
        try
        {
            existing = _searchCache;
            if (existing != null &&
                string.Equals(existing.RootPath, currentRoot, StringComparison.OrdinalIgnoreCase) &&
                DateTime.UtcNow - existing.CreatedAtUtc < SearchCacheDuration)
            {
                return existing;
            }

            EnsureRootDirectoryExists();
            var allFiles = new List<LessonFile>();
            var allFolders = new List<FolderSearchResult>();

            await BuildSearchCatalogInternalAsync(currentRoot, string.Empty, allFiles, allFolders, cancellationToken);

            var newCache = new SearchCatalogCache(currentRoot, allFiles, allFolders);
            _searchCache = newCache;

            // שמירה בדיסק למאגרים מעל 1,000 שיעורים
            if (allFiles.Count >= 1000)
            {
                _ = Task.Run(async () =>
                {
                    try
                    {
                        var diskModel = new DiskSearchCatalogModel
                        {
                            RootPath = currentRoot,
                            SavedAtUtc = DateTime.UtcNow,
                            Files = allFiles,
                            Folders = allFolders
                        };
                        string json = JsonSerializer.Serialize(diskModel);
                        Directory.CreateDirectory(Path.GetDirectoryName(indexFilePath)!);
                        await File.WriteAllTextAsync(indexFilePath, json);
                    }
                    catch { }
                });
            }

            return newCache;
        }
        finally
        {
            _cacheLock.Release();
        }
    }

    private async Task RefreshSearchCatalogInBackgroundAsync(string rootPath, string indexFilePath)
    {
        try
        {
            var allFiles = new List<LessonFile>();
            var allFolders = new List<FolderSearchResult>();
            using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(2));
            await BuildSearchCatalogInternalAsync(rootPath, string.Empty, allFiles, allFolders, cts.Token);
            _searchCache = new SearchCatalogCache(rootPath, allFiles, allFolders);
            if (allFiles.Count >= 1000)
            {
                var diskModel = new DiskSearchCatalogModel
                {
                    RootPath = rootPath,
                    SavedAtUtc = DateTime.UtcNow,
                    Files = allFiles,
                    Folders = allFolders
                };
                string json = JsonSerializer.Serialize(diskModel);
                await File.WriteAllTextAsync(indexFilePath, json, cts.Token);
            }
        }
        catch { }
    }

    private async Task BuildSearchCatalogInternalAsync(
        string currentFullPath,
        string currentRelativePath,
        List<LessonFile> allFiles,
        List<FolderSearchResult> allFolders,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // בדיקת האם התיקייה מוגנת (כולל שורש) - תיקיות מוגנות אינן נסרקות ואינן נחשפות בחיפוש (Backend Invariant)
        bool isProtected = await _passwordService.IsFolderProtectedAsync(currentRelativePath, cancellationToken);
        if (isProtected)
        {
            return;
        }

        var dirInfo = new DirectoryInfo(currentFullPath);
        if (!dirInfo.Exists)
            return;

        // הוספת התיקייה לקטלוג החיפוש הציבורי (למעט תיקיית השורש עצמה)
        if (!string.IsNullOrEmpty(currentRelativePath))
        {
            int audioCount = 0;
            try
            {
                audioCount = dirInfo.EnumerateFiles().Count(f => SupportedAudioExtensions.Contains(f.Extension));
            }
            catch
            {
                // התעלמות משגיאות הרשאה בספירת קבצים
            }

            allFolders.Add(new FolderSearchResult
            {
                Name = dirInfo.Name,
                RelativePath = currentRelativePath,
                FullPath = dirInfo.FullName,
                FileCount = audioCount
            });
        }

        // קטלוג החיפוש טוען פרטי קבצים מהירים ישירות מה-MFT ללא פענוח שמע כבד (includeDuration = false)
        var files = LoadAudioFilesFromDirectory(currentFullPath, currentRelativePath, includeDuration: false);
        allFiles.AddRange(files);

        try
        {
            foreach (var subDir in dirInfo.EnumerateDirectories())
            {
                if (subDir.Attributes.HasFlag(FileAttributes.ReparsePoint) ||
                    subDir.Attributes.HasFlag(FileAttributes.Hidden) ||
                    subDir.Name.StartsWith('.'))
                    continue;

                string subRelative = string.IsNullOrEmpty(currentRelativePath)
                    ? subDir.Name
                    : $"{currentRelativePath}/{subDir.Name}";

                await BuildSearchCatalogInternalAsync(subDir.FullName, subRelative, allFiles, allFolders, cancellationToken);
            }
        }
        catch (UnauthorizedAccessException) { }
        catch (DirectoryNotFoundException) { }
        catch (PathTooLongException) { }
        catch (IOException) { }
    }

    /// <inheritdoc />
    public Task CreateFolderAsync(string parentPath, string folderName, bool isAdmin, string? allowedUsbRoot = null, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folderName);
        string sanitizedName = SanitizeFileName(folderName);

        string resolvedParent = ResolvePath(parentPath, isAdmin, allowedUsbRoot);
        ValidatePathBoundary(resolvedParent, isAdmin, allowedUsbRoot);

        string newFolderPath = Path.Combine(resolvedParent, sanitizedName);
        ValidatePathBoundary(newFolderPath, isAdmin, allowedUsbRoot);

        if (!Directory.Exists(newFolderPath))
        {
            Directory.CreateDirectory(newFolderPath);
            InvalidateSearchCache();
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task RenameEntryAsync(string targetPath, string newName, bool isAdmin, string? allowedUsbRoot = null, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newName);
        string sanitizedName = SanitizeFileName(newName);

        string resolvedTarget = ResolvePath(targetPath, isAdmin, allowedUsbRoot);
        ValidatePathBoundary(resolvedTarget, isAdmin, allowedUsbRoot, forbidRootItself: true);

        string? parent = Path.GetDirectoryName(resolvedTarget);
        if (string.IsNullOrEmpty(parent))
            throw new InvalidOperationException("נתיב היעד אינו תקין.");

        string newPath = Path.Combine(parent, sanitizedName);
        ValidatePathBoundary(newPath, isAdmin, allowedUsbRoot);

        if (File.Exists(resolvedTarget))
        {
            File.Move(resolvedTarget, newPath);
            InvalidateSearchCache();
        }
        else if (Directory.Exists(resolvedTarget))
        {
            Directory.Move(resolvedTarget, newPath);
            InvalidateSearchCache();
        }
        else
        {
            throw new FileNotFoundException("הפריט המבוקש לשינוי שם לא נמצא.", targetPath);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task DeleteEntryAsync(string targetPath, bool isAdmin, string? allowedUsbRoot = null, CancellationToken cancellationToken = default)
    {
        string resolvedTarget = ResolvePath(targetPath, isAdmin, allowedUsbRoot);
        ValidatePathBoundary(resolvedTarget, isAdmin, allowedUsbRoot, forbidRootItself: true);

        if (File.Exists(resolvedTarget))
        {
            File.Delete(resolvedTarget);
            InvalidateSearchCache();
        }
        else if (Directory.Exists(resolvedTarget))
        {
            Directory.Delete(resolvedTarget, recursive: true);
            InvalidateSearchCache();
        }
        else
        {
            throw new FileNotFoundException("הפריט המבוקש למחיקה לא נמצא.", targetPath);
        }

        return Task.CompletedTask;
    }

    private string ResolvePath(string path, bool isAdmin, string? allowedUsbRoot)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return isAdmin ? _lessonsRootDirectory : (allowedUsbRoot ?? throw new ArgumentNullException(nameof(allowedUsbRoot)));
        }

        if (Path.IsPathRooted(path))
        {
            return Path.GetFullPath(path);
        }

        string baseDir = isAdmin ? _lessonsRootDirectory : (allowedUsbRoot ?? throw new ArgumentNullException(nameof(allowedUsbRoot)));
        return Path.GetFullPath(Path.Combine(baseDir, path.Replace('/', Path.DirectorySeparatorChar)));
    }

    private void ValidateInsideLessonsRoot(string fullPath)
    {
        string normalizedTarget = Path.GetFullPath(fullPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string normalizedLessonsRoot = Path.GetFullPath(_lessonsRootDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (!normalizedTarget.StartsWith(normalizedLessonsRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) &&
            !normalizedTarget.Equals(normalizedLessonsRoot, StringComparison.OrdinalIgnoreCase))
        {
            throw new UnauthorizedAccessException("חריגת הרשאה: הגישה מוגבלת אך ורק לתוך ספריית השיעורים.");
        }
    }

    private void ValidatePathBoundary(string fullPath, bool isAdmin, string? allowedUsbRoot, bool forbidRootItself = false)
    {
        string normalizedTarget = Path.GetFullPath(fullPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        if (isAdmin)
        {
            string normalizedLessonsRoot = Path.GetFullPath(_lessonsRootDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            bool isInside = normalizedTarget.StartsWith(normalizedLessonsRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
            bool isExact = normalizedTarget.Equals(normalizedLessonsRoot, StringComparison.OrdinalIgnoreCase);

            if (!isInside && !isExact)
            {
                throw new UnauthorizedAccessException("למנהל מותר לבצע פעולות רק בתוך ספריית השיעורים.");
            }
            if (forbidRootItself && isExact)
            {
                throw new UnauthorizedAccessException("לא ניתן לשנות שם או למחוק את ספריית השיעורים הראשית.");
            }
        }
        else
        {
            if (string.IsNullOrWhiteSpace(allowedUsbRoot))
            {
                throw new UnauthorizedAccessException("משתמש קיוסק רשאי לפעול אך ורק בתוך תיקיית היעד שלו ב-USB.");
            }

            string normalizedUsbRoot = Path.GetFullPath(allowedUsbRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            bool isInside = normalizedTarget.StartsWith(normalizedUsbRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
            bool isExact = normalizedTarget.Equals(normalizedUsbRoot, StringComparison.OrdinalIgnoreCase);

            if (!isInside && !isExact)
            {
                throw new UnauthorizedAccessException("חריגת הרשאה: ניסיון פעולה מחוץ לתיקיית היעד המורשית ב-USB נחסם.");
            }
            if (forbidRootItself && isExact)
            {
                throw new UnauthorizedAccessException("לא ניתן לשנות שם או למחוק את תיקיית היעד הראשית ב-USB.");
            }
        }
    }

    private static string SanitizeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var sb = new System.Text.StringBuilder();
        foreach (char c in name.Trim())
        {
            if (!invalid.Contains(c))
                sb.Append(c);
        }
        string clean = sb.ToString();
        if (string.IsNullOrWhiteSpace(clean))
            throw new ArgumentException("שם הקובץ/תיקייה אינו חוקי.", nameof(name));
        return clean;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _pathProvider.LessonsRootChanged -= OnLessonsRootChanged;
        _passwordService.PasswordSettingsChanged -= OnPasswordSettingsChanged;
        lock (_watcherLock)
        {
            _debounceTimer?.Dispose();
            _debounceTimer = null;
            _watcher?.Dispose();
            _watcher = null;
        }
        _index.Dispose();
        _cacheLock.Dispose();
        _treeCacheLock.Dispose();
    }
}
