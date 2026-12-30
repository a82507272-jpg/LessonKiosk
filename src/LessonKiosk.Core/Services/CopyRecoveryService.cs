using LessonKiosk.Core.Models;

namespace LessonKiosk.Core.Services;

/// <summary>
/// מימוש שירות התאוששות מתקלות לניקוי קבצים זמניים יתומים (.tmp / .partial).
/// רץ בעליית האפליקציה (Startup) ובכל חיבור USB חדש (סעיף 9 באפיון הארכיטקטורה).
/// </summary>
public class CopyRecoveryService : ICopyRecoveryService
{
    private readonly ILogService? _logService;
    private readonly Func<IEnumerable<string>> _driveRootsProvider;

    public CopyRecoveryService(ILogService? logService = null, Func<IEnumerable<string>>? driveRootsProvider = null)
    {
        _logService = logService;
        _driveRootsProvider = driveRootsProvider ?? GetDefaultReadyDrives;
    }

    /// <inheritdoc />
    public async Task<int> RunStartupRecoveryAsync(IEnumerable<string>? driveRoots = null, CancellationToken cancellationToken = default)
    {
        var targets = (driveRoots ?? _driveRootsProvider()).ToList();
        int totalCleaned = 0;

        foreach (string drive in targets)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int cleanedOnDrive = await CleanDriveTempFilesAsync(drive, cancellationToken);
            totalCleaned += cleanedOnDrive;
        }

        try
        {
            string pendingDir = AppDataPaths.GetDefaultPendingDirectory();
            if (Directory.Exists(pendingDir))
            {
                var pendingDirInfo = new DirectoryInfo(pendingDir);
                foreach (var file in pendingDirInfo.EnumerateFiles("*.partial", SearchOption.AllDirectories))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    try
                    {
                        file.Delete();
                        totalCleaned++;
                    }
                    catch
                    {
                        // התעלמות משגיאות אם קובץ נעול כרגע
                    }
                }
            }
        }
        catch
        {
            // התעלמות משגיאות גישה לתיקיית ההגשות
        }

        if (totalCleaned > 0 && _logService != null)
        {
            await _logService.WriteLogAsync(new LogEntry
            {
                Category = LogCategory.System,
                Severity = LogSeverity.Info,
                Action = "StartupRecoveryCleaned",
                Message = $"נוקו {totalCleaned} קבצים/תיקיות חלקיים מהפעלה קודמת שנקטעה.",
                Details = new Dictionary<string, string>
                {
                    ["CleanedItemsCount"] = totalCleaned.ToString(),
                    ["ScannedDrivesCount"] = targets.Count.ToString()
                }
            }, cancellationToken);
        }

        return totalCleaned;
    }

    /// <inheritdoc />
    public Task<int> CleanDriveTempFilesAsync(string driveRootPath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(driveRootPath))
            return Task.FromResult(0);

        return Task.Run(() =>
        {
            int cleanedCount = 0;
            try
            {
                string tmpPath = Path.Combine(driveRootPath, ".tmp");
                if (!Directory.Exists(tmpPath))
                {
                    return 0;
                }

                var tmpDir = new DirectoryInfo(tmpPath);

                // ניקוי תיקיות עבודה זמניות (למשל .tmp/<jobId>/)
                foreach (var jobDir in tmpDir.EnumerateDirectories())
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    try
                    {
                        jobDir.Delete(recursive: true);
                        cleanedCount++;
                    }
                    catch
                    {
                        // התעלמות משגיאות במקרה של קובץ נעול כרגע
                    }
                }

                // ניקוי קבצים בודדים יתומים (.partial וכו') ישירות תחת .tmp
                foreach (var file in tmpDir.EnumerateFiles("*", SearchOption.TopDirectoryOnly))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    try
                    {
                        file.Delete();
                        cleanedCount++;
                    }
                    catch
                    {
                        // התעלמות
                    }
                }

                // אם תיקיית .tmp התרוקנה לחלוטין - נמחק אותה
                if (!tmpDir.EnumerateFileSystemInfos().Any())
                {
                    try { tmpDir.Delete(); } catch { }
                }
            }
            catch
            {
                // התעלמות אם הכונן אינו נגיש כרגע
            }

            return cleanedCount;
        }, cancellationToken);
    }

    /// <inheritdoc />
    public Task CleanJobTempFolderAsync(string driveRootPath, string jobId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(driveRootPath) || string.IsNullOrWhiteSpace(jobId))
            return Task.CompletedTask;

        return Task.Run(() =>
        {
            try
            {
                string jobTempDir = Path.Combine(driveRootPath, ".tmp", jobId);
                if (Directory.Exists(jobTempDir))
                {
                    Directory.Delete(jobTempDir, recursive: true);
                }
            }
            catch
            {
                // התעלמות משגיאות מחיקה
            }
        }, cancellationToken);
    }

    private static IEnumerable<string> GetDefaultReadyDrives()
    {
        try
        {
            return System.IO.DriveInfo.GetDrives()
                .Where(d => d.IsReady)
                .Select(d => d.RootDirectory.FullName)
                .ToList();
        }
        catch
        {
            return [];
        }
    }
}
