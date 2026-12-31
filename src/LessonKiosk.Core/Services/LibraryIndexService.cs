using System.Text.Json;
using LessonKiosk.Core.Constants;
using LessonKiosk.Core.Models;

namespace LessonKiosk.Core.Services;

public sealed record FolderIndexStats(long TotalSizeBytes, int TotalFileCount, int DirectFileCount);

public sealed record LibraryIndexSummary(int TotalFiles, long TotalSizeBytes, bool IsIndexing, bool HasSnapshot);

/// <summary>
/// אינדקס מאוחד בזיכרון ובדיסק עבור מאגר השיעורים והקבצים הנתמכים.
/// מספק שליפת גודל תיקייה וחיפוש ב-O(1) ללא חסימת עליית התוכנה, עם עדכוני דלתא והסרה מיידית של תיקיות מוגנות.
/// </summary>
public sealed class LibraryIndexService : IDisposable
{
    private static readonly HashSet<string> SupportedExtensions = BuildSupportedExtensions();

    private readonly IFolderPasswordService _passwordService;
    private readonly ILessonsPathProvider _pathProvider;
    private readonly string _indexFilePath;
    private readonly SemaphoreSlim _rebuildLock = new(1, 1);
    private readonly object _snapshotLock = new();
    private readonly object _saveTimerLock = new();

    private IndexSnapshot? _snapshot;
    private volatile bool _isIndexing;
    private Timer? _saveDebounceTimer;
    private CancellationTokenSource? _rebuildCts;
    private bool _disposed;

    public event Action? IndexUpdated;

    public LibraryIndexService(
        IFolderPasswordService passwordService,
        ILessonsPathProvider pathProvider,
        string? indexFilePath = null)
    {
        _passwordService = passwordService ?? throw new ArgumentNullException(nameof(passwordService));
        _pathProvider = pathProvider ?? throw new ArgumentNullException(nameof(pathProvider));
        _indexFilePath = indexFilePath ?? AppDataPaths.GetDefaultConfigPath("lessons_index.json");

        TryLoadSnapshotFromDisk();
    }

    public static bool IsSupportedFile(string extension) =>
        !string.IsNullOrEmpty(extension) && SupportedExtensions.Contains(extension);

    private static HashSet<string> BuildSupportedExtensions()
    {
        var set = new HashSet<string>(AudioConstants.SupportedAudioExtensions, StringComparer.OrdinalIgnoreCase);
        foreach (var ext in DocumentConstants.SupportedDocumentExtensions)
            set.Add(ext);
        return set;
    }

    public bool HasSnapshot
    {
        get
        {
            var s = _snapshot;
            return s != null && string.Equals(s.RootPath, _pathProvider.CurrentLessonsRoot, StringComparison.OrdinalIgnoreCase);
        }
    }

    public bool IsIndexing => _isIndexing;

    public bool TryGetFolderStats(string relativePath, out long totalSizeBytes, out int totalFileCount)
    {
        totalSizeBytes = 0;
        totalFileCount = 0;

        var s = _snapshot;
        if (s == null || !string.Equals(s.RootPath, _pathProvider.CurrentLessonsRoot, StringComparison.OrdinalIgnoreCase))
            return false;

        string norm = NormalizeRelative(relativePath);
        if (s.FolderStats.TryGetValue(norm, out var stats))
        {
            totalSizeBytes = stats.TotalSizeBytes;
            totalFileCount = stats.TotalFileCount;
            return true;
        }

        // אם קיים Snapshot תקין לתיקיית השורש אבל תיקייה לא מופיעה בו — ייתכן שהיא ריקה או מוגנת
        return false;
    }

    public LibraryIndexSummary GetSummary()
    {
        var s = _snapshot;
        if (s == null || !string.Equals(s.RootPath, _pathProvider.CurrentLessonsRoot, StringComparison.OrdinalIgnoreCase))
            return new LibraryIndexSummary(0, 0, _isIndexing, false);

        if (s.FolderStats.TryGetValue(string.Empty, out var rootStats))
            return new LibraryIndexSummary(rootStats.TotalFileCount, rootStats.TotalSizeBytes, _isIndexing, true);

        return new LibraryIndexSummary(s.FilesByPath.Count, 0, _isIndexing, true);
    }

