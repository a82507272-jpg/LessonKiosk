using System.IO;
using Microsoft.Extensions.DependencyInjection;
using LessonKiosk.Core;
using LessonKiosk.Core.Extensibility;
using LessonKiosk.Core.Services;
using LessonKiosk.Enforcement;
using LessonKiosk.Enforcement.Providers;
using LessonKiosk.Presentation;
using LessonKiosk.Presentation.WebBridge;
using LessonKiosk.Presentation.WebBridge.Commands;
using LessonKiosk.App.Services;

namespace LessonKiosk.App;

/// <summary>
/// אחראי על הרכבת שרשרת התלויות (DI) וסדר העלייה של האפליקציה (Composition Root).
/// סדר עליה: טעינת שירותים -> אתחול LockdownProvider -> ניקוי שאריות התאוששות -> הצגת חלון ראשי.
/// </summary>
public static class AppBootstrapper
{
    public static ServiceProvider BuildServiceProvider(string? baseDir = null, bool isDevMode = false)
    {
        string root = baseDir ?? AppDomain.CurrentDomain.BaseDirectory;
        string dataDir = baseDir != null
            ? Path.Combine(baseDir, "data")
            : AppDataPaths.GetDefaultDataDirectory();

        // נדידה חד-פעמית של נתונים ישנים מתיקיית התוכנה אם קיימים
        if (baseDir == null)
        {
            MigrateExistingDataIfNeeded(Path.Combine(root, "data"), dataDir);
        }

        string lessonsDir = Path.Combine(dataDir, "lessons");
        string pendingDir = Path.Combine(dataDir, "pending");
        string configDir = Path.Combine(dataDir, "config");
        string logsDir = Path.Combine(dataDir, "logs");
        string uiDir = ResolveUiDirectory(root);

        // וידוא קיום תיקיות תשתית
        Directory.CreateDirectory(dataDir);
        Directory.CreateDirectory(lessonsDir);
        Directory.CreateDirectory(pendingDir);
        Directory.CreateDirectory(configDir);
        Directory.CreateDirectory(logsDir);

        var services = new ServiceCollection();

        // 0. שירות רישוי חומרה (License)
        services.AddSingleton<MachineIdService>();
        services.AddSingleton<ILicenseService>(sp => new LicenseService(
            sp.GetRequiredService<MachineIdService>(),
            configDir));

        // 1. שכבת ה-Core (Backend)
        services.AddSingleton<IFreeSpaceCalculator, FreeSpaceCalculator>();
        services.AddSingleton<IDestinationLockRegistry, DestinationLockRegistry>();
        services.AddSingleton<IDuplicateDetectionService, DuplicateDetectionService>();
        services.AddSingleton<ILogService>(_ => new LogService(logsDir));
        services.AddSingleton<IConfigService>(_ => new ConfigService(Path.Combine(configDir, "config.json")));
        services.AddSingleton<IFolderPasswordService>(sp => new FolderPasswordService(Path.Combine(configDir, "folder_passwords.json"), lessonsDir));
        services.AddSingleton<ILessonsPathProvider>(sp =>
        {
            var pwdService = sp.GetRequiredService<IFolderPasswordService>();
            var provider = new LessonsPathProvider(
                sp.GetRequiredService<IConfigService>(),
                pwdService,
                lessonsDir,
                sp.GetRequiredService<ILogService>(),
                Path.Combine(configDir, "config.json"));
            if (pwdService is FolderPasswordService concretePwd)
            {
                concretePwd.AttachPathProvider(provider);
            }
            return provider;
        });
        services.AddSingleton<IFolderTreeService>(sp => new FolderTreeService(
            sp.GetRequiredService<IFolderPasswordService>(),
            sp.GetRequiredService<ILessonsPathProvider>()));
        services.AddSingleton<IPriEtzChaimService>(sp =>
        {
            var svc = new PriEtzChaimService(
                Path.Combine(dataDir, "pri-etz-chaim"),
                Path.Combine(configDir, "pri_etz_chaim_meta.json"),
                sp.GetRequiredService<ILogService>());
            svc.RecoverIfNeeded();
            return svc;
        });
        services.AddSingleton<INoiseReductionEngine, NullNoiseReductionEngine>();
        services.AddSingleton<IRequestQueueService>(sp => new RequestQueueService(
            sp.GetRequiredService<ILogService>(),
            sp.GetRequiredService<IFolderPasswordService>(),
            sp.GetRequiredService<INoiseReductionEngine>(),
            sp.GetRequiredService<IDuplicateDetectionService>(),
            pendingDir,
            sp.GetRequiredService<ILessonsPathProvider>(),
            sp.GetRequiredService<IFileCopyService>()));
        services.AddSingleton<ICopyRecoveryService>(sp => new CopyRecoveryService(sp.GetRequiredService<ILogService>()));
        services.AddSingleton<IUsbWatcherService>(sp =>
        {
            List<string>? excludedDrives = null;
            string cfgFile = Path.Combine(configDir, "config.json");
            if (File.Exists(cfgFile))
            {
                try
                {
                    string json = File.ReadAllText(cfgFile);
                    var cfg = System.Text.Json.JsonSerializer.Deserialize<LessonKiosk.Core.Models.AppDesignConfig>(
                        json,
                        new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    if (cfg?.ExcludedDrives != null && cfg.ExcludedDrives.Count > 0)
                    {
                        excludedDrives = cfg.ExcludedDrives;
                    }
                }
                catch { }
            }

            return new UsbWatcherService(
                sp.GetRequiredService<IFreeSpaceCalculator>(),
                null,
                sp.GetRequiredService<ILogService>(),
                excludedDrives)
            {
                IncludeInternalDrives = isDevMode
            };
        });
        services.AddSingleton<IFileCopyService>(sp => new FileCopyService(
            sp.GetRequiredService<IFreeSpaceCalculator>(),
            sp.GetRequiredService<IDestinationLockRegistry>(),
            sp.GetRequiredService<IDuplicateDetectionService>(),
            sp.GetRequiredService<IFolderPasswordService>(),
            sp.GetRequiredService<ICopyRecoveryService>(),
            sp.GetRequiredService<ILessonsPathProvider>(),
            sp.GetRequiredService<IConfigService>(),
            sp.GetRequiredService<ILogService>()));

        // 2. שכבת ה-Enforcement (Lockdown) והרשאות מנהל
        services.AddSingleton<IAdminPasswordService>(_ => new AdminPasswordService(Path.Combine(configDir, "admin_hash.json")));
        services.AddSingleton<InputGuard>();
        services.AddSingleton<AdminExitGate>(sp =>
        {
            var adminPwdService = sp.GetRequiredService<IAdminPasswordService>();
            var guard = sp.GetRequiredService<InputGuard>();
            return new AdminExitGate(async pwd =>
            {
                if (await adminPwdService.VerifyAdminPasswordAsync(pwd))
                    return AdminRole.FullAdmin;
                if (await adminPwdService.VerifyPriEtzChaimPasswordAsync(pwd))
                    return AdminRole.PriEtzChaim;
                return AdminRole.None;
            }, guard);
        });

        services.AddSingleton<ILockdownProvider>(sp =>
            isDevMode
                ? new DevNullLockdownProvider()
                : LockdownProviderFactory.CreateProvider(
                    Path.Combine(configDir, "enforcement.json"),
                    sp.GetRequiredService<InputGuard>()));
        services.AddSingleton<HeartbeatService>();

        // 3. שכבת ה-Presentation (WebBridge Commands)
        services.AddSingleton<IWebCommand, GetFolderTreeCommand>();
        services.AddSingleton<IWebCommand>(sp => new GetFolderFilesCommand(
            sp.GetRequiredService<IFolderTreeService>(),
            sp.GetRequiredService<IConfigService>(),
            sp.GetRequiredService<IFolderPasswordService>(),
            sp.GetRequiredService<AdminExitGate>()));
        services.AddSingleton<IWebCommand>(sp => new BrowseFolderCommand(
            sp.GetRequiredService<IFolderTreeService>(),
            sp.GetRequiredService<IFolderPasswordService>(),
            sp.GetRequiredService<AdminExitGate>()));
        services.AddSingleton<IWebCommand, CreateFolderCommand>();
        services.AddSingleton<IWebCommand, RenameEntryCommand>();
        services.AddSingleton<IWebCommand, DeleteEntryCommand>();
        services.AddSingleton<IWebCommand, SearchFolderTreeCommand>();
        services.AddSingleton<IWebCommand>(sp => new GetAudioDurationsCommand(
            sp.GetRequiredService<ILessonsPathProvider>(),
            sp.GetRequiredService<IFolderPasswordService>(),
            sp.GetRequiredService<AdminExitGate>()));
        services.AddSingleton<IWebCommand>(sp => new ResolveUsbDestinationCommand(
            sp.GetRequiredService<IFileCopyService>(),
            sp.GetRequiredService<IConfigService>()));
        services.AddSingleton<IWebCommand>(sp => new VerifyFolderPasswordCommand(
            sp.GetRequiredService<IFolderPasswordService>(),
            sp.GetRequiredService<IConfigService>(),
            sp.GetRequiredService<AdminExitGate>()));
        services.AddSingleton<IWebCommand, VerifyContentPasswordCommand>();
        services.AddSingleton<IWebCommand>(sp => new SetFolderPasswordCommand(
            sp.GetRequiredService<IFolderPasswordService>(),
            sp.GetRequiredService<IFolderTreeService>()));
        services.AddSingleton<IWebCommand>(sp => new ChangeContentPasswordCommand(
            sp.GetRequiredService<IFolderPasswordService>(),
            sp.GetRequiredService<IFolderTreeService>()));
        services.AddSingleton<IWebCommand>(sp => new RemoveFolderPasswordCommand(
            sp.GetRequiredService<IFolderPasswordService>(),
            sp.GetRequiredService<IFolderTreeService>()));
        services.AddSingleton<IWebCommand, StartCopyCommand>();
        services.AddSingleton<IWebCommand, AppendCopyCommand>();
        services.AddSingleton<IWebCommand, StartCopyFolderCommand>();
        services.AddSingleton<IWebCommand, CancelCopyCommand>();
        services.AddSingleton<IWebCommand, GetActiveJobsCommand>();
        services.AddSingleton<IWebCommand, GetConnectedDrivesCommand>();
        services.AddSingleton<IWebCommand>(sp => new SubmitRequestCommand(
            sp.GetRequiredService<IRequestQueueService>(),
            sp.GetRequiredService<IUsbWatcherService>(),
            sp.GetRequiredService<AdminExitGate>()));
        services.AddSingleton<IWebCommand, GetPendingRequestsCommand>();
        services.AddSingleton<IWebCommand, GetAllRequestsCommand>();
        services.AddSingleton<IWebCommand, ApproveRequestCommand>();
        services.AddSingleton<IWebCommand, RejectRequestCommand>();
        services.AddSingleton<IWebCommand, LoginAdminCommand>();
        services.AddSingleton<IWebCommand, LogoutAdminCommand>();
        services.AddSingleton<IWebCommand, VerifyAdminPasswordCommand>();
        services.AddSingleton<IWebCommand, ChangeAdminPasswordCommand>();
        services.AddSingleton<IWebCommand, ChangePriEtzChaimPasswordCommand>();
        services.AddSingleton<IWebCommand>(sp => new GetConfigCommand(
            sp.GetRequiredService<IConfigService>(),
            sp.GetRequiredService<ILessonsPathProvider>()));
        services.AddSingleton<IWebCommand, UpdateConfigCommand>();
        services.AddSingleton<IWebCommand, SetLessonsRootCommand>();
        services.AddSingleton<IWebCommand, PickFolderCommand>();
        services.AddSingleton<IWebCommand, PickAnnouncementFileCommand>();
        services.AddSingleton<IWebCommand, GetLogsCommand>();
        services.AddSingleton<IWebCommand, RequestMaintenanceExitCommand>();
        services.AddSingleton<IWebCommand>(sp => new GetSystemInfoCommand(
            isDevMode,
            sp.GetRequiredService<AdminExitGate>(),
            sp.GetRequiredService<IAdminPasswordService>()));
        services.AddSingleton<IWebCommand>(sp => new OpenEmergencyExitCommand(() => sp.GetRequiredService<MainWindow>().OpenEmergencyExitDialog()));
        services.AddSingleton<IWebCommand>(sp => new DevToggleInternalDrivesCommand(
            sp.GetRequiredService<IUsbWatcherService>(),
            isDevMode));
        services.AddSingleton<IWebCommand, PriEtzChaimGetStatusCommand>();
        services.AddSingleton<IWebCommand, PriEtzChaimLookupByIdCommand>();
        services.AddSingleton<IWebCommand, PriEtzChaimBrowseCommand>();
        services.AddSingleton<IWebCommand, PriEtzChaimGetFolderFilesCommand>();
        services.AddSingleton<IWebCommand, PriEtzChaimStartCopyCommand>();
        services.AddSingleton<IWebCommand, PriEtzChaimAppendCopyCommand>();
        services.AddSingleton<IWebCommand>(sp => new PriEtzChaimBrowseUsbCommand(
            sp.GetRequiredService<IUsbWatcherService>(),
            isDevMode));
        services.AddSingleton<IWebCommand>(sp => new PriEtzChaimPreviewImportCommand(
            sp.GetRequiredService<IPriEtzChaimService>(),
            sp.GetRequiredService<IUsbWatcherService>(),
            isDevMode));
        services.AddSingleton<IWebCommand>(sp => new PriEtzChaimImportFolderCommand(
            sp.GetRequiredService<IPriEtzChaimService>(),
            sp.GetRequiredService<IFileCopyService>(),
            sp.GetRequiredService<IUsbWatcherService>(),
            isDevMode));

        services.AddSingleton<WebMessageRouter>(sp =>
            new WebMessageRouter(
                sp.GetServices<IWebCommand>(),
                sp.GetRequiredService<AdminExitGate>(),
                sp.GetRequiredService<ILogService>()));

        // 4. חלון ראשי
        services.AddSingleton<MainWindow>(sp => new MainWindow(
            sp.GetRequiredService<WebMessageRouter>(),
            sp.GetRequiredService<AdminExitGate>(),
            sp.GetRequiredService<IUsbWatcherService>(),
            sp.GetRequiredService<IFileCopyService>(),
            uiDir,
            sp.GetRequiredService<ILogService>(),
            sp.GetService<ILockdownProvider>(),
            sp.GetRequiredService<IAdminPasswordService>(),
            sp.GetService<IFolderTreeService>(),
            pendingDir,
            sp.GetService<IPriEtzChaimService>()));

        return services.BuildServiceProvider();
    }

    private static string ResolveUiDirectory(string root)
    {
        // 1. חיפוש כלפי מעלה לאיתור תיקיית ה-ui המקורית של הפרויקט (למשל בהרצה מסביבת פיתוח / IDE)
        var dir = new DirectoryInfo(root);
        while (dir != null)
        {
            string candidate = Path.Combine(dir.FullName, "ui", "kiosk", "index.html");
            if (File.Exists(candidate))
            {
                return Path.Combine(dir.FullName, "ui");
            }
            dir = dir.Parent;
        }

        // 2. ברירת מחדל בתיקיית ה-BaseDirectory של התוכנית
        return Path.Combine(root, "ui");
    }

    private static void MigrateExistingDataIfNeeded(string legacyDataDir, string targetDataDir)
    {
        try
        {
            if (!Directory.Exists(legacyDataDir))
                return;

            // אם תיקיית היעד כבר מכילה קובץ config.json, לא דורסים
            string targetConfig = Path.Combine(targetDataDir, "config", "config.json");
            if (File.Exists(targetConfig))
                return;

            // העתקת תוכן התיקייה הישנה אל תיקיית היעד החדשה
            CopyDirectoryRecursive(legacyDataDir, targetDataDir);
        }
        catch
        {
            // שגיאות נדידה אינן מונעות את עליית המערכת
        }
    }

    private static void CopyDirectoryRecursive(string sourceDir, string targetDir)
    {
        Directory.CreateDirectory(targetDir);

        foreach (var file in Directory.GetFiles(sourceDir))
        {
            string destFile = Path.Combine(targetDir, Path.GetFileName(file));
            if (!File.Exists(destFile))
            {
                File.Copy(file, destFile, overwrite: false);
            }
        }

        foreach (var subDir in Directory.GetDirectories(sourceDir))
        {
            string destSubDir = Path.Combine(targetDir, Path.GetFileName(subDir));
            CopyDirectoryRecursive(subDir, destSubDir);
        }
    }
}
