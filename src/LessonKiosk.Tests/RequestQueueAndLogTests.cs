using LessonKiosk.Core.Exceptions;
using LessonKiosk.Core.Models;
using LessonKiosk.Core.Services;

namespace LessonKiosk.Tests;

[CollectionDefinition("NonParallelCultureCollection", DisableParallelization = true)]
public class NonParallelCultureCollectionDefinition { }

[Collection("NonParallelCultureCollection")]
public class RequestQueueAndLogTests : IDisposable
{
    private readonly string _testRoot;
    private readonly string _pendingDir;
    private readonly string _lessonsDir;
    private readonly string _logsDir;
    private readonly string _configDir;

    public RequestQueueAndLogTests()
    {
        _testRoot = Path.Combine(Path.GetTempPath(), "LessonKioskReqLogTests_" + Guid.NewGuid().ToString("N"));
        _pendingDir = Path.Combine(_testRoot, "pending");
        _lessonsDir = Path.Combine(_testRoot, "lessons");
        _logsDir = Path.Combine(_testRoot, "logs");
        _configDir = Path.Combine(_testRoot, "config");

        Directory.CreateDirectory(_pendingDir);
        Directory.CreateDirectory(_lessonsDir);
        Directory.CreateDirectory(_logsDir);
        Directory.CreateDirectory(_configDir);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_testRoot))
            {
                Directory.Delete(_testRoot, recursive: true);
            }
        }
        catch
        {
            // Ignore cleanup errors
        }
    }

    [Fact]
    public async Task SubmitRequest_CopiesAudioFileToPending_AndRecordsLog()
    {
        // Arrange
        var logService = new LogService(_logsDir);
        var passwordService = new FolderPasswordService(Path.Combine(_configDir, "pwd.json"), _lessonsDir);
        var queueService = new RequestQueueService(logService, passwordService, pendingDirectory: _pendingDir, lessonsRootDirectory: _lessonsDir);

        string sampleAudio = Path.Combine(_testRoot, "lesson_student.mp3");
        await File.WriteAllBytesAsync(sampleAudio, [1, 2, 3, 4]);

        // Act
        var request = await queueService.SubmitRequestAsync(
            sourceFilePath: sampleAudio,
            studentName: "ישראל ישראלי",
            note: "שיעור פסנתר מספר 4",
            requestedTargetFolderPath: "פסנתר/2026");

        // Assert
        Assert.NotNull(request);
        Assert.Equal(RequestStatus.Pending, request.Status);
        Assert.Equal("ישראל ישראלי", request.StudentName);
        Assert.True(File.Exists(request.PendingFilePath));

        var pendingList = await queueService.GetPendingRequestsAsync();
        Assert.Single(pendingList);
        Assert.Equal(request.Id, pendingList[0].Id);

        // Verify log entry was recorded
        var logs = await logService.GetLogsAsync(LogCategory.Request);
        Assert.Contains(logs, l => l.Action == "RequestSubmitted" && l.Details["StudentName"] == "ישראל ישראלי");
    }

    [Fact]
    public async Task SubmitRequest_WithCustomLessonName_SetsLessonNameAndUsesItOnApproval()
    {
        // Arrange
        var logService = new LogService(_logsDir);
        var passwordService = new FolderPasswordService(Path.Combine(_configDir, "pwd.json"), _lessonsDir);
        var queueService = new RequestQueueService(logService, passwordService, pendingDirectory: _pendingDir, lessonsRootDirectory: _lessonsDir);

        string sampleAudio = Path.Combine(_testRoot, "rec_001.mp3");
        await File.WriteAllBytesAsync(sampleAudio, [1, 2, 3, 4]);

        // Act
        var request = await queueService.SubmitRequestAsync(
            sourceFilePath: sampleAudio,
            studentName: "משה כהן",
            note: "שיעור מיוחד",
            requestedTargetFolderPath: "הלכה",
            lessonName: "שיעור שבת חלק א");

        // Assert
        Assert.NotNull(request);
        Assert.Equal("שיעור שבת חלק א", request.LessonName);

        var approved = await queueService.ApproveRequestAsync(request.Id);
        Assert.Equal(RequestStatus.Approved, approved.Status);
        Assert.NotNull(approved.FinalTargetPath);
        Assert.EndsWith("שיעור שבת חלק א.mp3", approved.FinalTargetPath);
        Assert.True(File.Exists(approved.FinalTargetPath));
    }

    [Fact]
    public async Task SubmitRequest_RejectsNonAudioFile()
    {
        // Arrange
        var logService = new LogService(_logsDir);
        var passwordService = new FolderPasswordService(Path.Combine(_configDir, "pwd.json"), _lessonsDir);
        var queueService = new RequestQueueService(logService, passwordService, pendingDirectory: _pendingDir, lessonsRootDirectory: _lessonsDir);

        string textFile = Path.Combine(_testRoot, "virus.exe");
        await File.WriteAllTextAsync(textFile, "not an audio file");

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            queueService.SubmitRequestAsync(textFile, "תלמיד זדוני"));
    }

    [Fact]
    public async Task ApproveRequest_MovesFileToTarget_AndEnforcesPasswordInvariant()
    {
        // Arrange
        var logService = new LogService(_logsDir);
        var passwordService = new FolderPasswordService(Path.Combine(_configDir, "pwd.json"), _lessonsDir);
        await passwordService.SetFolderPasswordAsync("VIP", "SecretVip");

        var queueService = new RequestQueueService(logService, passwordService, pendingDirectory: _pendingDir, lessonsRootDirectory: _lessonsDir);

        string audioFile = Path.Combine(_testRoot, "violin.wav");
        await File.WriteAllBytesAsync(audioFile, [10, 20, 30]);

        var request = await queueService.SubmitRequestAsync(
            sourceFilePath: audioFile,
            studentName: "דוד",
            requestedTargetFolderPath: "VIP");

        // Act & Assert 1: Approving with wrong password MUST throw UnauthorizedFolderAccessException
        await Assert.ThrowsAsync<UnauthorizedFolderAccessException>(() =>
            queueService.ApproveRequestAsync(request.Id, adminPassword: "WrongPassword"));

        // File should still be in pending
        Assert.True(File.Exists(request.PendingFilePath));

        // Act 2: Approving with correct password
        var approved = await queueService.ApproveRequestAsync(request.Id, adminPassword: "SecretVip");

        // Assert 2
        Assert.Equal(RequestStatus.Approved, approved.Status);
        Assert.NotNull(approved.FinalTargetPath);
        Assert.True(File.Exists(approved.FinalTargetPath));

        // Pending list should now be empty
        var pendingList = await queueService.GetPendingRequestsAsync();
        Assert.Empty(pendingList);

        // Verify approved log was written
        var logs = await logService.GetLogsAsync(LogCategory.Request);
        Assert.Contains(logs, l => l.Action == "RequestApproved");
    }

    [Fact]
    public async Task RejectRequest_DeletesPendingFile_AndUpdatesStatus()
    {
        // Arrange
        var logService = new LogService(_logsDir);
        var passwordService = new FolderPasswordService(Path.Combine(_configDir, "pwd.json"), _lessonsDir);
        var queueService = new RequestQueueService(logService, passwordService, pendingDirectory: _pendingDir, lessonsRootDirectory: _lessonsDir);

        string audioFile = Path.Combine(_testRoot, "bad_recording.mp3");
        await File.WriteAllBytesAsync(audioFile, [5, 6, 7]);

        var request = await queueService.SubmitRequestAsync(audioFile, "יוסי");
        string pendingFilePath = request.PendingFilePath;
        Assert.True(File.Exists(pendingFilePath));

        // Act
        var rejected = await queueService.RejectRequestAsync(request.Id);

        // Assert
        Assert.Equal(RequestStatus.Rejected, rejected.Status);
        Assert.False(File.Exists(pendingFilePath));

        var pendingList = await queueService.GetPendingRequestsAsync();
        Assert.Empty(pendingList);

        var logs = await logService.GetLogsAsync(LogCategory.Request);
        Assert.Contains(logs, l => l.Action == "RequestRejected");
    }

    [Fact]
    public async Task LogService_RecordsAndQueriesEntries_WithFiltering()
    {
        // Arrange
        var logService = new LogService(_logsDir);

        // Act
        await logService.RecordAdminSessionAsync("AdminLoginSuccess", "מנהל ראשי");
        await logService.RecordSecurityEventAsync("RightClickBlocked", "ניסיון פתיחת Context Menu");

        var allLogs = await logService.GetLogsAsync();
        var adminLogs = await logService.GetLogsAsync(LogCategory.Admin);
        var secLogs = await logService.GetLogsAsync(LogCategory.Security);

        // Assert
        Assert.True(allLogs.Count >= 2);
        Assert.Single(adminLogs);
        Assert.Equal("AdminLoginSuccess", adminLogs[0].Action);
        Assert.Single(secLogs);
        Assert.Equal("RightClickBlocked", secLogs[0].Action);
    }

    [Fact]
    public async Task LogService_UnderHebrewCalendar_WritesLogsWithoutCrashing_AndProducesValidFilenames()
    {
        // שמירת התרבות המקורית
        var originalCulture = System.Globalization.CultureInfo.CurrentCulture;
        var originalUiCulture = System.Globalization.CultureInfo.CurrentUICulture;
        var originalDefaultCulture = System.Globalization.CultureInfo.DefaultThreadCurrentCulture;
        var originalDefaultUiCulture = System.Globalization.CultureInfo.DefaultThreadCurrentUICulture;

        try
        {
            // הדמיית Windows שמוגדר עם לוח שנה עברי
            var hebrewCulture = (System.Globalization.CultureInfo)System.Globalization.CultureInfo.GetCultureInfo("he-IL").Clone();
            hebrewCulture.DateTimeFormat.Calendar = new System.Globalization.HebrewCalendar();

            System.Globalization.CultureInfo.CurrentCulture = hebrewCulture;
            System.Globalization.CultureInfo.CurrentUICulture = hebrewCulture;
            System.Globalization.CultureInfo.DefaultThreadCurrentCulture = hebrewCulture;
            System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = hebrewCulture;

            var logService = new LogService(_logsDir);

            // Act - רישום אירועים תחת לוח שנה עברי
            await logService.RecordAdminSessionAsync("LoginWithHebrewCalendar", "בדיקת לוח שנה עברי");
            await logService.RecordSecurityEventAsync("SecurityViolation", "ניסיון פריצה");

            // קריאת הלוגים חזרה
            var logs = await logService.GetLogsAsync();

            // Assert
            Assert.True(logs.Count >= 2);
            Assert.Contains(logs, l => l.Action == "LoginWithHebrewCalendar");

            // וידוא ששם הקובץ בדיסק חוקי ותואם לפורמט גרגוריאני תקני events_yyyy-MM-dd.jsonl
            var files = Directory.GetFiles(_logsDir, "events_*.jsonl");
            Assert.NotEmpty(files);
            foreach (var file in files)
            {
                string fileName = Path.GetFileName(file);
                Assert.DoesNotContain("\"", fileName);
                Assert.Matches(@"^events_\d{4}-\d{2}-\d{2}\.jsonl$", fileName);
            }
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = originalCulture;
            System.Globalization.CultureInfo.CurrentUICulture = originalUiCulture;
            System.Globalization.CultureInfo.DefaultThreadCurrentCulture = originalDefaultCulture;
            System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = originalDefaultUiCulture;
        }
    }

    [Fact]
    public async Task SubmitRequest_WhenFileCopyServiceProvided_InvokesUnifiedCopyEngine()
    {
        // Arrange
        var logService = new LogService(_logsDir);
        var passwordService = new FolderPasswordService(Path.Combine(_configDir, "pwd.json"), _lessonsDir);
        var copyService = new FileCopyService(
            new FreeSpaceCalculator(),
            new DestinationLockRegistry(),
            new DuplicateDetectionService(),
            passwordService,
            new CopyRecoveryService(),
            _lessonsDir);

        var queueService = new RequestQueueService(
            logService,
            passwordService,
            pendingDirectory: _pendingDir,
            lessonsRootDirectory: _lessonsDir,
            fileCopyService: copyService);

        string audioFile = Path.Combine(_testRoot, "upload_via_queue.mp3");
        await File.WriteAllBytesAsync(audioFile, [10, 20, 30, 40, 50]);

        var progressUpdates = new List<CopyProgress>();
        copyService.ProgressChanged += (_, p) => progressUpdates.Add(p);

        // Act
        var request = await queueService.SubmitRequestAsync(audioFile, "דוד", lessonName: "שיעור בהלכה");

        // Assert
        Assert.NotNull(request);
        Assert.Equal("שיעור בהלכה", request.LessonName);
        Assert.True(File.Exists(request.PendingFilePath));
        Assert.NotEmpty(progressUpdates);
        Assert.All(progressUpdates, p => Assert.Equal("upload", p.CopyMode));
    }

    [Fact]
    public async Task SubmitRequest_WhenCancelledDuringCopy_DeletesOrphanedPendingFile()
    {
        // Arrange
        var logService = new LogService(_logsDir);
        var passwordService = new FolderPasswordService(Path.Combine(_configDir, "pwd.json"), _lessonsDir);
        var queueService = new RequestQueueService(logService, passwordService, pendingDirectory: _pendingDir, lessonsRootDirectory: _lessonsDir);

        string sampleAudio = Path.Combine(_testRoot, "cancelled_rec.mp3");
        await File.WriteAllBytesAsync(sampleAudio, new byte[1024 * 1024]); // 1MB

        using var cts = new CancellationTokenSource();
        cts.Cancel(); // Pre-cancelled to trigger cancellation during copy

        // Act & Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await queueService.SubmitRequestAsync(sampleAudio, "דני", cancellationToken: cts.Token);
        });

        // Verify that no orphaned files exist in pending directory
        var filesInPending = Directory.GetFiles(_pendingDir);
        Assert.Empty(filesInPending);
    }

    [Fact]
    public async Task ApproveRequest_WhenFileAlreadyMovedInPriorAttempt_CompletesApprovalWithoutError()
    {
        // Arrange
        var logService = new LogService(_logsDir);
        var passwordService = new FolderPasswordService(Path.Combine(_configDir, "pwd.json"), _lessonsDir);
        var queueService = new RequestQueueService(logService, passwordService, pendingDirectory: _pendingDir, lessonsRootDirectory: _lessonsDir);

        string sampleAudio = Path.Combine(_testRoot, "idempotent_test.mp3");
        await File.WriteAllBytesAsync(sampleAudio, [1, 2, 3, 4]);

        var request = await queueService.SubmitRequestAsync(sampleAudio, "שמעון", lessonName: "שיעור עיון");
        Assert.True(File.Exists(request.PendingFilePath));

        // Simulate prior interrupted run: file was moved to lessons dir, but metadata was not updated
        string expectedTargetDir = _lessonsDir;
        string expectedDestFile = Path.Combine(expectedTargetDir, "שיעור עיון.mp3");
        File.Move(request.PendingFilePath, expectedDestFile);
        Assert.False(File.Exists(request.PendingFilePath));
        Assert.True(File.Exists(expectedDestFile));

        // Act: Approve should succeed because it detects expectedDestFile already exists
        var approved = await queueService.ApproveRequestAsync(request.Id);

        // Assert
        Assert.NotNull(approved);
        Assert.Equal(RequestStatus.Approved, approved.Status);
        Assert.Equal(expectedDestFile, approved.FinalTargetPath);
        Assert.True(File.Exists(expectedDestFile));
    }

    [Fact]
    public async Task RequestQueue_SaveAndLoadMetadata_CreatesBakAndRecoversFromCorruptedFile()
    {
        // Arrange
        var logService = new LogService(_logsDir);
        var passwordService = new FolderPasswordService(Path.Combine(_configDir, "pwd.json"), _lessonsDir);
        var queueService = new RequestQueueService(logService, passwordService, pendingDirectory: _pendingDir, lessonsRootDirectory: _lessonsDir);

        string sampleAudio = Path.Combine(_testRoot, "corrupt_test.mp3");
        await File.WriteAllBytesAsync(sampleAudio, [1, 2, 3]);

        var req1 = await queueService.SubmitRequestAsync(sampleAudio, "ראובן", lessonName: "שיעור 1");
        var req2 = await queueService.SubmitRequestAsync(sampleAudio, "שמעון", lessonName: "שיעור 2");

        string metadataPath = Path.Combine(_pendingDir, "requests.json");
        string bakPath = Path.Combine(_pendingDir, "requests.json.bak");

        // Verify .bak exists after multiple saves
        Assert.True(File.Exists(metadataPath));
        Assert.True(File.Exists(bakPath));

        // Corrupt primary requests.json
        await File.WriteAllTextAsync(metadataPath, "{ corrupt json ... [");

        // Act: Create new service instance to reload
        var reloadedService = new RequestQueueService(logService, passwordService, pendingDirectory: _pendingDir, lessonsRootDirectory: _lessonsDir);
        var pendingList = await reloadedService.GetPendingRequestsAsync();

        // Assert: Successfully restored from .bak
        Assert.NotEmpty(pendingList);
        Assert.Contains(pendingList, r => r.LessonName == "שיעור 1");
    }

    [Fact]
    public async Task GetLogsAsync_LimitsReadingAndExitsEarly_WhenTargetCountOrFromReached()
    {
        // Arrange
        var logService = new LogService(_logsDir);
        DateTimeOffset baseTime = new DateTimeOffset(2026, 10, 27, 10, 0, 0, TimeSpan.Zero);

        string logFile = Path.Combine(_logsDir, "events_2026-10-27.jsonl");
        var lines = new List<string>();

        // Write 10 log entries
        for (int i = 0; i < 10; i++)
        {
            var entry = new LogEntry
            {
                Category = LogCategory.Admin,
                Action = $"Action_{i:D2}",
                Timestamp = baseTime.AddMinutes(i)
            };
            lines.Add(System.Text.Json.JsonSerializer.Serialize(entry));
        }
        await File.WriteAllLinesAsync(logFile, lines);

        // Act: Fetch only 3 newest entries
        var logs = await logService.GetLogsAsync(category: LogCategory.Admin, limit: 3, skip: 0);

        // Assert: Should have exactly 3 entries, newest first (Action_09, Action_08, Action_07)
        Assert.Equal(3, logs.Count);
        Assert.Equal("Action_09", logs[0].Action);
        Assert.Equal("Action_08", logs[1].Action);
        Assert.Equal("Action_07", logs[2].Action);

        // Act 2: Fetch with 'from' boundary
        var logsFrom = await logService.GetLogsAsync(
            category: LogCategory.Admin,
            from: baseTime.AddMinutes(7),
            limit: 10);

        Assert.Equal(3, logsFrom.Count); // Action_07, 08, 09
        Assert.All(logsFrom, l => Assert.True(l.Timestamp >= baseTime.AddMinutes(7)));
    }
}
