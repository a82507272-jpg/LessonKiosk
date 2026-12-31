using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using LessonKiosk.Core.Constants;
using LessonKiosk.Core.Exceptions;
using LessonKiosk.Core.Models;

namespace LessonKiosk.Core.Services;

public class PriEtzChaimService : IPriEtzChaimService
{
    private static readonly Regex IdTokenRegex = new(
        @"(?<![A-Za-z0-9])(?:[A-Za-z]{1,2}[\s\-]?\d{6,9}|\d(?:[\s\-]?\d){5,8})(?![A-Za-z0-9])",
        RegexOptions.Compiled);

    private static readonly Regex TrimSeparatorsRegex = new(@"^[\s\-_()\[\].,]+|[\s\-_()\[\].,]+$", RegexOptions.Compiled);
    private static readonly Regex MultiSpaceRegex = new(@"\s{2,}", RegexOptions.Compiled);

    private readonly string _rootDir;
    private readonly string _metaPath;
    private readonly ILogService? _logService;
    private readonly SemaphoreSlim _swapLock = new(1, 1);
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, Dictionary<string, long>> _studentFolderSizes =
        new(StringComparer.OrdinalIgnoreCase);

    public event EventHandler<PriEtzChaimImportProgress>? ImportProgressChanged;

    public string RootDirectory => _rootDir;

    private string StagingDirectory => _rootDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + ".staging";
    private string OldDirectory => _rootDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + ".old";

    public PriEtzChaimService(
        string? rootDirectory = null,
        string? metaFilePath = null,
        ILogService? logService = null)
    {
        _rootDir = Path.GetFullPath(rootDirectory ?? AppDataPaths.GetDefaultPriEtzChaimDirectory());
        _metaPath = Path.GetFullPath(metaFilePath ?? AppDataPaths.GetDefaultConfigPath("pri_etz_chaim_meta.json"));
        _logService = logService;
    }

    public void RecoverIfNeeded()
    {
        try
        {
            if (!Directory.Exists(_rootDir) && Directory.Exists(OldDirectory))
            {
                Directory.Move(OldDirectory, _rootDir);
            }

            if (Directory.Exists(StagingDirectory))
            {
                TryDeleteDirectory(StagingDirectory);
            }

            if (Directory.Exists(_rootDir) && Directory.Exists(OldDirectory))
            {
                TryDeleteDirectory(OldDirectory);
            }
            _studentFolderSizes.Clear();
        }
        catch (Exception ex)
        {
            _ = _logService?.WriteLogAsync(new LogEntry
            {
                Category = LogCategory.System,
                Severity = LogSeverity.Warning,
                Action = "PriEtzChaimRecoveryWarning",
                Message = $"אזהרה בהתאוששות שאריות ייבוא פרי עץ חיים: {ex.Message}"
            });
        }
    }

    public PriEtzChaimStatus GetStatus()
    {
        if (!Directory.Exists(_rootDir))
            return new PriEtzChaimStatus(false, ReadLastUpdatedUtc(), 0);

        int count = IndexStudents(_rootDir).Students.Count;
        return new PriEtzChaimStatus(count > 0, ReadLastUpdatedUtc(), count);
    }

    public PriEtzChaimLookupResult LookupById(string rawId)
    {
        string normalized = NormalizeId(rawId);
        var lastUpdated = ReadLastUpdatedUtc();
        if (string.IsNullOrEmpty(normalized))
            return new PriEtzChaimLookupResult(false, null, null, null, lastUpdated, "נא להזין מספר ת.ז. או דרכון תקין.");

        if (!Directory.Exists(_rootDir))
            return new PriEtzChaimLookupResult(false, normalized, null, null, lastUpdated, "טרם הועלו קבצי פרי עץ חיים לעמדה.");

        var index = IndexStudents(_rootDir);
        if (index.Duplicates.ContainsKey(normalized))
        {
            return new PriEtzChaimLookupResult(
                false,
                normalized,
                null,
                null,
                lastUpdated,
                "נמצאו מספר תיקיות עם אותו מספר מזהה. יש לפנות לאחראי פרי עץ חיים.");
        }

        if (!index.Students.TryGetValue(normalized, out var student))
        {
            return new PriEtzChaimLookupResult(false, normalized, null, null, lastUpdated, "לא נמצאה תיקייה למספר זה.");
        }

        return new PriEtzChaimLookupResult(true, normalized, student.DisplayName, student.FolderPath, lastUpdated);
    }

