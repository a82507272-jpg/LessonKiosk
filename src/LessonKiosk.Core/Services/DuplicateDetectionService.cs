using System.Security.Cryptography;

namespace LessonKiosk.Core.Services;

/// <summary>
/// מימוש שירות זיהוי קבצים כפולים בכונן היעד.
/// </summary>
public class DuplicateDetectionService : IDuplicateDetectionService
{
    /// <inheritdoc />
    public async Task<DuplicateCheckResult> CheckDuplicateAsync(string sourceFilePath, string targetFilePath, CancellationToken cancellationToken = default)
    {
        var result = new DuplicateCheckResult
        {
            SuggestedAlternativePath = targetFilePath
        };

        if (!File.Exists(targetFilePath))
        {
            result.Exists = false;
            return result;
        }

        result.Exists = true;
        result.SuggestedAlternativePath = GenerateUniqueFilePath(targetFilePath);

        if (!File.Exists(sourceFilePath))
        {
            return result;
        }

        var sourceInfo = new FileInfo(sourceFilePath);
        var targetInfo = new FileInfo(targetFilePath);

        result.HasSameSize = sourceInfo.Length == targetInfo.Length;

        // בדיקת תוכן ע"י Hash רק אם הגודל זהה (אופטימיזציה למהירות)
        if (result.HasSameSize)
        {
            result.HasSameContent = await CompareFileHashesAsync(sourceFilePath, targetFilePath, cancellationToken);
        }

        return result;
    }

    /// <inheritdoc />
    public string GenerateUniqueFilePath(string targetFilePath)
    {
        if (!File.Exists(targetFilePath))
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
        while (File.Exists(candidate));

        return candidate;
    }

    private static async Task<bool> CompareFileHashesAsync(string file1, string file2, CancellationToken cancellationToken)
    {
        try
        {
            await using var stream1 = new FileStream(file1, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, true);
            await using var stream2 = new FileStream(file2, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, true);

            byte[] hash1 = await SHA256.HashDataAsync(stream1, cancellationToken);
            byte[] hash2 = await SHA256.HashDataAsync(stream2, cancellationToken);

            return CryptographicOperations.FixedTimeEquals(hash1, hash2);
        }
        catch
        {
            return false;
        }
    }
}
