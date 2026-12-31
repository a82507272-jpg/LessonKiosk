using System.Text.Json;
using LessonKiosk.App;
using LessonKiosk.Core.Models;
using LessonKiosk.Core.Services;
using LessonKiosk.Enforcement;
using LessonKiosk.Presentation.WebBridge;
using LessonKiosk.Presentation.WebBridge.Commands;
using Microsoft.Extensions.DependencyInjection;

namespace LessonKiosk.Tests;

public class WebBridgeTests : IDisposable
{
    private readonly string _testRoot;
    private readonly string _lessonsDir;
    private readonly string _pendingDir;
    private readonly string _logsDir;
    private readonly string _configDir;

    public WebBridgeTests()
    {
        _testRoot = Path.Combine(Path.GetTempPath(), "LessonKioskWebBridge_" + Guid.NewGuid().ToString("N"));
        _lessonsDir = Path.Combine(_testRoot, "lessons");
        _pendingDir = Path.Combine(_testRoot, "pending");
        _logsDir = Path.Combine(_testRoot, "logs");
        _configDir = Path.Combine(_testRoot, "config");

        Directory.CreateDirectory(_lessonsDir);
        Directory.CreateDirectory(_pendingDir);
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
            // Ignore cleanup
        }
    }

    [Fact]
    public async Task WebMessageRouter_RoutesKioskCommand_Successfully()
    {
        // Arrange
        var passwordService = new FolderPasswordService(Path.Combine(_configDir, "pwd.json"), _lessonsDir);
        var treeService = new FolderTreeService(passwordService, _lessonsDir);
        var adminGate = new AdminExitGate(_ => true);

        var commands = new List<IWebCommand>
        {
            new GetFolderTreeCommand(treeService)
        };

        var router = new WebMessageRouter(commands, adminGate);

        // Act
        string requestJson = "{\"id\":\"req-1\",\"action\":\"getFolderTree\",\"payload\":{}}";
        string responseJson = await router.RouteMessageAsync(requestJson);

        // Assert
        using var doc = JsonDocument.Parse(responseJson);
        var root = doc.RootElement;

        Assert.Equal("req-1", root.GetProperty("id").GetString());
        Assert.Equal("getFolderTree", root.GetProperty("action").GetString());
        Assert.True(root.GetProperty("success").GetBoolean());
        Assert.True(root.TryGetProperty("data", out var data));
        Assert.NotEqual(JsonValueKind.Null, data.ValueKind);
    }

    [Fact]
    public async Task WebMessageRouter_RoutesDoubleStringifiedJson_Successfully()
    {
        // Arrange
        var passwordService = new FolderPasswordService(Path.Combine(_configDir, "pwd.json"), _lessonsDir);
        var treeService = new FolderTreeService(passwordService, _lessonsDir);
        var adminGate = new AdminExitGate(_ => true);

        var commands = new List<IWebCommand>
        {
            new GetFolderTreeCommand(treeService)
        };

        var router = new WebMessageRouter(commands, adminGate);

        // Act: Mimic JS passing a JSON.stringify string where WebView2 delivers a JSON string literal
        string innerJson = "{\"id\":\"req-str-1\",\"action\":\"getFolderTree\",\"payload\":{}}";
        string doubleStringifiedJson = JsonSerializer.Serialize(innerJson);
        string responseJson = await router.RouteMessageAsync(doubleStringifiedJson);

        // Assert
        using var doc = JsonDocument.Parse(responseJson);
        var root = doc.RootElement;

        Assert.Equal("req-str-1", root.GetProperty("id").GetString());
        Assert.Equal("getFolderTree", root.GetProperty("action").GetString());
        Assert.True(root.GetProperty("success").GetBoolean());
    }

    [Fact]
    public async Task WebMessageRouter_BlocksAdminCommand_WhenNotInAdminMode()
    {
        // Arrange
        var logService = new LogService(_logsDir);
        var passwordService = new FolderPasswordService(Path.Combine(_configDir, "pwd.json"), _lessonsDir);
        var queueService = new RequestQueueService(logService, passwordService, pendingDirectory: _pendingDir, lessonsRootDirectory: _lessonsDir);
        var adminGate = new AdminExitGate(input => input == "MasterKey");

        var commands = new List<IWebCommand>
        {
            new GetPendingRequestsCommand(queueService)
        };

        var router = new WebMessageRouter(commands, adminGate);

        // Act 1: Call admin command when gate is NOT in admin mode
        Assert.False(adminGate.IsInAdminMode);
        string requestJson = "{\"id\":\"req-admin\",\"action\":\"getPendingRequests\",\"payload\":{}}";
        string responseJson = await router.RouteMessageAsync(requestJson);

        // Assert 1: Blocked
        using (var doc = JsonDocument.Parse(responseJson))
        {
            var root = doc.RootElement;
            Assert.False(root.GetProperty("success").GetBoolean());
            Assert.Equal("AdminPermissionDenied", root.GetProperty("errorType").GetString());
        }

        // Act 2: Login to Admin mode
        bool loggedIn = await adminGate.TryEnterAdminModeAsync("MasterKey");
        Assert.True(loggedIn);
        Assert.True(adminGate.IsInAdminMode);

        // Act 3: Retry admin command
        string responseJson2 = await router.RouteMessageAsync(requestJson);

        // Assert 2: Succeeded
        using (var doc2 = JsonDocument.Parse(responseJson2))
        {
            var root2 = doc2.RootElement;
            Assert.True(root2.GetProperty("success").GetBoolean());
        }
    }

    [Fact]
    public async Task WebMessageRouter_FolderPasswordCommands_RequireAdminMode()
    {
        // Arrange
        var passwordService = new FolderPasswordService(Path.Combine(_configDir, "pwd_bridge.json"), _lessonsDir);
        var adminGate = new AdminExitGate(input => input == "MasterKey");

        var commands = new List<IWebCommand>
        {
            new SetFolderPasswordCommand(passwordService),
            new RemoveFolderPasswordCommand(passwordService)
        };

        var router = new WebMessageRouter(commands, adminGate);

        string setReqJson = "{\"id\":\"req-set-1\",\"action\":\"setFolderPassword\",\"payload\":{\"folderPath\":\"secret\",\"password\":\"1234\"}}";
        string removeReqJson = "{\"id\":\"req-rem-1\",\"action\":\"removeFolderPassword\",\"payload\":{\"folderPath\":\"secret\"}}";

        // Act 1: במצב קיוסק (ללא מנהל) - הפקודות חייבות להיחסם!
        string setRespJson = await router.RouteMessageAsync(setReqJson);
        using (var doc = JsonDocument.Parse(setRespJson))
        {
            var root = doc.RootElement;
            Assert.False(root.GetProperty("success").GetBoolean());
            Assert.Equal("AdminPermissionDenied", root.GetProperty("errorType").GetString());
        }

        string remRespJson = await router.RouteMessageAsync(removeReqJson);
        using (var doc = JsonDocument.Parse(remRespJson))
        {
            var root = doc.RootElement;
            Assert.False(root.GetProperty("success").GetBoolean());
            Assert.Equal("AdminPermissionDenied", root.GetProperty("errorType").GetString());
        }

        // Act 2: כניסה למצב מנהל
        bool loggedIn = await adminGate.TryEnterAdminModeAsync("MasterKey");
        Assert.True(loggedIn);

        // Act 3: הרצת הפקודות כמנהל - חייבות להצליח!
        string setAdminResp = await router.RouteMessageAsync(setReqJson);
        using (var doc = JsonDocument.Parse(setAdminResp))
        {
            Assert.True(doc.RootElement.GetProperty("success").GetBoolean());
        }
        Assert.True(await passwordService.IsFolderProtectedAsync("secret"));

        string remAdminResp = await router.RouteMessageAsync(removeReqJson);
        using (var doc = JsonDocument.Parse(remAdminResp))
        {
            Assert.True(doc.RootElement.GetProperty("success").GetBoolean());
        }
        Assert.False(await passwordService.IsFolderProtectedAsync("secret"));
    }

    [Fact]
    public async Task WebMessageRouter_ReturnsCommandNotFound_ForUnknownAction()
    {
        // Arrange
        var adminGate = new AdminExitGate(_ => true);
        var router = new WebMessageRouter([], adminGate);

        // Act
        string requestJson = "{\"id\":\"req-999\",\"action\":\"unknownAction\",\"payload\":{}}";
        string responseJson = await router.RouteMessageAsync(requestJson);

        // Assert
        using var doc = JsonDocument.Parse(responseJson);
        var root = doc.RootElement;
        Assert.False(root.GetProperty("success").GetBoolean());
        Assert.Equal("CommandNotFound", root.GetProperty("errorType").GetString());
    }

    [Fact]
    public async Task GetSystemInfoCommand_ReturnsValidSystemInfo()
    {
        // Arrange
        var command = new GetSystemInfoCommand();
        var adminGate = new AdminExitGate(_ => true);
        var router = new WebMessageRouter([command], adminGate);

        // Act - direct command execute
        var resultObj = await command.ExecuteAsync(default);
        Assert.NotNull(resultObj);

        // Act - router execute
        string requestJson = "{\"id\":\"req-sys-1\",\"action\":\"getSystemInfo\",\"payload\":{}}";
        string responseJson = await router.RouteMessageAsync(requestJson);

        // Assert
        using var doc = JsonDocument.Parse(responseJson);
        var root = doc.RootElement;
        Assert.True(root.GetProperty("success").GetBoolean());

        var data = root.GetProperty("data");
        Assert.True(data.TryGetProperty("machineName", out var m) && !string.IsNullOrEmpty(m.GetString()));
        Assert.True(data.TryGetProperty("osVersion", out var o) && !string.IsNullOrEmpty(o.GetString()));
        Assert.True(data.TryGetProperty("appVersion", out var a) && a.GetString() == "3.0.0");
    }

    [Fact]
    public async Task WebBridge_StartCopyCommand_PassesFolderPasswords_Successfully()
    {
        // Arrange
        var passwordService = new FolderPasswordService(Path.Combine(_configDir, "pwd_copy_bridge.json"), _lessonsDir);
        await passwordService.SetFolderPasswordAsync("protected_shiur", "KioskPin42");

        string folder = Path.Combine(_lessonsDir, "protected_shiur");
        Directory.CreateDirectory(folder);
        string srcFile = Path.Combine(folder, "shiur.mp3");
        await File.WriteAllBytesAsync(srcFile, [7, 8, 9]);

        var copyService = new FileCopyService(
            new FreeSpaceCalculator(_ => 500 * 1024 * 1024),
            new DestinationLockRegistry(),
            new DuplicateDetectionService(),
            passwordService,
            new CopyRecoveryService(),
            _lessonsDir);

        var adminGate = new AdminExitGate(_ => true);
        var router = new WebMessageRouter([new StartCopyCommand(copyService)], adminGate);

        string targetDrive = Path.Combine(_testRoot, "usb_target");
        Directory.CreateDirectory(targetDrive);

        var copyPayload = new
        {
            id = "copy-req-pwd-1",
            action = "startCopy",
            payload = new
            {
                targetDrive = targetDrive,
                files = new[]
                {
                    new { sourcePath = srcFile, relativeDestinationPath = "shiur.mp3" }
                },
                folderPasswords = new Dictionary<string, string>
                {
                    ["protected_shiur"] = "KioskPin42"
                }
            }
        };

        // Act
        string responseJson = await router.RouteMessageAsync(JsonSerializer.Serialize(copyPayload));

        // Assert
        using var doc = JsonDocument.Parse(responseJson);
        var root = doc.RootElement;
        Assert.True(root.GetProperty("success").GetBoolean());
        Assert.True(root.GetProperty("data").TryGetProperty("jobId", out var jobIdProp));
        Assert.False(string.IsNullOrEmpty(jobIdProp.GetString()));
    }

    [Fact]
    public async Task WebBridge_StartCopyCommand_PassesDestinationFolder_Successfully()
    {
        // Arrange
        string lessonsRoot = Path.Combine(_testRoot, "lessons_bridge_dest");
        Directory.CreateDirectory(lessonsRoot);
        string srcFile = Path.Combine(lessonsRoot, "test_lesson.mp3");
        await File.WriteAllBytesAsync(srcFile, [1, 2, 3, 4, 5]);

        var copyService = new FileCopyService(
            new FreeSpaceCalculator(_ => 1024 * 1024 * 1024),
            new DestinationLockRegistry(),
            new DuplicateDetectionService(),
            new FolderPasswordService(Path.Combine(_testRoot, "pwd_bridge_dest.json"), lessonsRoot),
            new CopyRecoveryService(),
            lessonsRoot);

        var adminGate = new AdminExitGate(_ => true);
        var router = new WebMessageRouter([new StartCopyCommand(copyService)], adminGate);

        string targetDrive = Path.Combine(_testRoot, "usb_target_dest");
        Directory.CreateDirectory(targetDrive);
        string customSubfolder = Path.Combine(targetDrive, "שיעורים שהועתקו", "שיעורי_בוקר");

        var copyPayload = new
        {
            id = "copy-req-dest-1",
            action = "startCopy",
            payload = new
            {
                targetDrive = targetDrive,
                destinationFolder = customSubfolder,
                files = new[]
                {
                    new { sourcePath = srcFile, relativeDestinationPath = "test_lesson.mp3" }
                }
            }
        };

        // Act
        string responseJson = await router.RouteMessageAsync(JsonSerializer.Serialize(copyPayload));

        // Assert
        using var doc = JsonDocument.Parse(responseJson);
        var root = doc.RootElement;
        Assert.True(root.GetProperty("success").GetBoolean());
        Assert.True(root.GetProperty("data").TryGetProperty("jobId", out var jobIdProp));
        Assert.False(string.IsNullOrEmpty(jobIdProp.GetString()));
    }

    [Fact]
    public void CopyProgress_And_CopyJob_Serialization_MatchesExpectedJson()
    {
        var jsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = false,
            Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
        };

        var progress = new LessonKiosk.Core.Models.CopyProgress
        {
            JobId = "job-1",
            CurrentFileName = "lesson.mp3",
            CurrentFileIndex = 1,
            TotalFiles = 1,
            CurrentFileBytesTransferred = 500,
            CurrentFileTotalBytes = 1000,
            TotalBytesTransferred = 500,
            TotalBytes = 1000,
            BytesPerSecond = 1024 * 1024
        };

        var evtMsg = new { @event = "copyProgress", data = progress };
        string json = JsonSerializer.Serialize(evtMsg, jsonOptions);

        using var doc = JsonDocument.Parse(json);
        var data = doc.RootElement.GetProperty("data");
        Assert.Equal("lesson.mp3", data.GetProperty("currentFileName").GetString());
        Assert.Equal(50.0, data.GetProperty("percentOverall").GetDouble());

        var job = new LessonKiosk.Core.Models.CopyJob
        {
            Id = "job-1",
            Status = LessonKiosk.Core.Models.CopyJobStatus.Completed,
            Items = new List<LessonKiosk.Core.Models.CopyFileItem>
            {
                new LessonKiosk.Core.Models.CopyFileItem
                {
                    SourcePath = "a.mp3",
                    DestinationPath = "b.mp3",
                    SizeBytes = 1000,
                    BytesTransferred = 1000,
                    Status = LessonKiosk.Core.Models.CopyFileStatus.Completed
                }
            }
        };
        var jobMsg = new { @event = "copyJobCompleted", data = job };
        string jobJson = JsonSerializer.Serialize(jobMsg, jsonOptions);
        using var jobDoc = JsonDocument.Parse(jobJson);
        var jobData = jobDoc.RootElement.GetProperty("data");
        Assert.Equal(1, jobData.GetProperty("filesCompleted").GetInt32());
    }

    [Fact]
    public async Task VerifyAdminPasswordCommand_ValidAndInvalidPassword_ReturnsCorrectStatus()
    {
        var adminHashFile = Path.Combine(_configDir, "admin_hash.json");
        var adminPwdService = new AdminPasswordService(adminHashFile);
        var cmd = new VerifyAdminPasswordCommand(adminPwdService);

        // By default password is "admin"
        var validPayload = JsonDocument.Parse("{\"password\":\"admin\"}").RootElement;
        var validResult = await cmd.ExecuteAsync(validPayload);
        Assert.NotNull(validResult);
        var jsonValid = JsonSerializer.Serialize(validResult);
        using var docValid = JsonDocument.Parse(jsonValid);
        Assert.True(docValid.RootElement.GetProperty("isValid").GetBoolean());

        // Incorrect password
        var invalidPayload = JsonDocument.Parse("{\"password\":\"wrong_pass\"}").RootElement;
        var invalidResult = await cmd.ExecuteAsync(invalidPayload);
        Assert.NotNull(invalidResult);
        var jsonInvalid = JsonSerializer.Serialize(invalidResult);
        using var docInvalid = JsonDocument.Parse(jsonInvalid);
        Assert.False(docInvalid.RootElement.GetProperty("isValid").GetBoolean());
    }

    [Fact]
    public async Task BrowseFolderCommand_SafeEnumeration_DoesNotThrowOnRestrictedDirectories()
    {
        var passwordService = new FolderPasswordService(Path.Combine(_configDir, "pwd.json"), _lessonsDir);
        var treeService = new FolderTreeService(passwordService, _lessonsDir);
        var cmd = new BrowseFolderCommand(treeService, passwordService);

        // Create a test folder with subdirectories and audio files
        string testUsbDir = Path.Combine(_testRoot, "usb_test");
        Directory.CreateDirectory(testUsbDir);
        Directory.CreateDirectory(Path.Combine(testUsbDir, "normal_folder"));
        File.WriteAllText(Path.Combine(testUsbDir, "song.mp3"), "audio");

        string requestJson = JsonSerializer.Serialize(new
        {
            path = testUsbDir,
            allowedUsbRoot = testUsbDir,
            mode = "both"
        });
        var payload = JsonDocument.Parse(requestJson).RootElement;

        var result = await cmd.ExecuteAsync(payload);
        Assert.NotNull(result);

        string resJson = JsonSerializer.Serialize(result);
        using var doc = JsonDocument.Parse(resJson);
        Assert.Equal(testUsbDir, doc.RootElement.GetProperty("currentPath").GetString());
        var folders = doc.RootElement.GetProperty("folders");
        Assert.True(folders.GetArrayLength() >= 1);
        var files = doc.RootElement.GetProperty("files");
        Assert.True(files.GetArrayLength() >= 1);
    }

    [Fact]
    public async Task BrowseFolderCommand_ProtectedFolder_AllowsFullAdminAndBlocksKiosk()
    {
        var passwordService = new FolderPasswordService(Path.Combine(_configDir, "pwd_protected.json"), _lessonsDir);
        var treeService = new FolderTreeService(passwordService, _lessonsDir);

        string protectedDir = Path.Combine(_lessonsDir, "SecretFolder");
        Directory.CreateDirectory(protectedDir);
        File.WriteAllText(Path.Combine(protectedDir, "shiur.mp3"), "audio");
        await passwordService.SetFolderPasswordAsync("SecretFolder", "4321");

        var gate = new AdminExitGate(pwd => pwd == "admin-secret");
        var cmd = new BrowseFolderCommand(treeService, passwordService, gate);

        var payload = JsonDocument.Parse(JsonSerializer.Serialize(new
        {
            path = "SecretFolder",
            mode = "both"
        })).RootElement;

        // Kiosk mode: blocked without password
        await Assert.ThrowsAsync<LessonKiosk.Core.Exceptions.UnauthorizedFolderAccessException>(
            () => cmd.ExecuteAsync(payload));

        // FullAdmin mode: allowed without folder password, still marked protected
        Assert.Equal(AdminRole.FullAdmin, await gate.TryEnterRoleAsync("admin-secret"));
        var result = await cmd.ExecuteAsync(payload);
        Assert.NotNull(result);

        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(result));
        Assert.True(doc.RootElement.GetProperty("isProtected").GetBoolean());
        Assert.Equal(1, doc.RootElement.GetProperty("files").GetArrayLength());
    }

    [Fact]
    public async Task VerifyContentPasswordCommand_And_ChangeContentPasswordCommand_WorkCorrectly()
    {
        var passwordService = new FolderPasswordService(Path.Combine(_configDir, "pwd_content.json"), _lessonsDir);
        var verifyCmd = new VerifyContentPasswordCommand(passwordService);
        var changeCmd = new ChangeContentPasswordCommand(passwordService);

        // 1. Default PIN is 1234
        var defaultPayload = JsonDocument.Parse("{\"password\":\"1234\"}").RootElement;
        var defaultRes = await verifyCmd.ExecuteAsync(defaultPayload);
        using var defaultDoc = JsonDocument.Parse(JsonSerializer.Serialize(defaultRes));
        Assert.True(defaultDoc.RootElement.GetProperty("isValid").GetBoolean());

        // 2. Change PIN
        var changePayload = JsonDocument.Parse("{\"newPassword\":\"Pass9876\"}").RootElement;
        var changeRes = await changeCmd.ExecuteAsync(changePayload);
        using var changeDoc = JsonDocument.Parse(JsonSerializer.Serialize(changeRes));
        Assert.True(changeDoc.RootElement.GetProperty("success").GetBoolean());

        // 3. Verify new PIN works and old fails
        var newPayload = JsonDocument.Parse("{\"password\":\"Pass9876\"}").RootElement;
        var newRes = await verifyCmd.ExecuteAsync(newPayload);
        using var newDoc = JsonDocument.Parse(JsonSerializer.Serialize(newRes));
        Assert.True(newDoc.RootElement.GetProperty("isValid").GetBoolean());

        var oldPayload = JsonDocument.Parse("{\"password\":\"1234\"}").RootElement;
        var oldRes = await verifyCmd.ExecuteAsync(oldPayload);
        using var oldDoc = JsonDocument.Parse(JsonSerializer.Serialize(oldRes));
        Assert.False(oldDoc.RootElement.GetProperty("isValid").GetBoolean());
    }

    [Fact]
    public async Task WebMessageRouter_WhenCommandThrows_LogsErrorToLogService()
    {
        var logService = new LogService(_logsDir);
        var adminGate = new AdminExitGate(_ => true);
        var throwingCommand = new TestThrowingCommand();
        var router = new WebMessageRouter([throwingCommand], adminGate, logService);

        var msg = new
        {
            id = "test-fail-1",
            action = "testThrow",
            payload = new { foo = "bar" }
        };

        var responseJson = await router.RouteMessageAsync(JsonSerializer.Serialize(msg));
        using var doc = JsonDocument.Parse(responseJson);
        Assert.False(doc.RootElement.GetProperty("success").GetBoolean());

        var logs = await logService.GetLogsAsync(LogCategory.System);
        var errorLog = Assert.Single(logs, l => l.Action == "WebCommandError");
        Assert.Equal("testThrow", errorLog.Details["action"]);
        Assert.Equal("test-fail-1", errorLog.Details["messageId"]);
    }

    [Fact]
    public async Task UpdateConfigCommand_MergesPartialConfig_WithoutOverwritingExistingFields()
    {
        // Arrange
        var configPath = Path.Combine(_configDir, "config.json");
        var configService = new ConfigService(configPath);
        var initialConfig = new AppDesignConfig
        {
            StudioName = "בית מדרש היכל התורה",
            LessonsRootPath = @"D:\CustomLessons",
            DestinationFolderName = "שיעורים מיוחדים",
            NoiseReductionFolders = ["Folder1", "Folder2"],
            PrimaryColor = "#000000"
        };
        await configService.UpdateConfigAsync(initialConfig);

        var updateCommand = new UpdateConfigCommand(configService);

        // Act - Send only primaryColor update in lowercase/camelCase
        using var patchDoc = JsonDocument.Parse("{\"primaryColor\": \"#2563EB\"}");
        var result = await updateCommand.ExecuteAsync(patchDoc.RootElement);

        // Assert
        Assert.NotNull(result);
        var loadedConfig = await configService.GetConfigAsync();
        Assert.Equal("#2563EB", loadedConfig.PrimaryColor);
        Assert.Equal("בית מדרש היכל התורה", loadedConfig.StudioName);
        Assert.Equal(@"D:\CustomLessons", loadedConfig.LessonsRootPath);
        Assert.Equal("שיעורים מיוחדים", loadedConfig.DestinationFolderName);
        Assert.Equal(["Folder1", "Folder2"], loadedConfig.NoiseReductionFolders);
    }

    [Fact]
    public void WebBridge_All49Commands_RegisteredWithUniqueActions()
    {
        using var sp = AppBootstrapper.BuildServiceProvider(_testRoot, isDevMode: true);
        var commands = sp.GetServices<IWebCommand>().ToList();

        Assert.Equal(49, commands.Count);

        var actions = commands.Select(c => c.Action).ToList();
        var uniqueActions = actions.Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        Assert.Equal(actions.Count, uniqueActions.Count);
    }

    [Fact]
    public async Task WebBridge_AllAdminCommands_AreBlockedInKioskMode()
    {
        using var sp = AppBootstrapper.BuildServiceProvider(_testRoot, isDevMode: false);
        var commands = sp.GetServices<IWebCommand>().ToList();
        var adminGate = new AdminExitGate(_ => false);
        var router = new WebMessageRouter(commands, adminGate);

        var adminCommands = commands.Where(c => c.RequiresAdmin).ToList();
        Assert.Equal(16, adminCommands.Count);

        foreach (var cmd in adminCommands)
        {
            string reqJson = JsonSerializer.Serialize(new
            {
                id = $"req-{cmd.Action}",
                action = cmd.Action,
                payload = new { }
            });

            string respJson = await router.RouteMessageAsync(reqJson);
            using var doc = JsonDocument.Parse(respJson);
            var root = doc.RootElement;

            Assert.False(root.GetProperty("success").GetBoolean(), $"Command '{cmd.Action}' should be blocked in kiosk mode.");
            Assert.Equal("AdminPermissionDenied", root.GetProperty("errorType").GetString());
        }
    }

    [Fact]
    public async Task WebBridge_PriEtzChaimRole_BlocksFullAdminCommands_AllowsLogout()
    {
        using var sp = AppBootstrapper.BuildServiceProvider(_testRoot, isDevMode: false);
        var commands = sp.GetServices<IWebCommand>().ToList();
        var pwdService = sp.GetRequiredService<IAdminPasswordService>();
        await pwdService.SetPriEtzChaimPasswordAsync("pec-pass");

        var adminGate = sp.GetRequiredService<AdminExitGate>();
        var role = await adminGate.TryEnterRoleAsync("pec-pass");
        Assert.Equal(AdminRole.PriEtzChaim, role);
        Assert.False(adminGate.IsInAdminMode);
        Assert.True(adminGate.IsAuthenticated);

        var router = sp.GetRequiredService<WebMessageRouter>();
        var fullAdminCommands = commands.Where(c => c.RequiredRole == AdminRole.FullAdmin).ToList();
        Assert.Equal(15, fullAdminCommands.Count);

        foreach (var cmd in fullAdminCommands)
        {
            string reqJson = JsonSerializer.Serialize(new { id = $"pec-{cmd.Action}", action = cmd.Action, payload = new { } });
            string respJson = await router.RouteMessageAsync(reqJson);
            using var doc = JsonDocument.Parse(respJson);
            Assert.False(doc.RootElement.GetProperty("success").GetBoolean(), $"FullAdmin command '{cmd.Action}' must be blocked for PriEtzChaim role.");
            Assert.Equal("AdminPermissionDenied", doc.RootElement.GetProperty("errorType").GetString());
        }

        // Logout must succeed for PriEtzChaim role
        string logoutJson = JsonSerializer.Serialize(new { id = "pec-logout", action = "logoutAdmin", payload = new { } });
        string logoutResp = await router.RouteMessageAsync(logoutJson);
        using var logoutDoc = JsonDocument.Parse(logoutResp);
        Assert.True(logoutDoc.RootElement.GetProperty("success").GetBoolean());
        Assert.Equal(AdminRole.None, adminGate.CurrentRole);
    }

    [Fact]
    public async Task AdminPasswordService_PriEtzChaimPassword_LifecycleAndCollisionGuard()
    {
        string hashFile = Path.Combine(_configDir, "admin_hash_pec.json");
        var svc = new AdminPasswordService(hashFile);

        Assert.False(await svc.HasPriEtzChaimPasswordAsync());
        Assert.False(await svc.VerifyPriEtzChaimPasswordAsync("anything"));

        // Setting PriEtzChaim password equal to default FullAdmin password ("admin") must throw
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.SetPriEtzChaimPasswordAsync(AdminPasswordService.DefaultInitialPassword));

        // Setting a distinct PriEtzChaim password succeeds and persists across reload
        await svc.SetPriEtzChaimPasswordAsync("pec-secret-1");
        Assert.True(await svc.HasPriEtzChaimPasswordAsync());
        Assert.True(await svc.VerifyPriEtzChaimPasswordAsync("pec-secret-1"));
        Assert.False(await svc.VerifyAdminPasswordAsync("pec-secret-1"));

        var reloaded = new AdminPasswordService(hashFile);
        Assert.True(await reloaded.HasPriEtzChaimPasswordAsync());
        Assert.True(await reloaded.VerifyPriEtzChaimPasswordAsync("pec-secret-1"));

        // Setting FullAdmin password equal to PriEtzChaim password must throw
        await Assert.ThrowsAsync<InvalidOperationException>(() => reloaded.SetAdminPasswordAsync("pec-secret-1"));

        // Clearing PriEtzChaim password disables it
        await reloaded.SetPriEtzChaimPasswordAsync(null);
        Assert.False(await reloaded.HasPriEtzChaimPasswordAsync());
        Assert.False(await reloaded.VerifyPriEtzChaimPasswordAsync("pec-secret-1"));
    }

    [Fact]
    public async Task FileCopyService_CustomSourceRootAndManagedDest_EnforcesIsolation()
    {
        string pecRoot = Path.Combine(_testRoot, "pri-etz-chaim", "student-1");
        string otherStudent = Path.Combine(_testRoot, "pri-etz-chaim", "student-2");
        string fakeUsb = Path.Combine(_testRoot, "usb");
        Directory.CreateDirectory(pecRoot);
        Directory.CreateDirectory(otherStudent);
        Directory.CreateDirectory(fakeUsb);

        string allowedFile = Path.Combine(pecRoot, "ch1.docx");
        string otherFile = Path.Combine(otherStudent, "secret.docx");
        await File.WriteAllBytesAsync(allowedFile, [1, 2, 3, 4]);
        await File.WriteAllBytesAsync(otherFile, [9, 9, 9, 9]);

        var freeSpace = new FreeSpaceCalculator(_ => 10_000_000);
        var copyService = new FileCopyService(
            freeSpace,
            new DestinationLockRegistry(),
            new DuplicateDetectionService(),
            new FolderPasswordService(Path.Combine(_configDir, "fp.json"), _lessonsDir),
            new CopyRecoveryService(),
            _lessonsDir);

        // 1. Default StartCopyJobAsync without allowedSourceRoot MUST reject pri-etz-chaim files
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            copyService.StartCopyJobAsync(fakeUsb, [(allowedFile, "ch1.docx")]));

        // 2. With allowedSourceRoot = student-1, copying student-2's file MUST be rejected
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            copyService.StartCopyJobAsync(
                fakeUsb,
                [(otherFile, "secret.docx")],
                allowedSourceRoot: pecRoot,
                overrideManagedDestFolderName: "פרי עץ חיים"));

        // 3. Copying student-1's file to "פרי עץ חיים\כא טבת תשפז" succeeds
        string datedDest = Path.Combine(fakeUsb, "פרי עץ חיים", "כא טבת תשפז");
        var job = await copyService.StartCopyJobAsync(
            fakeUsb,
            [(allowedFile, "ch1.docx")],
            destinationFolder: datedDest,
            allowedSourceRoot: pecRoot,
            overrideManagedDestFolderName: "פרי עץ חיים");

        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (job.IsActive && DateTime.UtcNow < deadline)
        {
            await Task.Delay(25);
        }

        Assert.Equal(CopyJobStatus.Completed, job.Status);
        Assert.True(File.Exists(Path.Combine(datedDest, "ch1.docx")));
    }

    [Fact]
    public async Task SubmitRequestCommand_WhenInKioskMode_EnforcesUsbBoundary()
    {
        // Arrange
        var logService = new LogService(_logsDir);
        var passwordService = new FolderPasswordService(Path.Combine(_configDir, "pwd.json"), _lessonsDir);
        var queueService = new RequestQueueService(logService, passwordService, pendingDirectory: _pendingDir, lessonsRootDirectory: _lessonsDir);
        var usbWatcher = new UsbWatcherService(new FreeSpaceCalculator(_ => 1000000000), null, logService)
        {
            IncludeInternalDrives = false
        };
        var adminGate = new AdminExitGate(_ => false);
        var cmd = new SubmitRequestCommand(queueService, usbWatcher, adminGate);

        // קובץ אודיו על כונן פנימי מקומי (שאינו ברשימת ה-USB)
        string localAudioFile = Path.Combine(_testRoot, "internal_shiur.mp3");
        await File.WriteAllBytesAsync(localAudioFile, [1, 2, 3]);

        var payload = JsonDocument.Parse(JsonSerializer.Serialize(new
        {
            sourceFilePath = localAudioFile,
            studentName = "יוסי"
        })).RootElement;

        // Act & Assert 1: במצב קיוסק, נסיון הגשה מכונן מקומי שאינו USB נחסם עם UnauthorizedAccessException
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => cmd.ExecuteAsync(payload));

        // Act & Assert 2: במצב מנהל, הגשה מכל נתיב מורשית
        var adminAllowedGate = new AdminExitGate(_ => true);
        await adminAllowedGate.TryEnterAdminModeAsync("anything");
        var adminCmd = new SubmitRequestCommand(queueService, usbWatcher, adminAllowedGate);
        var res = await adminCmd.ExecuteAsync(payload);
        Assert.NotNull(res);
    }

    [Fact]
    public void PickAnnouncementFileCommand_FileExceedsLimit_ThrowsInvalidOperationException()
    {
        // 1. תמונה מעל 10MB
        string largeImagePath = Path.Combine(_testRoot, "large_image.png");
        using (var fs = new FileStream(largeImagePath, FileMode.Create, FileAccess.Write))
        {
            fs.SetLength(11 * 1024 * 1024); // 11MB
        }

        var exImage = Assert.Throws<InvalidOperationException>(() =>
            PickAnnouncementFileCommand.ProcessAnnouncementFile(largeImagePath));
        Assert.Contains("חורג מהמגבלה המותרת", exImage.Message);

        // 2. מסמך/טקסט מעל 5MB
        string largeDocPath = Path.Combine(_testRoot, "large_text.txt");
        using (var fs = new FileStream(largeDocPath, FileMode.Create, FileAccess.Write))
        {
            fs.SetLength(6 * 1024 * 1024); // 6MB
        }

        var exDoc = Assert.Throws<InvalidOperationException>(() =>
            PickAnnouncementFileCommand.ProcessAnnouncementFile(largeDocPath));
        Assert.Contains("חורג מהמגבלה המותרת", exDoc.Message);
    }

    private class TestThrowingCommand : IWebCommand
    {
        public string Action => "testThrow";
        public bool RequiresAdmin => false;
        public Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
        {
            throw new InvalidOperationException("Simulation of failure inside command");
        }
    }
}