    public PriEtzChaimBrowseResult Browse(string rawId, string? relativeSubPath = null)
    {
        var studentRoot = ResolveStudentRootOrThrow(rawId);
        string cleanRel = NormalizeRelativePath(relativeSubPath);
        string targetDir = string.IsNullOrEmpty(cleanRel)
            ? studentRoot
            : ValidateBoundary(Path.Combine(studentRoot, cleanRel), studentRoot);

        if (!Directory.Exists(targetDir))
            return new PriEtzChaimBrowseResult(cleanRel, [], []);

        var sizeMap = GetOrBuildStudentFolderSizes(studentRoot);

        var folders = new List<PriEtzChaimFolderItem>();
        foreach (var dir in EnumerateSafeDirectories(targetDir))
        {
            string name = Path.GetFileName(dir);
            string rel = string.IsNullOrEmpty(cleanRel) ? name : $"{cleanRel}/{name}";
            int subCount = 0;
            try
            {
                subCount = EnumerateSafeDirectories(dir).Count();
            }
            catch { }

            long? folderSize = sizeMap.TryGetValue(rel, out long bytes) ? bytes : null;
            folders.Add(new PriEtzChaimFolderItem(name, rel, subCount, folderSize));
        }

        var files = new List<LessonFile>();
        foreach (var filePath in EnumerateSafeDocumentFiles(targetDir))
        {
            var fi = new FileInfo(filePath);
            string rel = string.IsNullOrEmpty(cleanRel) ? fi.Name : $"{cleanRel}/{fi.Name}";
            files.Add(ToLessonFile(fi, rel));
        }

        return new PriEtzChaimBrowseResult(cleanRel, folders, files);
    }

    public List<LessonFile> GetFolderFiles(string rawId, string? relativeSubPath = null)
    {
        var studentRoot = ResolveStudentRootOrThrow(rawId);
        string cleanRel = NormalizeRelativePath(relativeSubPath);
        string targetDir = string.IsNullOrEmpty(cleanRel)
            ? studentRoot
            : ValidateBoundary(Path.Combine(studentRoot, cleanRel), studentRoot);

        if (!Directory.Exists(targetDir))
            return [];

        var result = new List<LessonFile>();
        CollectDocumentFilesRecursive(targetDir, studentRoot, result);
        return result;
    }

    public PriEtzChaimImportPreview PreviewImport(string sourceFolderPath)
    {
        if (string.IsNullOrWhiteSpace(sourceFolderPath) || !Directory.Exists(sourceFolderPath))
            throw new DirectoryNotFoundException("תיקיית המקור שנבחרה אינה קיימת.");

        string fullSource = Path.GetFullPath(sourceFolderPath);
        var index = IndexStudents(fullSource);
        int totalFiles = 0;
        long totalBytes = 0;
        var emptyFolders = new List<string>();

        foreach (var student in index.Students.Values)
        {
            int folderFiles = 0;
            long folderBytes = 0;
            CountDocumentFilesRecursive(student.FolderPath, ref folderFiles, ref folderBytes);
            if (folderFiles == 0)
            {
                emptyFolders.Add(Path.GetFileName(student.FolderPath));
            }
            totalFiles += folderFiles;
            totalBytes += folderBytes;
        }

        var duplicateGroups = index.Duplicates
            .OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
            .Select(kv => new PriEtzChaimDuplicateGroup(kv.Key, kv.Value))
            .ToList();

        return new PriEtzChaimImportPreview(
            index.Students.Count,
            totalFiles,
            totalBytes,
            index.MissingIdFolders,
            duplicateGroups,
            emptyFolders);
    }

