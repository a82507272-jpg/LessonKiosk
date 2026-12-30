using LessonKiosk.Core;
using LessonKiosk.Core.Exceptions;
using LessonKiosk.Core.Models;
using LessonKiosk.Core.Services;

namespace LessonKiosk.Tests;

public class FileCopyAndConcurrencyTests : IDisposable
{
    private readonly string _testRoot;
    private readonly string _lessonsDir;
    private readonly string _targetDriveDir;

    public FileCopyAndConcurrencyTests()
    {
        _testRoot = Path.Combine(Path.GetTempPath(), "LessonKioskCopyTests_" + Guid.NewGuid().ToString("N"));
        _lessonsDir = Path.Combine(_testRoot, "lessons");
        _targetDriveDir = Path.Combine(_testRoot, "usb_target");

        Directory.CreateDirectory(_lessonsDir);
        Directory.CreateDirectory(_targetDriveDir);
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
    public async Task DestinationLockRegistry_AcquiresExclusiveLock_PerFile()
    {
        // Arrange
        var registry = new DestinationLockRegistry();
        string targetFile = Path.Combine(_targetDriveDir, "song.mp3");

        // Act 1 - Acquire lock
        var lock1 = await registry.AcquireLockAsync(targetFile);
        Assert.True(registry.IsLocked(targetFile));
        Assert.Equal(0, registry.GetWaiterCount(targetFile));

        // Act 2 - Try to acquire lock from another task (should wait)
        bool lock2Acquired = false;
        var taskStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var task2 = Task.Run(async () =>
        {
            taskStarted.SetResult(true);
            using var lock2 = await registry.AcquireLockAsync(targetFile);
            lock2Acquired = true;
        });

        await taskStarted.Task;
        while (registry.GetWaiterCount(targetFile) == 0)
        {
            await Task.Yield();
        }

        Assert.Equal(1, registry.GetWaiterCount(targetFile));
        Assert.False(lock2Acquired);

        // Act 3 - Release lock1
        lock1.Dispose();
        await task2;

        Assert.True(lock2Acquired);
        Assert.False(registry.IsLocked(targetFile));
        Assert.Equal(0, registry.GetWaiterCount(targetFile));
    }

    [Fact]
    public void FreeSpaceCalculator_ManagesLedgerAccurately()
    {
        // Arrange
        long simulatedPhysicalSpace = 100 * 1024 * 1024; // 100 MB
        var calculator = new FreeSpaceCalculator(_ => simulatedPhysicalSpace);
        string drive = "E:";

        // Act 1 - Initial state
        Assert.Equal(simulatedPhysicalSpace, calculator.GetAvailableFreeSpaceBytes(drive));
        Assert.Equal(0, calculator.GetReservedBytes(drive));

        // Act 2 - Reserve 40 MB for Job 1
        bool reserved1 = calculator.TryReserveSpace(drive, "job1", 40 * 1024 * 1024);
        Assert.True(reserved1);
        Assert.Equal(40 * 1024 * 1024, calculator.GetReservedBytes(drive));
        Assert.Equal(60 * 1024 * 1024, calculator.GetAvailableFreeSpaceBytes(drive));

        // Act 3 - Try reserve 70 MB for Job 2 (should fail because only 60 MB available)
        bool reserved2 = calculator.TryReserveSpace(drive, "job2", 70 * 1024 * 1024);
        Assert.False(reserved2);

        // Act 4 - Reserve 30 MB for Job 2 (should succeed)
        bool reserved3 = calculator.TryReserveSpace(drive, "job2", 30 * 1024 * 1024);
        Assert.True(reserved3);
        Assert.Equal(70 * 1024 * 1024, calculator.GetReservedBytes(drive));
        Assert.Equal(30 * 1024 * 1024, calculator.GetAvailableFreeSpaceBytes(drive));

        // Act 5 - Release Job 1
        calculator.ReleaseSpace(drive, "job1");
        Assert.Equal(30 * 1024 * 1024, calculator.GetReservedBytes(drive));
        Assert.Equal(70 * 1024 * 1024, calculator.GetAvailableFreeSpaceBytes(drive));
    }

    [Fact]
    public async Task DuplicateDetectionService_IdentifiesDuplicatesAndGeneratesUniqueNames()
    {
        // Arrange
        var service = new DuplicateDetectionService();
        string src = Path.Combine(_lessonsDir, "src.mp3");
        string dest = Path.Combine(_targetDriveDir, "src.mp3");

        byte[] content = [1, 2, 3, 4, 5];
        await File.WriteAllBytesAsync(src, content);
        await File.WriteAllBytesAsync(dest, content);

        // Act
        var result = await service.CheckDuplicateAsync(src, dest);

        // Assert
        Assert.True(result.Exists);
        Assert.True(result.HasSameSize);
        Assert.Equal(Path.Combine(_targetDriveDir, "src (1).mp3"), result.SuggestedAlternativePath);
    }

    [Fact]
    public async Task FileCopyService_PerformsAtomicCopy_AndCleansTempFolder()
    {
        // Arrange
        var passwordService = new FolderPasswordService(Path.Combine(_testRoot, "pwd.json"), _lessonsDir);
        var lockRegistry = new DestinationLockRegistry();
        var duplicateService = new DuplicateDetectionService();
        var freeSpace = new FreeSpaceCalculator(_ => 500 * 1024 * 1024);
        var recoveryService = new CopyRecoveryService();

        var copyService = new FileCopyService(
            freeSpace,
            lockRegistry,
            duplicateService,
            passwordService,
            recoveryService,
            _lessonsDir);

        string srcFile = Path.Combine(_lessonsDir, "lesson1.mp3");
        byte[] data = new byte[100 * 1024]; // 100 KB
        Random.Shared.NextBytes(data);
        await File.WriteAllBytesAsync(srcFile, data);

        var completionSource = new TaskCompletionSource<CopyJob>();
        copyService.JobCompleted += (_, job) => completionSource.TrySetResult(job);

        // Act
        var job = await copyService.StartCopyJobAsync(
            targetDrive: _targetDriveDir,
            files: [(srcFile, "copied/lesson1.mp3")]);

        var finishedJob = await completionSource.Task.WaitAsync(TimeSpan.FromSeconds(5));

        // Assert
        Assert.Equal(CopyJobStatus.Completed, finishedJob.Status);
        Assert.Equal(1, finishedJob.FilesCompleted);

        string finalPath = Path.Combine(_targetDriveDir, "שיעורים שהועתקו", "copied", "lesson1.mp3");
        Assert.True(File.Exists(finalPath));
        Assert.Equal(data.Length, new FileInfo(finalPath).Length);

        // Verify .tmp/<jobId> directory was cleaned up
        string jobTempDir = Path.Combine(_targetDriveDir, ".tmp", finishedJob.Id);
        Assert.False(Directory.Exists(jobTempDir));

        // Verify ledger released
        Assert.Equal(0, freeSpace.GetReservedBytes(_targetDriveDir));
    }

    [Fact]
    public async Task FileCopyService_EnforcesPassword_BeforeCopying()
    {
        // Arrange
        string pwdFile = Path.Combine(_testRoot, "pwd.json");
        var passwordService = new FolderPasswordService(pwdFile, _lessonsDir);
        await passwordService.SetFolderPasswordAsync("secret_folder", "Pass123");

        var lockRegistry = new DestinationLockRegistry();
        var duplicateService = new DuplicateDetectionService();
        var freeSpace = new FreeSpaceCalculator(_ => 500 * 1024 * 1024);
        var recoveryService = new CopyRecoveryService();

        var copyService = new FileCopyService(
            freeSpace,
            lockRegistry,
            duplicateService,
            passwordService,
            recoveryService,
            _lessonsDir);

        string secretDir = Path.Combine(_lessonsDir, "secret_folder");
        Directory.CreateDirectory(secretDir);
        string srcFile = Path.Combine(secretDir, "lesson_secret.mp3");
        await File.WriteAllBytesAsync(srcFile, [10, 20, 30]);

        // Act & Assert - Attempting to copy with wrong password MUST throw UnauthorizedFolderAccessException
        await Assert.ThrowsAsync<UnauthorizedFolderAccessException>(() =>
            copyService.StartCopyJobAsync(
                targetDrive: _targetDriveDir,
                files: [(srcFile, "lesson_secret.mp3")],
                folderPassword: "WrongPassword"));

        // Act & Assert - Attempting to copy with correct password succeeds
        var completionSource = new TaskCompletionSource<CopyJob>();
        copyService.JobCompleted += (_, job) => completionSource.TrySetResult(job);

        var job = await copyService.StartCopyJobAsync(
            targetDrive: _targetDriveDir,
            files: [(srcFile, "lesson_secret.mp3")],
            folderPassword: "Pass123");

        var finished = await completionSource.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(CopyJobStatus.Completed, finished.Status);
    }

    [Fact]
    public async Task FileCopyService_SupportsFolderPasswordsDictionary_ForMultipleProtectedFolders()
    {
        // Arrange
        string pwdFile = Path.Combine(_testRoot, "pwd_multi.json");
        var passwordService = new FolderPasswordService(pwdFile, _lessonsDir);
        await passwordService.SetFolderPasswordAsync("folder_a", "PassA");
        await passwordService.SetFolderPasswordAsync("folder_b", "PassB");

        var lockRegistry = new DestinationLockRegistry();
        var duplicateService = new DuplicateDetectionService();
        var freeSpace = new FreeSpaceCalculator(_ => 500 * 1024 * 1024);
        var recoveryService = new CopyRecoveryService();

        var copyService = new FileCopyService(
            freeSpace,
            lockRegistry,
            duplicateService,
            passwordService,
            recoveryService,
            _lessonsDir);

        string dirA = Path.Combine(_lessonsDir, "folder_a");
        string dirB = Path.Combine(_lessonsDir, "folder_b");
        Directory.CreateDirectory(dirA);
        Directory.CreateDirectory(dirB);

        string fileA = Path.Combine(dirA, "song_a.mp3");
        string fileB = Path.Combine(dirB, "song_b.mp3");
        await File.WriteAllBytesAsync(fileA, [1, 2, 3]);
        await File.WriteAllBytesAsync(fileB, [4, 5, 6]);

        var files = new List<(string SourcePath, string RelativeDestinationPath)>
        {
            (fileA, "song_a.mp3"),
            (fileB, "song_b.mp3")
        };

        // Act 1: ללא סיסמאות - נכשל מיידית בגלל התיקייה הראשונה
        await Assert.ThrowsAsync<UnauthorizedFolderAccessException>(() =>
            copyService.StartCopyJobAsync(
                targetDrive: _targetDriveDir,
                files: files));

        // Act 2: עם מילון הסיסמאות המתאים לכל תיקייה - מצליח במלואו!
        var folderPasswords = new Dictionary<string, string>
        {
            ["folder_a"] = "PassA",
            ["folder_b"] = "PassB"
        };

        var completionSource = new TaskCompletionSource<CopyJob>();
        copyService.JobCompleted += (_, job) => completionSource.TrySetResult(job);

        var job = await copyService.StartCopyJobAsync(
            targetDrive: _targetDriveDir,
            files: files,
            folderPassword: null,
            duplicateAction: DuplicateAction.Overwrite,
            progress: null,
            folderPasswords: folderPasswords);

        var finished = await completionSource.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(CopyJobStatus.Completed, finished.Status);
        Assert.Equal(2, finished.FilesCompleted);
    }

    [Fact]
    public async Task CopyRecoveryService_CleansOrphanedPartialFiles()
    {
        // Arrange
        var recovery = new CopyRecoveryService();
        string tmpDir = Path.Combine(_targetDriveDir, ".tmp");
        string jobDir = Path.Combine(tmpDir, "orphaned_job_123");
        Directory.CreateDirectory(jobDir);
        File.WriteAllText(Path.Combine(jobDir, "temp.partial"), "incomplete data");

        // Act
        int cleaned = await recovery.CleanDriveTempFilesAsync(_targetDriveDir);

        // Assert
        Assert.True(cleaned >= 1);
        Assert.False(Directory.Exists(jobDir));
    }

    [Fact]
    public async Task CopyRecoveryService_RunStartupRecoveryAsync_CleansDrivesAndLogs()
    {
        // Arrange
        string logsDir = Path.Combine(_testRoot, "recovery_logs");
        var logService = new LogService(logsDir);
        var recovery = new CopyRecoveryService(logService, () => [_targetDriveDir]);

        string tmpDir = Path.Combine(_targetDriveDir, ".tmp", "crash_job_999");
        Directory.CreateDirectory(tmpDir);
        await File.WriteAllTextAsync(Path.Combine(tmpDir, "song.mp3.partial"), "corrupted partial content");

        // Act
        int cleaned = await recovery.RunStartupRecoveryAsync();

        // Assert
        Assert.True(cleaned >= 1);
        Assert.False(Directory.Exists(tmpDir));

        var logs = await logService.GetLogsAsync(LogCategory.System);
        Assert.Contains(logs, l => l.Action == "StartupRecoveryCleaned");
    }

    [Fact]
    public async Task StartCopyJobAsync_CopiesFilesInto_DestinationFolderByDefault()
    {
        // Arrange
        var copyService = new FileCopyService(
            new FreeSpaceCalculator(_ => 1024 * 1024 * 1024),
            new DestinationLockRegistry(),
            new DuplicateDetectionService(),
            new FolderPasswordService(Path.Combine(_testRoot, "pwd_df.json"), _lessonsDir),
            new CopyRecoveryService(),
            _lessonsDir);

        string srcFile = Path.Combine(_lessonsDir, "default_dest_test.mp3");
        await File.WriteAllBytesAsync(srcFile, [1, 2, 3, 4, 5]);

        var completionSource = new TaskCompletionSource<CopyJob>();
        copyService.JobCompleted += (_, job) => completionSource.TrySetResult(job);

        // Act
        var job = await copyService.StartCopyJobAsync(
            targetDrive: _targetDriveDir,
            files: [(srcFile, "subfolder/default_dest_test.mp3")]);

        var finished = await completionSource.Task.WaitAsync(TimeSpan.FromSeconds(5));

        // Assert
        Assert.Equal(CopyJobStatus.Completed, finished.Status);
        string expectedPath = Path.Combine(_targetDriveDir, "שיעורים שהועתקו", "subfolder", "default_dest_test.mp3");
        Assert.True(File.Exists(expectedPath), $"File should exist at {expectedPath}");
    }

    [Fact]
    public async Task StartCopyJobAsync_PreventsDoubleNesting_WhenPathStartsWithDestinationFolder()
    {
        // Arrange
        var copyService = new FileCopyService(
            new FreeSpaceCalculator(_ => 1024 * 1024 * 1024),
            new DestinationLockRegistry(),
            new DuplicateDetectionService(),
            new FolderPasswordService(Path.Combine(_testRoot, "pwd_dn.json"), _lessonsDir),
            new CopyRecoveryService(),
            _lessonsDir);

        string srcFile = Path.Combine(_lessonsDir, "nesting_test.mp3");
        await File.WriteAllBytesAsync(srcFile, [10, 20, 30]);

        var completionSource = new TaskCompletionSource<CopyJob>();
        copyService.JobCompleted += (_, job) => completionSource.TrySetResult(job);

        // Act - providing relative path that already begins with "שיעורים שהועתקו"
        var job = await copyService.StartCopyJobAsync(
            targetDrive: _targetDriveDir,
            files: [(srcFile, "שיעורים שהועתקו/nested/nesting_test.mp3")]);

        var finished = await completionSource.Task.WaitAsync(TimeSpan.FromSeconds(5));

        // Assert - should be in _targetDriveDir\שיעורים שהועתקו\nested\nesting_test.mp3 (NOT שיעורים שהועתקו\שיעורים שהועתקו\...)
        Assert.Equal(CopyJobStatus.Completed, finished.Status);
        string expectedPath = Path.Combine(_targetDriveDir, "שיעורים שהועתקו", "nested", "nesting_test.mp3");
        string doubleNestedPath = Path.Combine(_targetDriveDir, "שיעורים שהועתקו", "שיעורים שהועתקו", "nested", "nesting_test.mp3");
        Assert.True(File.Exists(expectedPath), $"File should exist at {expectedPath}");
        Assert.False(File.Exists(doubleNestedPath), $"File should NOT exist at {doubleNestedPath}");
    }

    [Fact]
    public async Task StartCopyJobAsync_UsesConfiguredDestinationFolderName_WhenCustomized()
    {
        // Arrange
        string cfgFile = Path.Combine(_testRoot, "custom_cfg.json");
        var configService = new ConfigService(cfgFile);
        var config = await configService.GetConfigAsync();
        config.DestinationFolderName = "שיעורי תורה מיוחדים";
        await configService.UpdateConfigAsync(config);

        var copyService = new FileCopyService(
            new FreeSpaceCalculator(_ => 1024 * 1024 * 1024),
            new DestinationLockRegistry(),
            new DuplicateDetectionService(),
            new FolderPasswordService(Path.Combine(_testRoot, "pwd_cfg.json"), _lessonsDir),
            new CopyRecoveryService(),
            lessonsRootDirectory: _lessonsDir,
            configService: configService);

        string srcFile = Path.Combine(_lessonsDir, "custom_folder_test.mp3");
        await File.WriteAllBytesAsync(srcFile, [7, 8, 9]);

        var completionSource = new TaskCompletionSource<CopyJob>();
        copyService.JobCompleted += (_, job) => completionSource.TrySetResult(job);

        // Act
        var job = await copyService.StartCopyJobAsync(
            targetDrive: _targetDriveDir,
            files: [(srcFile, "shiur.mp3")]);

        var finished = await completionSource.Task.WaitAsync(TimeSpan.FromSeconds(5));

        // Assert
        Assert.Equal(CopyJobStatus.Completed, finished.Status);
        string expectedPath = Path.Combine(_targetDriveDir, "שיעורי תורה מיוחדים", "shiur.mp3");
        Assert.True(File.Exists(expectedPath), $"File should exist at {expectedPath}");
    }

    [Fact]
    public async Task StartCopyJobAsync_CopiesFilesInto_SubfolderOfDestinationFolder_WhenSpecified()
    {
        // Arrange
        var copyService = new FileCopyService(
            new FreeSpaceCalculator(_ => 1024 * 1024 * 1024),
            new DestinationLockRegistry(),
            new DuplicateDetectionService(),
            new FolderPasswordService(Path.Combine(_testRoot, "pwd_sub.json"), _lessonsDir),
            new CopyRecoveryService(),
            _lessonsDir);

        string srcFile = Path.Combine(_lessonsDir, "subfolder_dest_test.mp3");
        await File.WriteAllBytesAsync(srcFile, [1, 2, 3, 4]);

        string customSubfolder = Path.Combine(_targetDriveDir, "שיעורים שהועתקו", "הרב יוסף");

        var completionSource = new TaskCompletionSource<CopyJob>();
        copyService.JobCompleted += (_, job) => completionSource.TrySetResult(job);

        // Act
        var job = await copyService.StartCopyJobAsync(
            targetDrive: _targetDriveDir,
            files: [(srcFile, "subfolder_dest_test.mp3")],
            destinationFolder: customSubfolder);

        var finished = await completionSource.Task.WaitAsync(TimeSpan.FromSeconds(5));

        // Assert
        Assert.Equal(CopyJobStatus.Completed, finished.Status);
        string expectedPath = Path.Combine(customSubfolder, "subfolder_dest_test.mp3");
        Assert.True(File.Exists(expectedPath), $"File should exist at {expectedPath}");
    }

    [Fact]
    public async Task StartCopyJobAsync_ThrowsUnauthorizedAccessException_WhenDestinationFolderOutsideManagedFolder()
    {
        // Arrange
        var copyService = new FileCopyService(
            new FreeSpaceCalculator(_ => 1024 * 1024 * 1024),
            new DestinationLockRegistry(),
            new DuplicateDetectionService(),
            new FolderPasswordService(Path.Combine(_testRoot, "pwd_out.json"), _lessonsDir),
            new CopyRecoveryService(),
            _lessonsDir);

        string srcFile = Path.Combine(_lessonsDir, "outside_test.mp3");
        await File.WriteAllBytesAsync(srcFile, [1, 2]);

        string outsideFolder = Path.Combine(_targetDriveDir, "תיקייה פרטית זרה");

        // Act & Assert - should throw UnauthorizedAccessException
        await Assert.ThrowsAsync<UnauthorizedAccessException>(async () =>
        {
            await copyService.StartCopyJobAsync(
                targetDrive: _targetDriveDir,
                files: [(srcFile, "outside_test.mp3")],
                destinationFolder: outsideFolder);
        });

        // Act & Assert - drive root itself is also outside the managed folder
        await Assert.ThrowsAsync<UnauthorizedAccessException>(async () =>
        {
            await copyService.StartCopyJobAsync(
                targetDrive: _targetDriveDir,
                files: [(srcFile, "outside_test.mp3")],
                destinationFolder: _targetDriveDir);
        });
    }

    [Fact]
    public async Task StartCopyJobAsync_SucceedsEvenIf_ProgressOrCompletionListenersThrow()
    {
        // Arrange
        string logsDir = Path.Combine(_testRoot, "logs_resilience");
        var logService = new LogService(logsDir);
        var copyService = new FileCopyService(
            new FreeSpaceCalculator(_ => 1024 * 1024 * 1024),
            new DestinationLockRegistry(),
            new DuplicateDetectionService(),
            new FolderPasswordService(Path.Combine(_testRoot, "pwd_resil.json"), _lessonsDir),
            new CopyRecoveryService(logService),
            lessonsRootDirectory: _lessonsDir,
            logService: logService);

        string srcFile = Path.Combine(_lessonsDir, "resilience_test.mp3");
        await File.WriteAllBytesAsync(srcFile, [100, 101, 102]);

        // Simulating the exact WPF cross-thread bug: listener throws InvalidOperationException
        copyService.ProgressChanged += (_, _) =>
        {
            throw new InvalidOperationException("The calling thread cannot access this object because a different thread owns it.");
        };

        var completionSource = new TaskCompletionSource<CopyJob>();
        copyService.JobCompleted += (_, job) =>
        {
            completionSource.TrySetResult(job);
            throw new InvalidOperationException("The calling thread cannot access this object because a different thread owns it.");
        };

        // Act
        var job = await copyService.StartCopyJobAsync(
            targetDrive: _targetDriveDir,
            files: [(srcFile, "resilience_test.mp3")]);

        var finished = await completionSource.Task.WaitAsync(TimeSpan.FromSeconds(5));

        // Assert
        Assert.Equal(CopyJobStatus.Completed, finished.Status);
        string expectedPath = Path.Combine(_targetDriveDir, "שיעורים שהועתקו", "resilience_test.mp3");
        Assert.True(File.Exists(expectedPath), $"File should exist at {expectedPath} despite listener exceptions");

        var logs = await logService.GetLogsAsync(LogCategory.System);
        Assert.Contains(logs, l => l.Action == "CopyJobStarted");
        Assert.Contains(logs, l => l.Action == "CopyJobCompleted");
    }

    [Fact]
    public async Task StartCopyCommand_HandlesFlexiblePropertyCasing()
    {
        // Arrange
        var copyService = new FileCopyService(
            new FreeSpaceCalculator(_ => 1024 * 1024 * 1024),
            new DestinationLockRegistry(),
            new DuplicateDetectionService(),
            new FolderPasswordService(Path.Combine(_testRoot, "pwd_cmd.json"), _lessonsDir),
            new CopyRecoveryService(),
            _lessonsDir);

        var command = new LessonKiosk.Presentation.WebBridge.Commands.StartCopyCommand(copyService);

        string srcFile = Path.Combine(_lessonsDir, "cmd_casing_test.mp3");
        await File.WriteAllBytesAsync(srcFile, [55, 66, 77]);

        // Payload with mix of PascalCase and camelCase
        var payloadJson = System.Text.Json.JsonDocument.Parse($@"{{
            ""targetDrive"": ""{_targetDriveDir.Replace("\\", "\\\\")}"",
            ""files"": [
                {{
                    ""SourcePath"": ""{srcFile.Replace("\\", "\\\\")}"",
                    ""relativeDestinationPath"": ""cmd_casing_test.mp3""
                }}
            ]
        }}").RootElement;

        // Act
        var result = await command.ExecuteAsync(payloadJson);

        // Assert
        Assert.NotNull(result);
    }

