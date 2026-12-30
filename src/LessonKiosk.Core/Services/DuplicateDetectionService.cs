namespace LessonKiosk.Core.Services;

/// <summary>
/// מימוש שירות זיהוי קבצים כפולים בכונן היעד.
/// </summary>
public class DuplicateDetectionService : IDuplicateDetectionService
{
    private readonly IDestinationLockRegistry? _lockRegistry;

    public DuplicateDetectionService(IDestinationLockRegistry? lockRegistry = null)
    {
        _lockRegistry = lockRegistry;
    }

    /// <inheritdoc />
    public Task<DuplicateCheckResult> CheckDuplicateAsync(string sourceFilePath, string targetFilePath, CancellationToken cancellationToken = default)
    {
        var result = new DuplicateCheckResult
        {
            SuggestedAlternativePath = targetFilePath
        };

        if (!IsTaken(targetFilePath))
        {
            result.Exists = false;
            return Task.FromResult(result);
        }

        result.Exists = true;
        result.SuggestedAlternativePath = GenerateUniqueFilePath(targetFilePath);

        if (!File.Exists(sourceFilePath) || !File.Exists(targetFilePath))
        {
            return Task.FromResult(result);
        }

        var sourceInfo = new FileInfo(sourceFilePath);
        var targetInfo = new FileInfo(targetFilePath);

        result.HasSameSize = sourceInfo.Length == targetInfo.Length;

        return Task.FromResult(result);
    }

    /// <inheritdoc />
    public string GenerateUniqueFilePath(string targetFilePath)
    {
        if (!IsTaken(targetFilePath))
            return targetFilePath;

        string? dir = Path.GetDirectoryName(targetFilePath) ?? string.Empty;
        string nameWithoutExt = Path.GetFileNameWithoutExtension(targetFilePath);
        string ext = Path.GetExtension(targetFilePath);

        int counter = 1;
        string candidate;
        do
        {
            candidate = Path.Combine(dir, $"{nameWithoutExt} ({counter}){ext}");
            counter++;
        }
        while (IsTaken(candidate));

        return candidate;
    }

    private bool IsTaken(string path)
    {
        if (File.Exists(path))
            return true;

        if (_lockRegistry != null && _lockRegistry.IsLocked(path))
            return true;

        return false;
    }
}
