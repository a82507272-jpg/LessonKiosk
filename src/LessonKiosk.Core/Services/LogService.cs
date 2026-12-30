using System.Globalization;
using System.Text.Json;
using LessonKiosk.Core.Models;

namespace LessonKiosk.Core.Services;

/// <summary>
/// מימוש שירות יומן הפעילות המקומי (LogService).
/// כותב אירועים באופן אטומי לקובצי JSONL מקומיים תחת data/logs/.
/// </summary>
public class LogService : ILogService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false
    };

    private readonly string _logsDirectory;
    private readonly SemaphoreSlim _fileLock = new(1, 1);

    public LogService(string? logsDirectory = null)
    {
        _logsDirectory = logsDirectory ?? AppDataPaths.GetDefaultLogsDirectory();
    }

    /// <inheritdoc />
    public async Task WriteLogAsync(LogEntry entry, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);

        EnsureLogsDirectoryExists();

        string line = JsonSerializer.Serialize(entry, JsonOptions);
        string currentLogFile = GetCurrentLogFilePath(entry.Timestamp);

        await _fileLock.WaitAsync(cancellationToken);
        try
        {
            await File.AppendAllLinesAsync(currentLogFile, [line], cancellationToken);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[LogService Error] Failed to write log: {ex.Message}");
        }
        finally
        {
            _fileLock.Release();
        }
    }

    /// <inheritdoc />
    public Task RecordCopyAsync(CopyJob job, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(job);

        var entry = new LogEntry
        {
            Timestamp = DateTimeOffset.UtcNow,
            Category = LogCategory.Copy,
            Severity = job.Status switch
            {
                CopyJobStatus.Completed => LogSeverity.Info,
                CopyJobStatus.CompletedWithErrors => LogSeverity.Warning,
                CopyJobStatus.Faulted => LogSeverity.Error,
                CopyJobStatus.Cancelled => LogSeverity.Warning,
                _ => LogSeverity.Info
            },
            Action = $"Copy_{job.Status}",
            Message = $"העתקת שיעורים לכונן {job.TargetDrive}: {job.FilesCompleted}/{job.TotalFiles} קבצים הושלמו בהצלחה ({job.BytesTransferred:N0} בתים).",
            Details = new Dictionary<string, string>
            {
                ["JobId"] = job.Id,
                ["TargetDrive"] = job.TargetDrive,
                ["TotalFiles"] = job.TotalFiles.ToString(),
                ["FilesCompleted"] = job.FilesCompleted.ToString(),
                ["FilesFailed"] = job.FilesFailed.ToString(),
                ["FilesSkipped"] = job.FilesSkipped.ToString(),
                ["TotalBytes"] = job.TotalBytes.ToString(),
                ["Status"] = job.Status.ToString()
            }
        };

        if (!string.IsNullOrEmpty(job.ErrorMessage))
        {
            entry.Details["ErrorMessage"] = job.ErrorMessage;
        }

        return WriteLogAsync(entry, cancellationToken);
    }

    /// <inheritdoc />
    public Task RecordRequestSubmittedAsync(PendingRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        string displayLesson = !string.IsNullOrWhiteSpace(request.LessonName) ? request.LessonName : request.OriginalFileName;
        var entry = new LogEntry
        {
            Timestamp = request.SubmittedAt,
            Category = LogCategory.Request,
            Severity = LogSeverity.Info,
            Action = "RequestSubmitted",
            Message = $"הוגשה בקשת הוספת שיעור ע\"י '{request.StudentName}' עבור השיעור '{displayLesson}' (קובץ: '{request.OriginalFileName}').",
            Details = new Dictionary<string, string>
            {
                ["RequestId"] = request.Id,
                ["LessonName"] = request.LessonName,
                ["StudentName"] = request.StudentName,
                ["OriginalFileName"] = request.OriginalFileName,
                ["FileSizeBytes"] = request.FileSizeBytes.ToString(),
                ["RequestedFolder"] = request.RequestedTargetFolderPath ?? string.Empty,
                ["Note"] = request.Note ?? string.Empty
            }
        };

        return WriteLogAsync(entry, cancellationToken);
    }

    /// <inheritdoc />
    public Task RecordRequestReviewedAsync(PendingRequest request, bool approved, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        string displayLesson = !string.IsNullOrWhiteSpace(request.LessonName) ? request.LessonName : request.OriginalFileName;
        var entry = new LogEntry
        {
            Timestamp = DateTimeOffset.UtcNow,
            Category = LogCategory.Request,
            Severity = LogSeverity.Info,
            Action = approved ? "RequestApproved" : "RequestRejected",
            Message = approved
                ? $"בקשת השיעור '{displayLesson}' של '{request.StudentName}' אושרה והועברה ל-{request.FinalTargetPath}."
                : $"בקשת השיעור '{displayLesson}' של '{request.StudentName}' נדחתה.",
            Details = new Dictionary<string, string>
            {
                ["RequestId"] = request.Id,
                ["LessonName"] = request.LessonName,
                ["StudentName"] = request.StudentName,
                ["OriginalFileName"] = request.OriginalFileName,
                ["Status"] = request.Status.ToString(),
                ["FinalTargetPath"] = request.FinalTargetPath ?? string.Empty
            }
        };

        return WriteLogAsync(entry, cancellationToken);
    }

    /// <inheritdoc />
    public Task RecordAdminSessionAsync(string action, string? details = null, CancellationToken cancellationToken = default)
    {
        var entry = new LogEntry
        {
            Timestamp = DateTimeOffset.UtcNow,
            Category = LogCategory.Admin,
            Severity = LogSeverity.Info,
            Action = action,
            Message = $"פעולת ניהול: {action}" + (details != null ? $" ({details})" : string.Empty),
            Details = details != null ? new Dictionary<string, string> { ["Details"] = details } : []
        };

        return WriteLogAsync(entry, cancellationToken);
    }

    /// <inheritdoc />
    public Task RecordSecurityEventAsync(string action, string details, CancellationToken cancellationToken = default)
    {
        var entry = new LogEntry
        {
            Timestamp = DateTimeOffset.UtcNow,
            Category = LogCategory.Security,
            Severity = LogSeverity.Warning,
            Action = action,
            Message = $"התרעת אבטחה: {action} - {details}",
            Details = new Dictionary<string, string>
            {
                ["Action"] = action,
                ["Details"] = details
            }
        };

        return WriteLogAsync(entry, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<LogEntry>> GetLogsAsync(
        LogCategory? category = null,
        DateTimeOffset? from = null,
        DateTimeOffset? to = null,
        int limit = 100,
        int skip = 0,
        CancellationToken cancellationToken = default)
    {
        EnsureLogsDirectoryExists();

        var result = new List<LogEntry>();
        var logFiles = Directory.GetFiles(_logsDirectory, "events_*.jsonl")
            .OrderByDescending(f => f)
            .ToList();

        int targetCount = skip + limit;
        bool stopReading = false;

        foreach (var file in logFiles)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var lines = await ReadFileLinesSharedAsync(file, cancellationToken);
            // נקרא בסדר הפוך - החדשים ביותר קודם
            for (int i = lines.Count - 1; i >= 0; i--)
            {
                string line = lines[i];
                if (string.IsNullOrWhiteSpace(line))
                    continue;

                try
                {
                    var entry = JsonSerializer.Deserialize<LogEntry>(line, JsonOptions);
                    if (entry == null)
                        continue;

                    if (category.HasValue && entry.Category != category.Value)
                        continue;

                    if (to.HasValue && entry.Timestamp > to.Value)
                        continue;

                    // מאחר והשורות והקבצים מסודרים מהחדש לישן, רשומה שמוקדמת מ-from מעידה שכל הבאות ישנות עוד יותר
                    if (from.HasValue && entry.Timestamp < from.Value)
                    {
                        stopReading = true;
                        break;
                    }

                    result.Add(entry);
                    if (result.Count >= targetCount)
                    {
                        stopReading = true;
                        break;
                    }
                }
                catch
                {
                    // התעלמות משורות פגומות
                }
            }

            if (stopReading)
            {
                break;
            }
        }

        return result
            .Skip(skip)
            .Take(limit)
            .ToList();
    }

    private static async Task<List<string>> ReadFileLinesSharedAsync(string filePath, CancellationToken cancellationToken)
    {
        var lines = new List<string>();
        try
        {
            await using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var reader = new StreamReader(stream);
            while (await reader.ReadLineAsync(cancellationToken) is { } line)
            {
                lines.Add(line);
            }
        }
        catch (FileNotFoundException)
        {
            // הקובץ נמחק בינתיים עקב רוטציה
        }
        return lines;
    }

    private string GetCurrentLogFilePath(DateTimeOffset timestamp)
    {
        string filename = $"events_{timestamp.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.jsonl";
        return Path.Combine(_logsDirectory, filename);
    }

    private void EnsureLogsDirectoryExists()
    {
        if (!Directory.Exists(_logsDirectory))
        {
            Directory.CreateDirectory(_logsDirectory);
        }
    }

    /// <inheritdoc />
    public async Task PruneOldLogsAsync(int retentionDays = 30, long maxTotalBytes = 50 * 1024 * 1024, CancellationToken cancellationToken = default)
    {
        if (!Directory.Exists(_logsDirectory))
            return;

        await _fileLock.WaitAsync(cancellationToken);
        try
        {
            var dir = new DirectoryInfo(_logsDirectory);
            var files = dir.GetFiles("events_*.jsonl")
                .OrderBy(f => f.LastWriteTimeUtc)
                .ToList();

            var cutoffUtc = DateTime.UtcNow.AddDays(-retentionDays);

            // 1. מחיקת קבצים ישנים יותר מ-retentionDays
            foreach (var file in files.ToList())
            {
                if (file.LastWriteTimeUtc < cutoffUtc)
                {
                    try
                    {
                        file.Delete();
                        files.Remove(file);
                    }
                    catch { }
                }
            }

            // 2. צמצום לפי גודל כולל (maxTotalBytes) - מחיקת הקבצים הישנים ביותר קודם
            long totalBytes = files.Sum(f => f.Length);
            while (totalBytes > maxTotalBytes && files.Count > 1)
            {
                var oldest = files[0];
                try
                {
                    totalBytes -= oldest.Length;
                    oldest.Delete();
                    files.RemoveAt(0);
                }
                catch
                {
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[LogService Error] Failed to prune logs: {ex.Message}");
        }
        finally
        {
            _fileLock.Release();
        }
    }
}