    [Fact]
    public async Task AppendFilesToJobAsync_AppendsFilesToActiveJob_SuccessfullyCopiesAllFiles()
    {
        // Arrange
        var freeSpace = new FreeSpaceCalculator(_ => 1024 * 1024 * 1024);
        var copyService = new FileCopyService(
            freeSpace,
            new DestinationLockRegistry(),
            new DuplicateDetectionService(),
            new FolderPasswordService(Path.Combine(_testRoot, "pwd_append.json"), _lessonsDir),
            new CopyRecoveryService(),
            _lessonsDir);

        string f1 = Path.Combine(_lessonsDir, "batch1_a.mp3");
        string f2 = Path.Combine(_lessonsDir, "batch1_b.mp3");
        string f3 = Path.Combine(_lessonsDir, "batch2_c.mp3");
        string f4 = Path.Combine(_lessonsDir, "batch2_d.mp3");

        byte[] data = new byte[512 * 1024];
        await File.WriteAllBytesAsync(f1, data);
        await File.WriteAllBytesAsync(f2, data);
        await File.WriteAllBytesAsync(f3, data);
        await File.WriteAllBytesAsync(f4, data);

        var completionSource = new TaskCompletionSource<CopyJob>();
        copyService.JobCompleted += (_, job) => completionSource.TrySetResult(job);

        // Act - Start with batch 1
        var job = await copyService.StartCopyJobAsync(
            targetDrive: _targetDriveDir,
            files: [(f1, "batch1_a.mp3"), (f2, "batch1_b.mp3")]);

        // Immediately append batch 2
        var updatedJob = await copyService.AppendFilesToJobAsync(
            jobId: job.Id,
            targetDrive: _targetDriveDir,
            files: [(f3, "batch2_c.mp3"), (f4, "batch2_d.mp3")]);

        var finishedJob = await completionSource.Task.WaitAsync(TimeSpan.FromSeconds(10));

        // Assert
        Assert.Equal(CopyJobStatus.Completed, finishedJob.Status);
        Assert.Equal(4, finishedJob.FilesCompleted);

        string destDir = Path.Combine(_targetDriveDir, "שיעורים שהועתקו");
        Assert.True(File.Exists(Path.Combine(destDir, "batch1_a.mp3")));
        Assert.True(File.Exists(Path.Combine(destDir, "batch1_b.mp3")));
        Assert.True(File.Exists(Path.Combine(destDir, "batch2_c.mp3")));
        Assert.True(File.Exists(Path.Combine(destDir, "batch2_d.mp3")));

        // Ledger should be released after complete
        Assert.Equal(0, freeSpace.GetReservedBytes(_targetDriveDir));
    }

