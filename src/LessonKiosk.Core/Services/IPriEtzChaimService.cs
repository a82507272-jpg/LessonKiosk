using LessonKiosk.Core.Models;

namespace LessonKiosk.Core.Services;

public record PriEtzChaimStatus(bool HasData, DateTimeOffset? LastUpdatedUtc, int StudentCount);

public record PriEtzChaimLookupResult(
    bool Found,
    string? NormalizedId,
    string? DisplayName,
    string? FolderPath,
    DateTimeOffset? LastUpdatedUtc,
    string? Error = null);

public record PriEtzChaimFolderItem(string Name, string RelativePath, int SubFolderCount, long? TotalSizeBytes = null);

public record PriEtzChaimBrowseResult(
    string CurrentPath,
    List<PriEtzChaimFolderItem> Folders,
    List<LessonFile> Files);

public record PriEtzChaimDuplicateGroup(string Id, List<string> FolderNames);

public record PriEtzChaimImportPreview(
    int ValidStudentCount,
    int TotalFileCount,
    long TotalBytes,
    List<string> MissingIdFolders,
    List<PriEtzChaimDuplicateGroup> DuplicateIdGroups,
    List<string> EmptyFolders);

public record PriEtzChaimImportResult(
    bool Success,
    int ValidStudentCount,
    int TotalFileCount,
    long TotalBytes,
    DateTimeOffset? LastUpdatedUtc,
    string? Error = null);

public record PriEtzChaimImportProgress(
    string Phase,
    int ProcessedFiles,
    int TotalFiles,
    long ProcessedBytes,
    long TotalBytes,
    string CurrentItem,
    int Percent);

public interface IPriEtzChaimService
{
    event EventHandler<PriEtzChaimImportProgress>? ImportProgressChanged;
    string RootDirectory { get; }
    void RecoverIfNeeded();
    PriEtzChaimStatus GetStatus();
    PriEtzChaimLookupResult LookupById(string rawId);
    PriEtzChaimBrowseResult Browse(string rawId, string? relativeSubPath = null);
    List<LessonFile> GetFolderFiles(string rawId, string? relativeSubPath = null);
    PriEtzChaimImportPreview PreviewImport(string sourceFolderPath);
    Task<PriEtzChaimImportResult> ImportFromFolderAsync(string sourceFolderPath, CancellationToken cancellationToken = default);
}