    public SearchTreeResult Search(string query)
    {
        var s = _snapshot;
        if (s == null || !string.Equals(s.RootPath, _pathProvider.CurrentLessonsRoot, StringComparison.OrdinalIgnoreCase))
            return new SearchTreeResult();

        string trimmed = (query ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(trimmed))
            return new SearchTreeResult();

        var tokens = trimmed.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var matchedFiles = new List<LessonFile>();
        var matchedFolders = new List<FolderSearchResult>();

        foreach (var file in s.FilesByPath.Values)
        {
            if (MatchesAllTokens(file.FileName, file.RelativePath, tokens))
                matchedFiles.Add(file);
        }

        foreach (var folder in s.Folders.Values)
        {
            if (MatchesAllTokens(folder.Name, folder.RelativePath, tokens))
                matchedFolders.Add(folder);
        }

        matchedFolders.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        matchedFiles.Sort((a, b) => string.Compare(a.FileName, b.FileName, StringComparison.OrdinalIgnoreCase));

        return new SearchTreeResult
        {
            Folders = matchedFolders,
            Files = matchedFiles
        };
    }

    public void StartBackgroundWarmup()
    {
        if (_disposed) return;
        RequestFullRebuild();
    }

    public void RequestFullRebuild()
    {
        if (_disposed) return;

        CancellationToken token;
        lock (_snapshotLock)
        {
            _rebuildCts?.Cancel();
            _rebuildCts?.Dispose();
            _rebuildCts = new CancellationTokenSource();
            token = _rebuildCts.Token;
        }

        string root = _pathProvider.CurrentLessonsRoot;
        _ = Task.Run(() => RebuildAsync(root, token), token);
    }

    public async Task RebuildAsync(string rootPath, CancellationToken cancellationToken = default)
    {
        await _rebuildLock.WaitAsync(cancellationToken);
        _isIndexing = true;
        try
        {
            if (!Directory.Exists(rootPath))
                return;

            var filesByPath = new Dictionary<string, LessonFile>(StringComparer.OrdinalIgnoreCase);
            var folders = new Dictionary<string, FolderSearchResult>(StringComparer.OrdinalIgnoreCase);

            await ScanRecursiveAsync(rootPath, string.Empty, filesByPath, folders, cancellationToken);

            var newSnapshot = BuildSnapshot(rootPath, filesByPath, folders);
            lock (_snapshotLock)
            {
                if (!string.Equals(rootPath, _pathProvider.CurrentLessonsRoot, StringComparison.OrdinalIgnoreCase))
                    return;
                _snapshot = newSnapshot;
            }

            ScheduleDiskSave(newSnapshot);
            IndexUpdated?.Invoke();
        }
        catch (OperationCanceledException) { }
        catch { }
        finally
        {
            _isIndexing = false;
            _rebuildLock.Release();
        }
    }