    [Fact]
    public async Task AppendFilesToJobAsync_ThrowsWhenInsufficientSpace()
    {
        // Arrange: 100 KB physical space
        long physicalSpace = 100 * 1024;
        var freeSpace = new FreeSpaceCalculator(_ => physicalSpace);
        var copyService = new FileCopyService(
            freeSpace,
            new DestinationLockRegistry(),
            new DuplicateDetectionService(),
            new FolderPasswordService(Path.Combine(_testRoot, "pwd_space.json"), _lessonsDir),
            new CopyRecoveryService(),
            _lessonsDir);

        string f1 = Path.Combine(_lessonsDir, "small1.mp3");
        string f2 = Path.Combine(_lessonsDir, "large2.mp3");

        await File.WriteAllBytesAsync(f1, new byte[40 * 1024]);
        await File.WriteAllBytesAsync(f2, new byte[80 * 1024]);

        var job = await copyService.StartCopyJobAsync(
            targetDrive: _targetDriveDir,
            files: [(f1, "small1.mp3")]);

        // Act & Assert - Attempting to append 80 KB when only ~60 KB free should throw
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            await copyService.AppendFilesToJobAsync(
                jobId: job.Id,
                targetDrive: _targetDriveDir,
                files: [(f2, "large2.mp3")]);
        });
    }

    [Fact]
    public async Task AppendCopyCommand_ExecutesAndAppendsFiles_Successfully()
    {
        // Arrange
        var copyService = new FileCopyService(
            new FreeSpaceCalculator(_ => 1024 * 1024 * 1024),
            new DestinationLockRegistry(),
            new DuplicateDetectionService(),
            new FolderPasswordService(Path.Combine(_testRoot, "pwd_cmd2.json"), _lessonsDir),
            new CopyRecoveryService(),
            _lessonsDir);

        string srcFile1 = Path.Combine(_lessonsDir, "cmd_src1.mp3");
        string srcFile2 = Path.Combine(_lessonsDir, "cmd_src2.mp3");
        string srcFile3 = Path.Combine(_lessonsDir, "cmd_src3.mp3");
        byte[] testData = new byte[256 * 1024];
        await File.WriteAllBytesAsync(srcFile1, testData);
        await File.WriteAllBytesAsync(srcFile2, testData);
        await File.WriteAllBytesAsync(srcFile3, testData);

        var startCommand = new LessonKiosk.Presentation.WebBridge.Commands.StartCopyCommand(copyService);
        var appendCommand = new LessonKiosk.Presentation.WebBridge.Commands.AppendCopyCommand(copyService);

        var startPayload = System.Text.Json.JsonDocument.Parse($@"{{
            ""targetDrive"": ""{_targetDriveDir.Replace("\\", "\\\\")}"",
            ""files"": [
                {{ ""sourcePath"": ""{srcFile1.Replace("\\", "\\\\")}"", ""relativeDestinationPath"": ""cmd_src1.mp3"" }},
                {{ ""sourcePath"": ""{srcFile2.Replace("\\", "\\\\")}"", ""relativeDestinationPath"": ""cmd_src2.mp3"" }}
            ]
        }}").RootElement;

        var startResult = await startCommand.ExecuteAsync(startPayload);
        Assert.NotNull(startResult);

        string jobId = (string)startResult.GetType().GetProperty("jobId")!.GetValue(startResult)!;

        var appendPayload = System.Text.Json.JsonDocument.Parse($@"{{
            ""jobId"": ""{jobId}"",
            ""targetDrive"": ""{_targetDriveDir.Replace("\\", "\\\\")}"",
            ""files"": [ {{ ""sourcePath"": ""{srcFile3.Replace("\\", "\\\\")}"", ""relativeDestinationPath"": ""cmd_src3.mp3"" }} ]
        }}").RootElement;

        // Act
        var appendResult = await appendCommand.ExecuteAsync(appendPayload);

        // Assert
        Assert.NotNull(appendResult);
        int totalFiles = (int)appendResult.GetType().GetProperty("totalFiles")!.GetValue(appendResult)!;
        Assert.True(totalFiles >= 2);
    }

    [Fact]
    public async Task FileCopyService_CopiesFiles_DirectlyToManagedDestinationFolder()
    {
        // Arrange
        var copyService = new FileCopyService(
            new FreeSpaceCalculator(),
            new DestinationLockRegistry(),
            new DuplicateDetectionService(),
            new FolderPasswordService(Path.Combine(_testRoot, "pwd.json"), _lessonsDir),
            new CopyRecoveryService(),
            _lessonsDir);

        string nestedDir = Path.Combine(_lessonsDir, "RabbiReuven", "Berachot");
        Directory.CreateDirectory(nestedDir);
        string srcFile = Path.Combine(nestedDir, "lesson_direct.mp3");
        await File.WriteAllBytesAsync(srcFile, new byte[1024]);

        var completionSource = new TaskCompletionSource<CopyJob>();
        copyService.JobCompleted += (_, job) => completionSource.TrySetResult(job);

        // Act - copying with relativeDestinationPath set directly to the file name
        await copyService.StartCopyJobAsync(
            targetDrive: _targetDriveDir,
            files: [(srcFile, "lesson_direct.mp3")]);

        var finishedJob = await completionSource.Task.WaitAsync(TimeSpan.FromSeconds(5));

        // Assert
        Assert.Equal(CopyJobStatus.Completed, finishedJob.Status);
        string expectedDirectPath = Path.Combine(_targetDriveDir, "שיעורים שהועתקו", "lesson_direct.mp3");
        Assert.True(File.Exists(expectedDirectPath));

        // Ensure parent directories ("RabbiReuven", "Berachot") were NOT created in the destination
        Assert.False(Directory.Exists(Path.Combine(_targetDriveDir, "שיעורים שהועתקו", "RabbiReuven")));
    }

    [Fact]
    public async Task FileCopyService_CopiesFolder_PreservesInternalStructureUnderFolder()
    {
        // Arrange
        var copyService = new FileCopyService(
            new FreeSpaceCalculator(),
            new DestinationLockRegistry(),
            new DuplicateDetectionService(),
            new FolderPasswordService(Path.Combine(_testRoot, "pwd.json"), _lessonsDir),
            new CopyRecoveryService(),
            _lessonsDir);

        string folderPath = Path.Combine(_lessonsDir, "RabbiA", "Perek1");
        string subDirPath = Path.Combine(folderPath, "PartB");
        Directory.CreateDirectory(subDirPath);

        string file1 = Path.Combine(folderPath, "track1.mp3");
        string file2 = Path.Combine(subDirPath, "track2.mp3");
        await File.WriteAllBytesAsync(file1, new byte[1024]);
        await File.WriteAllBytesAsync(file2, new byte[1024]);

        var completionSource = new TaskCompletionSource<CopyJob>();
        copyService.JobCompleted += (_, job) => completionSource.TrySetResult(job);

        // Act - internal structure reconstructed under folder name "Perek1"
        await copyService.StartCopyJobAsync(
            targetDrive: _targetDriveDir,
            files: [
                (file1, "Perek1/track1.mp3"),
                (file2, "Perek1/PartB/track2.mp3")
            ]);

        var finishedJob = await completionSource.Task.WaitAsync(TimeSpan.FromSeconds(5));

        // Assert
        Assert.Equal(CopyJobStatus.Completed, finishedJob.Status);
        string expected1 = Path.Combine(_targetDriveDir, "שיעורים שהועתקו", "Perek1", "track1.mp3");
        string expected2 = Path.Combine(_targetDriveDir, "שיעורים שהועתקו", "Perek1", "PartB", "track2.mp3");
        Assert.True(File.Exists(expected1));
        Assert.True(File.Exists(expected2));

        // Ensure ancestor "RabbiA" was NOT created in the destination
        Assert.False(Directory.Exists(Path.Combine(_targetDriveDir, "שיעורים שהועתקו", "RabbiA")));
    }

    [Fact]
    public async Task FileCopyService_ThrowsUnauthorizedAccessException_WhenRelativeDestinationPathAttemptsTraversal()
    {
        // Arrange
        var copyService = new FileCopyService(
            new FreeSpaceCalculator(),
            new DestinationLockRegistry(),
            new DuplicateDetectionService(),
            new FolderPasswordService(Path.Combine(_testRoot, "pwd.json"), _lessonsDir),
            new CopyRecoveryService(),
            _lessonsDir);

        string srcFile = Path.Combine(_lessonsDir, "security_test.mp3");
        await File.WriteAllBytesAsync(srcFile, new byte[1024]);

        // Act & Assert - attempting to write outside 'שיעורים שהועתקו' via path traversal
        await Assert.ThrowsAsync<UnauthorizedAccessException>(async () =>
        {
            await copyService.StartCopyJobAsync(
                targetDrive: _targetDriveDir,
                files: [(srcFile, "../../escaped_file.mp3")]);
        });
    }

    [Fact]
    public async Task CopySingleFileAsync_ReportsProgressWithUploadMode_AndCopiesFileAtomically()
    {
        // Arrange
        var copyService = new FileCopyService(
            new FreeSpaceCalculator(),
            new DestinationLockRegistry(),
            new DuplicateDetectionService(),
            new FolderPasswordService(Path.Combine(_testRoot, "pwd.json"), _lessonsDir),
            new CopyRecoveryService(),
            _lessonsDir);

        string srcFile = Path.Combine(_testRoot, "upload_test.mp3");
        byte[] testData = new byte[256 * 1024];
        new Random(42).NextBytes(testData);
        await File.WriteAllBytesAsync(srcFile, testData);

        string destDir = Path.Combine(_testRoot, "pending_test");
        string destFile = Path.Combine(destDir, "uploaded.mp3");

        var progressUpdates = new List<CopyProgress>();
        copyService.ProgressChanged += (_, progress) =>
        {
            progressUpdates.Add(progress);
        };

        // Act
        await copyService.CopySingleFileAsync(srcFile, destFile, "שיעור נסיוני.mp3");

        // Assert
        Assert.True(File.Exists(destFile));
        Assert.Equal(testData.Length, new FileInfo(destFile).Length);
        Assert.NotEmpty(progressUpdates);
        Assert.All(progressUpdates, p => Assert.Equal("upload", p.CopyMode));
        Assert.Equal("שיעור נסיוני.mp3", progressUpdates.First().CurrentFileName);
        Assert.Equal(CopyJobStatus.Completed, progressUpdates.Last().Status);
        Assert.Equal(100.0, progressUpdates.Last().PercentOverall);
    }

    [Fact]
    public void RollingSpeedTracker_ComputesAverageOverSlidingWindow()
    {
        // Arrange: 3-second window
        var tracker = new RollingSpeedTracker(windowSeconds: 3.0);
        long freq = System.Diagnostics.Stopwatch.Frequency;

        // Act & Assert 1: t=0, 0 bytes -> returns 0
        long s0 = tracker.Update(0, 0);
        Assert.Equal(0, s0);

        // Act & Assert 2: t=1s, 10 MB transferred -> 10 MB/s
        long s1 = tracker.Update(1 * freq, 10 * 1024 * 1024);
        Assert.Equal(10 * 1024 * 1024, s1);

        // Act & Assert 3: t=2s, 30 MB transferred (20 MB in 2nd sec) -> total 30 MB in 2s = 15 MB/s
        long s2 = tracker.Update(2 * freq, 30 * 1024 * 1024);
        Assert.Equal(15 * 1024 * 1024, s2);

        // Act & Assert 4: t=4s, 50 MB transferred (samples older than 3s, i.e. t=0, are pruned).
        // Oldest sample in 3s window is t=1s (10 MB).
        // Delta bytes: 50 - 10 = 40 MB. Delta time: 4 - 1 = 3s. Average speed = 40 MB / 3s.
        long s4 = tracker.Update(4 * freq, 50 * 1024 * 1024);
        long expectedSpeed = (40L * 1024 * 1024) / 3;
        Assert.Equal(expectedSpeed, s4);
    }

    [Fact]
    public async Task FileCopyService_JobsRetention_TrimsCompletedJobsBeyondLimit()
    {
        // Arrange
        var passwordService = new FolderPasswordService(Path.Combine(_testRoot, "pwd_retention.json"), _lessonsDir);
        var copyService = new FileCopyService(
            new FreeSpaceCalculator(_ => 500 * 1024 * 1024),
            new DestinationLockRegistry(),
            new DuplicateDetectionService(),
            passwordService,
            new CopyRecoveryService(),
            _lessonsDir);

        string srcFile = Path.Combine(_lessonsDir, "retention_test.mp3");
        await File.WriteAllBytesAsync(srcFile, [1, 2, 3, 4]);

        // Act - Run 14 separate small copy jobs
        for (int i = 0; i < 14; i++)
        {
            var tcs = new TaskCompletionSource<CopyJob>();
            EventHandler<CopyJob>? handler = null;
            handler = (_, job) =>
            {
                copyService.JobCompleted -= handler;
                tcs.TrySetResult(job);
            };
            copyService.JobCompleted += handler;

            await copyService.StartCopyJobAsync(
                targetDrive: _targetDriveDir,
                files: [(srcFile, $"dest_{i}.mp3")]);

            await tcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }

        // Assert: _jobs retention policy retains at most 10 completed jobs
        Assert.True(copyService.TrackedJobsCount <= 10, $"Expected at most 10 tracked jobs, but found {copyService.TrackedJobsCount}");
    }

    [Fact]
    public async Task FileCopyService_StartCopyFolderJobAsync_WhenSubfolderProtected_SilentlySkipsProtectedFiles()
    {
        // Arrange
        string pwdFile = Path.Combine(_testRoot, "pwd_subfolder.json");
        var passwordService = new FolderPasswordService(pwdFile, _lessonsDir);

        string parentDir = Path.Combine(_lessonsDir, "OpenParent");
        string secretSubDir = Path.Combine(parentDir, "SecretChild");
        Directory.CreateDirectory(secretSubDir);

        string openFile = Path.Combine(parentDir, "open_lesson.mp3");
        string secretFile = Path.Combine(secretSubDir, "secret_lesson.mp3");
        await File.WriteAllBytesAsync(openFile, [10, 20, 30]);
        await File.WriteAllBytesAsync(secretFile, [40, 50, 60]);

        // נעילת תת-התיקייה בסיסמה
        await passwordService.SetFolderPasswordAsync("OpenParent/SecretChild", "SecretPass123");

        var copyService = new FileCopyService(
            new FreeSpaceCalculator(_ => 500 * 1024 * 1024),
            new DestinationLockRegistry(),
            new DuplicateDetectionService(),
            passwordService,
            new CopyRecoveryService(),
            _lessonsDir);

        var tcs = new TaskCompletionSource<CopyJob>();
        copyService.JobCompleted += (_, job) => tcs.TrySetResult(job);

        // Act: העתקת תיקיית האב ללא הזנת סיסמה
        var job = await copyService.StartCopyFolderJobAsync(
            targetDrive: _targetDriveDir,
            sourceFolderPath: "OpenParent",
            folderPassword: null);

        var completedJob = await tcs.Task.WaitAsync(TimeSpan.FromSeconds(5));

        // Assert: רק הקובץ הפתוח הועתק, הקובץ המוגן דולג בשקט
        Assert.Equal(CopyJobStatus.Completed, completedJob.Status);
        Assert.Equal(1, completedJob.FilesCompleted);

        string targetManagedDir = Path.Combine(_targetDriveDir, "שיעורים שהועתקו", "OpenParent");
        Assert.True(File.Exists(Path.Combine(targetManagedDir, "open_lesson.mp3")));
        Assert.False(File.Exists(Path.Combine(targetManagedDir, "SecretChild", "secret_lesson.mp3")));
    }

    [Fact]
    public async Task FileCopyService_StartCopyFolderJobAsync_WhenAllSubfoldersProtectedAndNoPassword_ThrowsInvalidOperationException()
    {
        // Arrange
        string pwdFile = Path.Combine(_testRoot, "pwd_all_protected.json");
        var passwordService = new FolderPasswordService(pwdFile, _lessonsDir);

        string parentDir = Path.Combine(_lessonsDir, "LockedParent");
        string secretSubDir = Path.Combine(parentDir, "SecretChildOnly");
        Directory.CreateDirectory(secretSubDir);

        string secretFile = Path.Combine(secretSubDir, "only_secret.mp3");
        await File.WriteAllBytesAsync(secretFile, [1, 2, 3]);

        await passwordService.SetFolderPasswordAsync("LockedParent/SecretChildOnly", "Pass999");

        var copyService = new FileCopyService(
            new FreeSpaceCalculator(_ => 500 * 1024 * 1024),
            new DestinationLockRegistry(),
            new DuplicateDetectionService(),
            passwordService,
            new CopyRecoveryService(),
            _lessonsDir);

        // Act & Assert: מאחר שכל הקבצים בתיקייה מוגנים ודולגו, נזרקת שגיאה ברורה
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            copyService.StartCopyFolderJobAsync(
                targetDrive: _targetDriveDir,
                sourceFolderPath: "LockedParent",
                folderPassword: null));
    }

    [Fact]
    public async Task DuplicateDetectionService_WithLockRegistry_SkipsLockedCandidates()
    {
        // Arrange
        var lockRegistry = new DestinationLockRegistry();
        var service = new DuplicateDetectionService(lockRegistry);

        string src = Path.Combine(_lessonsDir, "track.mp3");
        string dest = Path.Combine(_targetDriveDir, "track.mp3");
        string altCandidate1 = Path.Combine(_targetDriveDir, "track (1).mp3");

        await File.WriteAllBytesAsync(src, [1, 2, 3]);
        await File.WriteAllBytesAsync(dest, [1, 2, 3]);

        // נועלים את המועמד הראשון (1) באמצעות נעילה אקטיבית
        using var activeLock = await lockRegistry.AcquireLockAsync(altCandidate1);

        // Act
        var result = await service.CheckDuplicateAsync(src, dest);

        Assert.True(result.Exists);
        Assert.Equal(Path.Combine(_targetDriveDir, "track (2).mp3"), result.SuggestedAlternativePath);
    }

    [Fact]
    public async Task StartCopyJobAsync_WithKeepBoth_ConcurrentJobs_ProduceUniqueNonCollidingFiles()
    {
        // Arrange
        var lockRegistry = new DestinationLockRegistry();
        var duplicateService = new DuplicateDetectionService(lockRegistry);
        var freeSpace = new FreeSpaceCalculator(_ => 500 * 1024 * 1024);
        var passwordService = new FolderPasswordService(Path.Combine(_testRoot, "pwd_keepboth.json"), _lessonsDir);
        var copyService = new FileCopyService(
            freeSpace,
            lockRegistry,
            duplicateService,
            passwordService,
            new CopyRecoveryService(),
            _lessonsDir);

        string src1 = Path.Combine(_lessonsDir, "shared_lesson.mp3");
        await File.WriteAllBytesAsync(src1, [1, 2, 3, 4, 5]);

        // יצירת קובץ ראשוני קיים בתיקיית היעד
        string managedTargetDir = Path.Combine(_targetDriveDir, "שיעורים שהועתקו");
        Directory.CreateDirectory(managedTargetDir);
        string existingTarget = Path.Combine(managedTargetDir, "shared_lesson.mp3");
        await File.WriteAllBytesAsync(existingTarget, [9, 9, 9]);

        var tcs1 = new TaskCompletionSource<CopyJob>();
        var tcs2 = new TaskCompletionSource<CopyJob>();
        int completedCount = 0;
        copyService.JobCompleted += (_, job) =>
        {
            if (Interlocked.Increment(ref completedCount) == 1)
                tcs1.TrySetResult(job);
            else
                tcs2.TrySetResult(job);
        };

        // Act - שתי עבודות נפרדות מנסות להעתיק את אותו הקובץ עם KeepBoth במקביל
        var job1 = await copyService.StartCopyJobAsync(
            targetDrive: _targetDriveDir,
            files: [(src1, "shared_lesson.mp3")],
            duplicateAction: DuplicateAction.KeepBoth);

        var job2 = await copyService.StartCopyJobAsync(
            targetDrive: _targetDriveDir,
            files: [(src1, "shared_lesson.mp3")],
            duplicateAction: DuplicateAction.KeepBoth);

        await Task.WhenAll(tcs1.Task, tcs2.Task).WaitAsync(TimeSpan.FromSeconds(5));

        // Assert - שני הקבצים נוצרו בשמות שונים (1) ו-(2) ללא התנגשות
        Assert.Equal(CopyJobStatus.Completed, job1.Status);
        Assert.Equal(CopyJobStatus.Completed, job2.Status);
        Assert.True(File.Exists(Path.Combine(managedTargetDir, "shared_lesson (1).mp3")));
        Assert.True(File.Exists(Path.Combine(managedTargetDir, "shared_lesson (2).mp3")));
    }

    [Fact]
    public async Task FileCopyService_CopySingleFileAsync_RespectsFreeSpaceAndLockRegistry()
    {
        // Arrange
        var lockRegistry = new DestinationLockRegistry();
        var freeSpace = new FreeSpaceCalculator(_ => 100); // 100 bytes available
        var copyService = new FileCopyService(
            freeSpace,
            lockRegistry,
            new DuplicateDetectionService(lockRegistry),
            new FolderPasswordService(Path.Combine(_testRoot, "pwd_single.json"), _lessonsDir),
            new CopyRecoveryService(),
            _lessonsDir);

        string src = Path.Combine(_lessonsDir, "big_upload.mp3");
        string dest = Path.Combine(_targetDriveDir, "big_upload.mp3");
        await File.WriteAllBytesAsync(src, new byte[1024]); // 1 KB > 100 bytes

        // Act & Assert 1: נכשל כשאין מספיק מקום פנוי
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            copyService.CopySingleFileAsync(src, dest));

        // Arrange 2: מקום פנוי מספיק אך היעד נעול
        var freeSpacePlenty = new FreeSpaceCalculator(_ => 10 * 1024 * 1024);
        var copyService2 = new FileCopyService(
            freeSpacePlenty,
            lockRegistry,
            new DuplicateDetectionService(lockRegistry),
            new FolderPasswordService(Path.Combine(_testRoot, "pwd_single2.json"), _lessonsDir),
            new CopyRecoveryService(),
            _lessonsDir);

        using (var destLock = await lockRegistry.AcquireLockAsync(dest))
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
            // Act & Assert 2: תלוי על הנעילה עד פסק זמן
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                copyService2.CopySingleFileAsync(src, dest, cancellationToken: cts.Token));
        }

        long reservedAfterCancel = freeSpacePlenty.GetReservedBytes(_targetDriveDir);
        Assert.Equal(0, reservedAfterCancel);

        // Arrange 3: העתקה תקינה ללא נעילה עם שטח מספיק
        await copyService2.CopySingleFileAsync(src, dest);
        Assert.True(File.Exists(dest));
        Assert.Equal(1024, new FileInfo(dest).Length);
        Assert.Equal(0, freeSpacePlenty.GetReservedBytes(_targetDriveDir)); // שוחרר מה-Ledger
    }

    [Fact]
    public void CopyJob_GetRemainingPendingBytes_ReturnsAccurateSum()
    {
        // Arrange
        var job = new CopyJob
        {
            Items =
            [
                new CopyFileItem { SizeBytes = 100, BytesTransferred = 100, Status = CopyFileStatus.Completed },
                new CopyFileItem { SizeBytes = 200, BytesTransferred = 0, Status = CopyFileStatus.Pending },
                new CopyFileItem { SizeBytes = 300, BytesTransferred = 0, Status = CopyFileStatus.Pending },
                new CopyFileItem { SizeBytes = 400, BytesTransferred = 0, Status = CopyFileStatus.Skipped }
            ]
        };

        // Act & Assert
        Assert.Equal(500, job.GetRemainingPendingBytes());
    }

    [Fact]
    public async Task CopyRecoveryService_CleansOrphanPartialFilesInPendingDirectory()
    {
        // Arrange
        string pendingDir = AppDataPaths.GetDefaultPendingDirectory();
        Directory.CreateDirectory(pendingDir);
        string orphanPartial = Path.Combine(pendingDir, "orphan_test_lesson.mp3.partial");
        await File.WriteAllBytesAsync(orphanPartial, [10, 20, 30]);

        var recovery = new CopyRecoveryService();

        // Act
        int cleaned = await recovery.RunStartupRecoveryAsync([]);

        // Assert
        Assert.True(cleaned >= 1);
        Assert.False(File.Exists(orphanPartial));
    }
}