    public async Task<PriEtzChaimImportResult> ImportFromFolderAsync(
        string sourceFolderPath,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sourceFolderPath) || !Directory.Exists(sourceFolderPath))
            return new PriEtzChaimImportResult(false, 0, 0, 0, ReadLastUpdatedUtc(), "תיקיית המקור שנבחרה אינה קיימת.");

        string fullSource = Path.GetFullPath(sourceFolderPath);
        var preview = PreviewImport(fullSource);
        if (preview.ValidStudentCount == 0)
        {
            return new PriEtzChaimImportResult(
                false,
                0,
                preview.TotalFileCount,
                preview.TotalBytes,
                ReadLastUpdatedUtc(),
                "לא נמצאו תיקיות בחורים תקינות בתיקייה שנבחרה. המאגר הקיים לא שונה.");
        }

        string? parentDir = Path.GetDirectoryName(_rootDir);
        if (!string.IsNullOrEmpty(parentDir))
            Directory.CreateDirectory(parentDir);

        string driveRoot = Path.GetPathRoot(_rootDir) ?? _rootDir;
        var driveInfo = new System.IO.DriveInfo(driveRoot);
        long requiredBytes = preview.TotalBytes + (16L * 1024 * 1024);
        if (driveInfo.IsReady && driveInfo.AvailableFreeSpace < requiredBytes)
        {
            return new PriEtzChaimImportResult(
                false,
                preview.ValidStudentCount,
                preview.TotalFileCount,
                preview.TotalBytes,
                ReadLastUpdatedUtc(),
                "אין מספיק שטח פנוי במחשב להשלמת הייבוא.");
        }

        await _swapLock.WaitAsync(cancellationToken);
        try
        {
            RecoverIfNeeded();

            if (Directory.Exists(StagingDirectory))
                TryDeleteDirectory(StagingDirectory);

            Directory.CreateDirectory(StagingDirectory);

            var copyState = new ImportCopyState(preview.TotalFileCount, preview.TotalBytes);
            await Task.Run(() => CopyFilteredDirectoryRecursive(fullSource, StagingDirectory, copyState, cancellationToken), cancellationToken);
            EmitProgress("copying", copyState.ProcessedFiles, copyState.TotalFiles, copyState.ProcessedBytes, copyState.TotalBytes, string.Empty, 100);

            // Atomic swap with short retry for AV/Defender locks and rollback on failure.
            EmitProgress("swapping", 0, 1, 0, 0, "מחליף מאגר...", 0);
            bool movedLiveToOld = false;
            try
            {
                if (Directory.Exists(_rootDir))
                {
                    await MoveDirectoryWithRetryAsync(_rootDir, OldDirectory, cancellationToken);
                    movedLiveToOld = true;
                }

                await MoveDirectoryWithRetryAsync(StagingDirectory, _rootDir, cancellationToken);
            }
            catch (Exception ex)
            {
                if (movedLiveToOld && !Directory.Exists(_rootDir) && Directory.Exists(OldDirectory))
                {
                    try { Directory.Move(OldDirectory, _rootDir); } catch { }
                }

                _ = _logService?.WriteLogAsync(new LogEntry
                {
                    Category = LogCategory.Admin,
                    Severity = LogSeverity.Error,
                    Action = "PriEtzChaimImportFailed",
                    Message = $"החלפת תיקיית פרי עץ חיים נכשלה: {ex.Message}"
                });

                return new PriEtzChaimImportResult(
                    false,
                    preview.ValidStudentCount,
                    preview.TotalFileCount,
                    preview.TotalBytes,
                    ReadLastUpdatedUtc(),
                    $"החלפת המאגר נכשלה (הנתונים הקודמים נשמרו): {ex.Message}");
            }

            if (Directory.Exists(OldDirectory))
            {
                await Task.Run(() => DeleteDirectoryWithProgress(OldDirectory, cancellationToken), cancellationToken);
            }

            _studentFolderSizes.Clear();

            var updatedAt = DateTimeOffset.UtcNow;
            WriteLastUpdatedUtc(updatedAt);
            EmitProgress("completed", preview.TotalFileCount, preview.TotalFileCount, preview.TotalBytes, preview.TotalBytes, string.Empty, 100);

            _ = _logService?.WriteLogAsync(new LogEntry
            {
                Category = LogCategory.Admin,
                Severity = LogSeverity.Info,
                Action = "PriEtzChaimImportCompleted",
                Message = $"ייבוא פרי עץ חיים הושלם: {preview.ValidStudentCount} בחורים, {preview.TotalFileCount} קבצים"
            });

            return new PriEtzChaimImportResult(
                true,
                preview.ValidStudentCount,
                preview.TotalFileCount,
                preview.TotalBytes,
                updatedAt);
        }
        finally
        {
            if (Directory.Exists(StagingDirectory))
                TryDeleteDirectory(StagingDirectory);

            _swapLock.Release();
        }
    }

    private Dictionary<string, long> GetOrBuildStudentFolderSizes(string studentRoot)
    {
        return _studentFolderSizes.GetOrAdd(studentRoot, root =>
        {
            var sizes = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            ComputeFolderSizeRecursive(root, string.Empty, sizes);
            return sizes;
        });
    }

    private static long ComputeFolderSizeRecursive(string currentDir, string relPath, Dictionary<string, long> sizes)
    {
        long total = 0;
        foreach (var filePath in EnumerateSafeDocumentFiles(currentDir))
        {
            try
            {
                total += new FileInfo(filePath).Length;
            }
            catch { }
        }

        foreach (var subDir in EnumerateSafeDirectories(currentDir))
        {
            string name = Path.GetFileName(subDir);
            string subRel = string.IsNullOrEmpty(relPath) ? name : $"{relPath}/{name}";
            total += ComputeFolderSizeRecursive(subDir, subRel, sizes);
        }

        if (!string.IsNullOrEmpty(relPath))
        {
            sizes[relPath] = total;
        }
        return total;
    }

    public static (string? NormalizedId, string DisplayName) ParseFolderName(string folderName)
    {
        if (string.IsNullOrWhiteSpace(folderName))
            return (null, "תלמיד");

        string cleaned = StripFormatChars(folderName);
        var matches = IdTokenRegex.Matches(cleaned);
        if (matches.Count == 0)
            return (null, "תלמיד");

        Match? chosen = null;
        string? chosenNormalized = null;

        if (matches.Count == 1)
        {
            chosen = matches[0];
            chosenNormalized = NormalizeId(chosen.Value);
        }
        else
        {
            // Silent tiebreaker: prefer a numeric candidate that passes Israeli ID Luhn check.
            foreach (Match m in matches)
            {
                string norm = NormalizeId(m.Value);
                if (norm.Length == 9 && norm.All(char.IsDigit) && PassesLuhn(norm))
                {
                    chosen = m;
                    chosenNormalized = norm;
                    break;
                }
            }

            if (chosen == null)
            {
                chosen = matches[0];
                chosenNormalized = NormalizeId(chosen.Value);
            }
        }

        if (string.IsNullOrEmpty(chosenNormalized))
            return (null, "תלמיד");

        string withoutId = cleaned.Remove(chosen.Index, chosen.Length);
        withoutId = MultiSpaceRegex.Replace(withoutId, " ");
        string displayName = TrimSeparatorsRegex.Replace(withoutId, string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(displayName))
            displayName = "תלמיד";

        return (chosenNormalized, displayName);
    }

    public static string NormalizeId(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return string.Empty;

        var stripped = StripFormatChars(raw);
        var sb = new StringBuilder(stripped.Length);
        foreach (char c in stripped)
        {
            if (char.IsLetterOrDigit(c) && c < 128)
                sb.Append(char.ToUpperInvariant(c));
        }

        string token = sb.ToString();
        if (token.Length is 8 or 9 && token.All(char.IsDigit))
            return token.PadLeft(9, '0');

        return token;
    }

    private string ResolveStudentRootOrThrow(string rawId)
    {
        var lookup = LookupById(rawId);
        if (!lookup.Found || string.IsNullOrEmpty(lookup.FolderPath))
            throw new UnauthorizedFolderAccessException("לא נמצאה תיקייה מורשית עבור מספר המזהה.");

        return ValidateBoundary(lookup.FolderPath, _rootDir);
    }

    private static string ValidateBoundary(string candidatePath, string rootPath)
    {
        string fullCandidate = Path.GetFullPath(candidatePath);
        string fullRoot = Path.GetFullPath(rootPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (!string.Equals(fullCandidate, fullRoot, StringComparison.OrdinalIgnoreCase) &&
            !fullCandidate.StartsWith(fullRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            throw new UnauthorizedFolderAccessException(candidatePath);
        }

        return fullCandidate;
    }

    private static string NormalizeRelativePath(string? relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
            return string.Empty;

        return relativePath.Replace('\\', '/').Trim().Trim('/');
    }

    private sealed record StudentFolderEntry(string NormalizedId, string DisplayName, string FolderPath);

    private sealed record StudentIndex(
        Dictionary<string, StudentFolderEntry> Students,
        Dictionary<string, List<string>> Duplicates,
        List<string> MissingIdFolders);

    private static StudentIndex IndexStudents(string rootDir)
    {
        var byId = new Dictionary<string, List<StudentFolderEntry>>(StringComparer.OrdinalIgnoreCase);
        var missing = new List<string>();

        foreach (var dir in EnumerateSafeDirectories(rootDir))
        {
            string folderName = Path.GetFileName(dir);
            var (id, displayName) = ParseFolderName(folderName);
            if (string.IsNullOrEmpty(id))
            {
                missing.Add(folderName);
                continue;
            }

            if (!byId.TryGetValue(id, out var list))
            {
                list = [];
                byId[id] = list;
            }

            list.Add(new StudentFolderEntry(id, displayName, Path.GetFullPath(dir)));
        }

        var students = new Dictionary<string, StudentFolderEntry>(StringComparer.OrdinalIgnoreCase);
        var duplicates = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var (id, entries) in byId)
        {
            if (entries.Count == 1)
            {
                students[id] = entries[0];
            }
            else
            {
                duplicates[id] = entries.Select(e => Path.GetFileName(e.FolderPath)).ToList();
            }
        }

        return new StudentIndex(students, duplicates, missing);
    }

    private static IEnumerable<string> EnumerateSafeDirectories(string dir)
    {
        foreach (var sub in Directory.EnumerateDirectories(dir))
        {
            if (IsSafeEntry(sub))
                yield return sub;
        }
    }

    private static IEnumerable<string> EnumerateSafeDocumentFiles(string dir)
    {
        foreach (var file in Directory.EnumerateFiles(dir))
        {
            string name = Path.GetFileName(file);
            if (name.StartsWith("~$", StringComparison.Ordinal))
                continue;
            if (!IsSafeEntry(file))
                continue;
            if (!DocumentConstants.SupportedDocumentExtensions.Contains(Path.GetExtension(file)))
                continue;
            yield return file;
        }
    }

    private static bool IsSafeEntry(string path)
    {
        try
        {
            var attrs = File.GetAttributes(path);
            if ((attrs & FileAttributes.Hidden) != 0) return false;
            if ((attrs & FileAttributes.System) != 0) return false;
            if ((attrs & FileAttributes.ReparsePoint) != 0) return false;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static void CollectDocumentFilesRecursive(string currentDir, string studentRoot, List<LessonFile> output)
    {
        foreach (var filePath in EnumerateSafeDocumentFiles(currentDir))
        {
            var fi = new FileInfo(filePath);
            string rel = Path.GetRelativePath(studentRoot, fi.FullName).Replace('\\', '/');
            output.Add(ToLessonFile(fi, rel));
        }

        foreach (var sub in EnumerateSafeDirectories(currentDir))
        {
            CollectDocumentFilesRecursive(sub, studentRoot, output);
        }
    }

    private static void CountDocumentFilesRecursive(string currentDir, ref int count, ref long bytes)
    {
        foreach (var filePath in EnumerateSafeDocumentFiles(currentDir))
        {
            count++;
            try { bytes += new FileInfo(filePath).Length; } catch { }
        }

        foreach (var sub in EnumerateSafeDirectories(currentDir))
        {
            CountDocumentFilesRecursive(sub, ref count, ref bytes);
        }
    }

    private void CopyFilteredDirectoryRecursive(string sourceDir, string destDir, ImportCopyState state, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(destDir);

        foreach (var file in EnumerateSafeDocumentFiles(sourceDir))
        {
            cancellationToken.ThrowIfCancellationRequested();
            string fileName = Path.GetFileName(file);
            string destFile = Path.Combine(destDir, fileName);
            long fileLen = 0;
            try { fileLen = new FileInfo(file).Length; } catch { }
            File.Copy(file, destFile, overwrite: true);

            state.ProcessedFiles++;
            state.ProcessedBytes += fileLen;
            if (state.ShouldEmit())
            {
                int pct = state.TotalBytes > 0
                    ? (int)Math.Clamp(state.ProcessedBytes * 100 / state.TotalBytes, 0, 100)
                    : (state.TotalFiles > 0 ? (int)Math.Clamp(state.ProcessedFiles * 100 / state.TotalFiles, 0, 100) : 100);
                EmitProgress("copying", state.ProcessedFiles, state.TotalFiles, state.ProcessedBytes, state.TotalBytes, fileName, pct);
            }
        }

        foreach (var sub in EnumerateSafeDirectories(sourceDir))
        {
            cancellationToken.ThrowIfCancellationRequested();
            string destSub = Path.Combine(destDir, Path.GetFileName(sub));
            CopyFilteredDirectoryRecursive(sub, destSub, state, cancellationToken);
        }
    }

    private void DeleteDirectoryWithProgress(string path, CancellationToken cancellationToken)
    {
        try
        {
            if (!Directory.Exists(path)) return;
            var allFiles = Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories).ToList();
            int total = allFiles.Count;
            int deleted = 0;
            var lastEmit = DateTime.UtcNow;

            EmitProgress("deleting", 0, total, 0, 0, string.Empty, total == 0 ? 100 : 0);

            foreach (var file in allFiles)
            {
                cancellationToken.ThrowIfCancellationRequested();
                string name = Path.GetFileName(file);
                try { File.Delete(file); } catch { }
                deleted++;

                var now = DateTime.UtcNow;
                if (deleted == total || (now - lastEmit).TotalMilliseconds >= 80)
                {
                    lastEmit = now;
                    int pct = total > 0 ? (int)Math.Clamp(deleted * 100 / total, 0, 100) : 100;
                    EmitProgress("deleting", deleted, total, 0, 0, name, pct);
                }
            }
        }
        catch { }
        finally
        {
            TryDeleteDirectory(path);
        }
    }

    private void EmitProgress(string phase, int processedFiles, int totalFiles, long processedBytes, long totalBytes, string currentItem, int percent)
    {
        try
        {
            ImportProgressChanged?.Invoke(
                this,
                new PriEtzChaimImportProgress(phase, processedFiles, totalFiles, processedBytes, totalBytes, currentItem, percent));
        }
        catch { }
    }

    private sealed class ImportCopyState(int totalFiles, long totalBytes)
    {
        public int TotalFiles { get; } = totalFiles;
        public long TotalBytes { get; } = totalBytes;
        public int ProcessedFiles { get; set; }
        public long ProcessedBytes { get; set; }
        private DateTime _lastEmitUtc = DateTime.MinValue;

        public bool ShouldEmit()
        {
            var now = DateTime.UtcNow;
            if (ProcessedFiles == TotalFiles || (now - _lastEmitUtc).TotalMilliseconds >= 80)
            {
                _lastEmitUtc = now;
                return true;
            }
            return false;
        }
    }

    private static async Task MoveDirectoryWithRetryAsync(string source, string destination, CancellationToken cancellationToken)
    {
        for (int attempt = 0; attempt < 5; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                Directory.Move(source, destination);
                return;
            }
            catch (IOException) when (attempt < 4)
            {
                await Task.Delay(250 * (attempt + 1), cancellationToken);
            }
            catch (UnauthorizedAccessException) when (attempt < 4)
            {
                await Task.Delay(250 * (attempt + 1), cancellationToken);
            }
        }
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
                Directory.Delete(path, recursive: true);
        }
        catch { }
    }

    private static LessonFile ToLessonFile(FileInfo fi, string relativePath) => new()
    {
        FileName = fi.Name,
        RelativePath = relativePath,
        FullPath = fi.FullName,
        SizeBytes = fi.Length,
        FileExtension = fi.Extension.ToLowerInvariant(),
        LastModified = fi.LastWriteTimeUtc,
        Duration = TimeSpan.Zero
    };

    private static string StripFormatChars(string input)
    {
        var sb = new StringBuilder(input.Length);
        foreach (char c in input)
        {
            if (char.GetUnicodeCategory(c) != UnicodeCategory.Format)
                sb.Append(c);
        }
        return sb.ToString();
    }

    private static bool PassesLuhn(string digits)
    {
        int sum = 0;
        for (int i = 0; i < digits.Length; i++)
        {
            int val = (digits[i] - '0') * ((i % 2 == 0) ? 1 : 2);
            if (val > 9) val -= 9;
            sum += val;
        }
        return sum % 10 == 0;
    }

    private DateTimeOffset? ReadLastUpdatedUtc()
    {
        try
        {
            if (!File.Exists(_metaPath))
                return null;
            using var doc = JsonDocument.Parse(File.ReadAllText(_metaPath));
            if (doc.RootElement.TryGetProperty("lastUpdatedUtc", out var prop) &&
                DateTimeOffset.TryParse(prop.GetString(), out var dto))
            {
                return dto;
            }
        }
        catch { }
        return null;
    }

    private void WriteLastUpdatedUtc(DateTimeOffset updatedAt)
    {
        string? dir = Path.GetDirectoryName(_metaPath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        string json = JsonSerializer.Serialize(new { lastUpdatedUtc = updatedAt.ToString("O") });
        string tmp = _metaPath + ".tmp";
        File.WriteAllText(tmp, json);
        File.Move(tmp, _metaPath, overwrite: true);
    }
}