    public async Task PruneProtectedFoldersAsync(CancellationToken cancellationToken = default)
    {
        var protectedPaths = await _passwordService.GetProtectedFolderPathsAsync(cancellationToken);
        if (protectedPaths.Count == 0)
            return;

        IndexSnapshot? updated = null;
        lock (_snapshotLock)
        {
            if (_snapshot == null)
                return;

            var filesCopy = new Dictionary<string, LessonFile>(_snapshot.FilesByPath, StringComparer.OrdinalIgnoreCase);
            var foldersCopy = new Dictionary<string, FolderSearchResult>(_snapshot.Folders, StringComparer.OrdinalIgnoreCase);
            bool changed = false;

            foreach (var raw in protectedPaths)
            {
                string norm = NormalizeRelative(raw);
                if (string.IsNullOrEmpty(norm))
                {
                    if (filesCopy.Count > 0 || foldersCopy.Count > 0)
                    {
                        filesCopy.Clear();
                        foldersCopy.Clear();
                        changed = true;
                    }
                    continue;
                }

                string prefix = norm + "/";
                foreach (var key in filesCopy.Keys.Where(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToList())
                {
                    filesCopy.Remove(key);
                    changed = true;
                }

                foreach (var key in foldersCopy.Keys.Where(k =>
                    string.Equals(k, norm, StringComparison.OrdinalIgnoreCase) ||
                    k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToList())
                {
                    foldersCopy.Remove(key);
                    changed = true;
                }
            }

            if (changed)
            {
                updated = BuildSnapshot(_snapshot.RootPath, filesCopy, foldersCopy);
                _snapshot = updated;
            }
        }

        if (updated != null)
        {
            ScheduleDiskSave(updated);
            IndexUpdated?.Invoke();
        }
    }

    public async Task ApplyPathChangeAsync(
        string fullPath,
        WatcherChangeTypes changeType,
        string? oldFullPath = null,
        CancellationToken cancellationToken = default)
    {
        string root = _pathProvider.CurrentLessonsRoot;
        if (!HasSnapshot)
        {
            RequestFullRebuild();
            return;
        }

        string? relPath = TryToRelativePath(root, fullPath);
        if (relPath == null)
            return;

        string? oldRelPath = oldFullPath != null ? TryToRelativePath(root, oldFullPath) : null;

        if (changeType == WatcherChangeTypes.Renamed && oldRelPath != null)
        {
            ApplyRemoval(root, oldRelPath);
        }

        if (changeType == WatcherChangeTypes.Deleted)
        {
            ApplyRemoval(root, relPath);
            return;
        }

        // Created / Changed / Renamed (new target)
        bool isProtected = await _passwordService.IsFolderProtectedAsync(
            Directory.Exists(fullPath) ? relPath : GetParentRelative(relPath),
            cancellationToken);
        if (isProtected)
        {
            await PruneProtectedFoldersAsync(cancellationToken);
            return;
        }

        IndexSnapshot? updated = null;
        if (File.Exists(fullPath))
        {
            var fi = new FileInfo(fullPath);
            if (!fi.Attributes.HasFlag(FileAttributes.Hidden) &&
                !fi.Name.StartsWith('.') &&
                IsSupportedFile(fi.Extension))
            {
                var entry = new LessonFile
                {
                    FileName = fi.Name,
                    RelativePath = relPath,
                    FullPath = fi.FullName,
                    SizeBytes = fi.Length,
                    FileExtension = fi.Extension,
                    LastModified = fi.LastWriteTimeUtc,
                    Duration = null
                };

                lock (_snapshotLock)
                {
                    if (_snapshot != null && string.Equals(_snapshot.RootPath, root, StringComparison.OrdinalIgnoreCase))
                    {
                        var filesCopy = new Dictionary<string, LessonFile>(_snapshot.FilesByPath, StringComparer.OrdinalIgnoreCase)
                        {
                            [relPath] = entry
                        };
                        var foldersCopy = new Dictionary<string, FolderSearchResult>(_snapshot.Folders, StringComparer.OrdinalIgnoreCase);
                        EnsureParentFoldersInMap(root, relPath, foldersCopy);
                        updated = BuildSnapshot(root, filesCopy, foldersCopy);
                        _snapshot = updated;
                    }
                }
            }
        }
        else if (Directory.Exists(fullPath))
        {
            var dirInfo = new DirectoryInfo(fullPath);
            if (!dirInfo.Attributes.HasFlag(FileAttributes.Hidden) &&
                !dirInfo.Attributes.HasFlag(FileAttributes.ReparsePoint) &&
                !dirInfo.Name.StartsWith('.'))
            {
                var subFiles = new Dictionary<string, LessonFile>(StringComparer.OrdinalIgnoreCase);
                var subFolders = new Dictionary<string, FolderSearchResult>(StringComparer.OrdinalIgnoreCase);
                await ScanRecursiveAsync(fullPath, GetParentRelative(relPath), subFiles, subFolders, cancellationToken);

                lock (_snapshotLock)
                {
                    if (_snapshot != null && string.Equals(_snapshot.RootPath, root, StringComparison.OrdinalIgnoreCase))
                    {
                        var filesCopy = new Dictionary<string, LessonFile>(_snapshot.FilesByPath, StringComparer.OrdinalIgnoreCase);
                        var foldersCopy = new Dictionary<string, FolderSearchResult>(_snapshot.Folders, StringComparer.OrdinalIgnoreCase);

                        string prefix = relPath + "/";
                        foreach (var k in filesCopy.Keys.Where(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToList())
                            filesCopy.Remove(k);
                        foreach (var k in foldersCopy.Keys.Where(k =>
                            string.Equals(k, relPath, StringComparison.OrdinalIgnoreCase) ||
                            k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToList())
                            foldersCopy.Remove(k);

                        foreach (var kv in subFiles) filesCopy[kv.Key] = kv.Value;
                        foreach (var kv in subFolders) foldersCopy[kv.Key] = kv.Value;

                        updated = BuildSnapshot(root, filesCopy, foldersCopy);
                        _snapshot = updated;
                    }
                }
            }
        }

        if (updated != null)
        {
            ScheduleDiskSave(updated);
            IndexUpdated?.Invoke();
        }
    }

    private void ApplyRemoval(string root, string relPath)
    {
        IndexSnapshot? updated = null;
        string norm = NormalizeRelative(relPath);
        if (string.IsNullOrEmpty(norm))
            return;

        lock (_snapshotLock)
        {
            if (_snapshot == null || !string.Equals(_snapshot.RootPath, root, StringComparison.OrdinalIgnoreCase))
                return;

            var filesCopy = new Dictionary<string, LessonFile>(_snapshot.FilesByPath, StringComparer.OrdinalIgnoreCase);
            var foldersCopy = new Dictionary<string, FolderSearchResult>(_snapshot.Folders, StringComparer.OrdinalIgnoreCase);
            bool changed = filesCopy.Remove(norm);

            string prefix = norm + "/";
            foreach (var k in filesCopy.Keys.Where(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToList())
            {
                filesCopy.Remove(k);
                changed = true;
            }

            if (foldersCopy.Remove(norm))
                changed = true;

            foreach (var k in foldersCopy.Keys.Where(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToList())
            {
                foldersCopy.Remove(k);
                changed = true;
            }

            if (changed)
            {
                updated = BuildSnapshot(root, filesCopy, foldersCopy);
                _snapshot = updated;
            }
        }

        if (updated != null)
        {
            ScheduleDiskSave(updated);
            IndexUpdated?.Invoke();
        }
    }

    private async Task ScanRecursiveAsync(
        string currentFullPath,
        string relativeParentPath,
        Dictionary<string, LessonFile> filesByPath,
        Dictionary<string, FolderSearchResult> folders,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var dirInfo = new DirectoryInfo(currentFullPath);
        if (!dirInfo.Exists)
            return;

        string normDir = Path.GetFullPath(currentFullPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string normRoot = Path.GetFullPath(_pathProvider.CurrentLessonsRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        bool isRoot = string.Equals(normDir, normRoot, StringComparison.OrdinalIgnoreCase);

        string currentRel = isRoot
            ? string.Empty
            : (string.IsNullOrEmpty(relativeParentPath) ? dirInfo.Name : $"{relativeParentPath}/{dirInfo.Name}");

        // כלל אבטחה: תיקיות מוגנות (ותתי-התיקיות שלהן) אינן נכנסות לאינדקס כלל
        if (await _passwordService.IsFolderProtectedAsync(currentRel, cancellationToken))
            return;

        int directCount = 0;
        try
        {
            foreach (var file in dirInfo.EnumerateFiles())
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (file.Attributes.HasFlag(FileAttributes.Hidden) || file.Name.StartsWith('.'))
                    continue;

                if (!IsSupportedFile(file.Extension))
                    continue;

                string relFile = string.IsNullOrEmpty(currentRel) ? file.Name : $"{currentRel}/{file.Name}";
                filesByPath[relFile] = new LessonFile
                {
                    FileName = file.Name,
                    RelativePath = relFile,
                    FullPath = file.FullName,
                    SizeBytes = file.Length,
                    FileExtension = file.Extension,
                    LastModified = file.LastWriteTimeUtc,
                    Duration = null
                };
                directCount++;
            }
        }
        catch (UnauthorizedAccessException) { }
        catch (DirectoryNotFoundException) { }
        catch (PathTooLongException) { }
        catch (IOException) { }

        if (!string.IsNullOrEmpty(currentRel))
        {
            folders[currentRel] = new FolderSearchResult
            {
                Name = dirInfo.Name,
                RelativePath = currentRel,
                FullPath = dirInfo.FullName,
                FileCount = directCount
            };
        }

        try
        {
            foreach (var subDir in dirInfo.EnumerateDirectories())
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (subDir.Attributes.HasFlag(FileAttributes.ReparsePoint) ||
                    subDir.Attributes.HasFlag(FileAttributes.Hidden) ||
                    subDir.Name.StartsWith('.'))
                    continue;

                await ScanRecursiveAsync(subDir.FullName, currentRel, filesByPath, folders, cancellationToken);
            }
        }
        catch (UnauthorizedAccessException) { }
        catch (DirectoryNotFoundException) { }
        catch (PathTooLongException) { }
        catch (IOException) { }
    }

    private static IndexSnapshot BuildSnapshot(
        string rootPath,
        Dictionary<string, LessonFile> filesByPath,
        Dictionary<string, FolderSearchResult> folders)
    {
        var sizeAcc = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        var totalCountAcc = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var directCountAcc = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        // מבטיחים שכל תיקייה מוכרת (גם ריקה) תופיע במפת הגדלים עם 0
        sizeAcc[string.Empty] = 0;
        totalCountAcc[string.Empty] = 0;
        directCountAcc[string.Empty] = 0;

        foreach (var folderRel in folders.Keys)
        {
            sizeAcc[folderRel] = 0;
            totalCountAcc[folderRel] = 0;
            directCountAcc[folderRel] = 0;
        }

        foreach (var file in filesByPath.Values)
        {
            string folderRel = GetParentRelative(file.RelativePath);
            directCountAcc[folderRel] = directCountAcc.GetValueOrDefault(folderRel) + 1;

            // הוספת הגודל והכמות לכל תיקיות האב עד לשורש
            string cursor = folderRel;
            while (true)
            {
                sizeAcc[cursor] = sizeAcc.GetValueOrDefault(cursor) + file.SizeBytes;
                totalCountAcc[cursor] = totalCountAcc.GetValueOrDefault(cursor) + 1;

                if (string.IsNullOrEmpty(cursor))
                    break;
                cursor = GetParentRelative(cursor);
            }
        }

        var stats = new Dictionary<string, FolderIndexStats>(sizeAcc.Count, StringComparer.OrdinalIgnoreCase);
        foreach (var kv in sizeAcc)
        {
            stats[kv.Key] = new FolderIndexStats(
                kv.Value,
                totalCountAcc.GetValueOrDefault(kv.Key),
                directCountAcc.GetValueOrDefault(kv.Key));
        }

        return new IndexSnapshot(rootPath, DateTime.UtcNow, filesByPath, folders, stats);
    }

    private void TryLoadSnapshotFromDisk()
    {
        if (!File.Exists(_indexFilePath))
            return;

        try
        {
            string json = File.ReadAllText(_indexFilePath);
            var model = JsonSerializer.Deserialize<DiskIndexModel>(json);
            if (model == null ||
                !string.Equals(model.RootPath, _pathProvider.CurrentLessonsRoot, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            var filesByPath = new Dictionary<string, LessonFile>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in model.Files)
            {
                if (!string.IsNullOrEmpty(f.RelativePath))
                    filesByPath[NormalizeRelative(f.RelativePath)] = f;
            }

            var folders = new Dictionary<string, FolderSearchResult>(StringComparer.OrdinalIgnoreCase);
            foreach (var d in model.Folders)
            {
                if (!string.IsNullOrEmpty(d.RelativePath))
                    folders[NormalizeRelative(d.RelativePath)] = d;
            }

            _snapshot = BuildSnapshot(model.RootPath, filesByPath, folders);
        }
        catch
        {
            // קובץ אינדקס פגום - נתעלם ונבנה מחדש ברקע
        }
    }

    private void ScheduleDiskSave(IndexSnapshot snapshot)
    {
        if (_disposed) return;

        lock (_saveTimerLock)
        {
            _saveDebounceTimer?.Dispose();
            _saveDebounceTimer = new Timer(_ => SaveSnapshotToDisk(snapshot), null, TimeSpan.FromSeconds(5), Timeout.InfiniteTimeSpan);
        }
    }

    private void SaveSnapshotToDisk(IndexSnapshot snapshot)
    {
        try
        {
            string? dir = Path.GetDirectoryName(_indexFilePath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            var model = new DiskIndexModel
            {
                RootPath = snapshot.RootPath,
                SavedAtUtc = snapshot.SavedAtUtc,
                Files = snapshot.FilesByPath.Values.ToList(),
                Folders = snapshot.Folders.Values.ToList()
            };

            string tempPath = _indexFilePath + ".tmp";
            string json = JsonSerializer.Serialize(model);
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, _indexFilePath, overwrite: true);
        }
        catch { }
    }

    private static void EnsureParentFoldersInMap(string root, string relFilePath, Dictionary<string, FolderSearchResult> folders)
    {
        string cursor = GetParentRelative(relFilePath);
        while (!string.IsNullOrEmpty(cursor))
        {
            if (!folders.ContainsKey(cursor))
            {
                string name = cursor.Contains('/') ? cursor[(cursor.LastIndexOf('/') + 1)..] : cursor;
                folders[cursor] = new FolderSearchResult
                {
                    Name = name,
                    RelativePath = cursor,
                    FullPath = Path.Combine(root, cursor.Replace('/', Path.DirectorySeparatorChar)),
                    FileCount = 0
                };
            }
            cursor = GetParentRelative(cursor);
        }
    }

    private static string? TryToRelativePath(string root, string fullPath)
    {
        try
        {
            string normRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string normTarget = Path.GetFullPath(fullPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (!normTarget.StartsWith(normRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                return null;
            return normTarget[(normRoot.Length + 1)..].Replace('\\', '/').Trim('/');
        }
        catch
        {
            return null;
        }
    }

    private static string NormalizeRelative(string path) =>
        string.IsNullOrWhiteSpace(path) ? string.Empty : path.Trim().Replace('\\', '/').Trim('/');

    private static string GetParentRelative(string relPath)
    {
        if (string.IsNullOrEmpty(relPath)) return string.Empty;
        int idx = relPath.LastIndexOf('/');
        return idx < 0 ? string.Empty : relPath[..idx];
    }

    private static bool MatchesAllTokens(string name, string relPath, string[] tokens)
    {
        foreach (var token in tokens)
        {
            if (!name.Contains(token, StringComparison.OrdinalIgnoreCase) &&
                !relPath.Contains(token, StringComparison.OrdinalIgnoreCase))
                return false;
        }
        return true;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _rebuildCts?.Cancel();
        _rebuildCts?.Dispose();
        lock (_saveTimerLock)
        {
            _saveDebounceTimer?.Dispose();
        }
        _rebuildLock.Dispose();
    }

    private sealed class IndexSnapshot(
        string rootPath,
        DateTime savedAtUtc,
        Dictionary<string, LessonFile> filesByPath,
        Dictionary<string, FolderSearchResult> folders,
        Dictionary<string, FolderIndexStats> folderStats)
    {
        public string RootPath { get; } = rootPath;
        public DateTime SavedAtUtc { get; } = savedAtUtc;
        public Dictionary<string, LessonFile> FilesByPath { get; } = filesByPath;
        public Dictionary<string, FolderSearchResult> Folders { get; } = folders;
        public Dictionary<string, FolderIndexStats> FolderStats { get; } = folderStats;
    }

    private sealed class DiskIndexModel
    {
        public string RootPath { get; set; } = string.Empty;
        public DateTime SavedAtUtc { get; set; }
        public List<LessonFile> Files { get; set; } = [];
        public List<FolderSearchResult> Folders { get; set; } = [];
    }
}
