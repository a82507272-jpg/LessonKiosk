using System.IO;
using System.Text.Json;
using LessonKiosk.Core.Models;
using LessonKiosk.Core.Services;
using LessonKiosk.Enforcement;

namespace LessonKiosk.Presentation.WebBridge.Commands;

internal static class PriEtzChaimUsbGuard
{
    public static bool IsPathOnConnectedDrive(string candidatePath, IUsbWatcherService usbWatcher, bool allowDevBypass)
    {
        if (allowDevBypass) return true;
        if (string.IsNullOrWhiteSpace(candidatePath)) return false;

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(candidatePath);
        }
        catch
        {
            return false;
        }

        string? root = Path.GetPathRoot(fullPath);
        if (string.IsNullOrWhiteSpace(root)) return false;

        var drives = usbWatcher.GetConnectedDrives();
        return drives.Any(d =>
            !string.IsNullOrWhiteSpace(d.DriveLetter) &&
            string.Equals(
                d.DriveLetter.TrimEnd('\\', '/') + "\\",
                root.TrimEnd('\\', '/') + "\\",
                StringComparison.OrdinalIgnoreCase));
    }

    public static List<(string SourcePath, string RelativeDestinationPath)> ParseCopyFiles(JsonElement payload)
    {
        var files = new List<(string SourcePath, string RelativeDestinationPath)>();
        if (!payload.TryGetProperty("files", out var filesArray) || filesArray.ValueKind != JsonValueKind.Array)
            return files;

        foreach (var item in filesArray.EnumerateArray())
        {
            string src = (item.TryGetProperty("sourcePath", out var sp) ? sp.GetString() : null)
                         ?? (item.TryGetProperty("SourcePath", out var sp2) ? sp2.GetString() : null)
                         ?? string.Empty;
            string dest = (item.TryGetProperty("relativeDestinationPath", out var dp) ? dp.GetString() : null)
                          ?? (item.TryGetProperty("RelativeDestinationPath", out var dp2) ? dp2.GetString() : null)
                          ?? string.Empty;

            if (!string.IsNullOrWhiteSpace(src))
            {
                files.Add((src, string.IsNullOrWhiteSpace(dest) ? Path.GetFileName(src) : dest));
            }
        }

        return files;
    }
}

public class PriEtzChaimGetStatusCommand(IPriEtzChaimService service) : IWebCommand
{
    public string Action => "priEtzChaimGetStatus";
    public bool RequiresAdmin => false;

    public Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        var s = service.GetStatus();
        return Task.FromResult<object?>(new
        {
            hasData = s.HasData,
            lastUpdatedUtc = s.LastUpdatedUtc?.ToString("O"),
            studentCount = s.StudentCount
        });
    }
}

public class PriEtzChaimLookupByIdCommand(IPriEtzChaimService service) : IWebCommand
{
    public string Action => "priEtzChaimLookupById";
    public bool RequiresAdmin => false;

    public Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        string rawId = payload.ValueKind == JsonValueKind.Object && payload.TryGetProperty("id", out var p)
            ? p.GetString() ?? string.Empty
            : string.Empty;

        var res = service.LookupById(rawId);
        return Task.FromResult<object?>(new
        {
            found = res.Found,
            normalizedId = res.NormalizedId,
            displayName = res.DisplayName,
            lastUpdatedUtc = res.LastUpdatedUtc?.ToString("O"),
            error = res.Error
        });
    }
}

public class PriEtzChaimBrowseCommand(IPriEtzChaimService service) : IWebCommand
{
    public string Action => "priEtzChaimBrowse";
    public bool RequiresAdmin => false;

    public Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        string studentId = payload.TryGetProperty("studentId", out var idProp) ? idProp.GetString() ?? string.Empty : string.Empty;
        string? subPath = payload.TryGetProperty("path", out var pathProp) ? pathProp.GetString() : null;

        var res = service.Browse(studentId, subPath);
        return Task.FromResult<object?>(new
        {
            currentPath = res.CurrentPath,
            folders = res.Folders.Select(f => new
            {
                name = f.Name,
                path = f.RelativePath,
                isProtected = false,
                subFolderCount = f.SubFolderCount,
                totalSizeBytes = f.TotalSizeBytes
            }),
            files = res.Files.Select(f => new
            {
                fileName = f.FileName,
                relativePath = f.RelativePath,
                fullPath = f.FullPath,
                sizeBytes = f.SizeBytes,
                fileExtension = f.FileExtension,
                lastModified = f.LastModified.ToString("O"),
                duration = string.Empty
            })
        });
    }
}

public class PriEtzChaimGetFolderFilesCommand(IPriEtzChaimService service) : IWebCommand
{
    public string Action => "priEtzChaimGetFolderFiles";
    public bool RequiresAdmin => false;

    public Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        string studentId = payload.TryGetProperty("studentId", out var idProp) ? idProp.GetString() ?? string.Empty : string.Empty;
        string? subPath = payload.TryGetProperty("folderPath", out var pathProp) ? pathProp.GetString() : null;

        var files = service.GetFolderFiles(studentId, subPath);
        return Task.FromResult<object?>(files);
    }
}

public class PriEtzChaimStartCopyCommand(
    IPriEtzChaimService service,
    IFileCopyService copyService,
    IConfigService configService) : IWebCommand
{
    public string Action => "priEtzChaimStartCopy";
    public bool RequiresAdmin => false;

    public async Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        string studentId = payload.GetProperty("studentId").GetString() ?? string.Empty;
        var lookup = service.LookupById(studentId);
        if (!lookup.Found || string.IsNullOrEmpty(lookup.FolderPath))
            throw new InvalidOperationException(lookup.Error ?? "לא נמצאה תיקיית בחור מורשית.");

        string targetDrive = payload.GetProperty("targetDrive").GetString()!;
        var duplicateAction = DuplicateAction.Overwrite;
        if (payload.TryGetProperty("duplicateAction", out var dup) && Enum.TryParse<DuplicateAction>(dup.GetString(), true, out var parsed))
            duplicateAction = parsed;

        string? destinationFolder = payload.TryGetProperty("destinationFolder", out var df) ? df.GetString() : null;
        if (string.IsNullOrWhiteSpace(destinationFolder)) destinationFolder = null;

        var cfg = await configService.GetConfigAsync(cancellationToken);
        string managedDest = string.IsNullOrWhiteSpace(cfg.PriEtzChaimDestinationFolderName)
            ? "פרי עץ חיים"
            : cfg.PriEtzChaimDestinationFolderName;

        var files = PriEtzChaimUsbGuard.ParseCopyFiles(payload);
        var job = await copyService.StartCopyJobAsync(
            targetDrive,
            files,
            folderPassword: null,
            duplicateAction: duplicateAction,
            progress: null,
            folderPasswords: null,
            destinationFolder: destinationFolder,
            allowedSourceRoot: lookup.FolderPath,
            overrideManagedDestFolderName: managedDest);

        return new { jobId = job.Id, status = job.Status.ToString(), totalFiles = job.TotalFiles, totalBytes = job.TotalBytes };
    }
}

public class PriEtzChaimAppendCopyCommand(
    IPriEtzChaimService service,
    IFileCopyService copyService,
    IConfigService configService) : IWebCommand
{
    public string Action => "priEtzChaimAppendCopy";
    public bool RequiresAdmin => false;

    public async Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        string studentId = payload.GetProperty("studentId").GetString() ?? string.Empty;
        var lookup = service.LookupById(studentId);
        if (!lookup.Found || string.IsNullOrEmpty(lookup.FolderPath))
            throw new InvalidOperationException(lookup.Error ?? "לא נמצאה תיקיית בחור מורשית.");

        string? jobId = payload.TryGetProperty("jobId", out var jId) ? jId.GetString() : null;
        string targetDrive = payload.GetProperty("targetDrive").GetString()!;
        var duplicateAction = DuplicateAction.Overwrite;
        if (payload.TryGetProperty("duplicateAction", out var dup) && Enum.TryParse<DuplicateAction>(dup.GetString(), true, out var parsed))
            duplicateAction = parsed;

        string? destinationFolder = payload.TryGetProperty("destinationFolder", out var df) ? df.GetString() : null;
        if (string.IsNullOrWhiteSpace(destinationFolder)) destinationFolder = null;

        var cfg = await configService.GetConfigAsync(cancellationToken);
        string managedDest = string.IsNullOrWhiteSpace(cfg.PriEtzChaimDestinationFolderName)
            ? "פרי עץ חיים"
            : cfg.PriEtzChaimDestinationFolderName;

        var files = PriEtzChaimUsbGuard.ParseCopyFiles(payload);
        var job = await copyService.AppendFilesToJobAsync(
            jobId,
            targetDrive,
            files,
            folderPassword: null,
            folderPasswords: null,
            destinationFolder: destinationFolder,
            duplicateAction: duplicateAction,
            allowedSourceRoot: lookup.FolderPath,
            overrideManagedDestFolderName: managedDest);

        return new { jobId = job.Id, status = job.Status.ToString(), totalFiles = job.TotalFiles, totalBytes = job.TotalBytes, addedCount = files.Count };
    }
}

public class PriEtzChaimBrowseUsbCommand(
    IUsbWatcherService usbWatcher,
    bool isDevMode = false) : IWebCommand
{
    public string Action => "priEtzChaimBrowseUsb";
    public bool RequiresAdmin => false;
    public AdminRole RequiredRole => AdminRole.PriEtzChaim;

    public Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        string targetPath = payload.TryGetProperty("path", out var p) ? p.GetString() ?? string.Empty : string.Empty;
        if (string.IsNullOrWhiteSpace(targetPath))
        {
            var firstDrive = usbWatcher.GetConnectedDrives().FirstOrDefault();
            if (firstDrive == null)
                return Task.FromResult<object?>(new { currentPath = string.Empty, folders = Array.Empty<object>() });
            targetPath = firstDrive.DriveLetter;
        }

        if (!PriEtzChaimUsbGuard.IsPathOnConnectedDrive(targetPath, usbWatcher, isDevMode))
            throw new UnauthorizedAccessException("הגישה מוגבלת לכונני USB מחוברים בלבד.");

        string fullPath = Path.GetFullPath(targetPath);
        if (!Directory.Exists(fullPath))
            return Task.FromResult<object?>(new { currentPath = fullPath, folders = Array.Empty<object>() });

        var folders = new List<object>();
        foreach (var dir in Directory.EnumerateDirectories(fullPath))
        {
            try
            {
                var attrs = File.GetAttributes(dir);
                if ((attrs & (FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint)) != 0)
                    continue;
                folders.Add(new { name = Path.GetFileName(dir), path = dir });
            }
            catch { }
        }

        return Task.FromResult<object?>(new { currentPath = fullPath, folders });
    }
}

public class PriEtzChaimPreviewImportCommand(
    IPriEtzChaimService service,
    IUsbWatcherService usbWatcher,
    bool isDevMode = false) : IWebCommand
{
    public string Action => "priEtzChaimPreviewImport";
    public bool RequiresAdmin => false;
    public AdminRole RequiredRole => AdminRole.PriEtzChaim;

    public Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        string sourceFolderPath = payload.GetProperty("sourceFolderPath").GetString() ?? string.Empty;
        if (!PriEtzChaimUsbGuard.IsPathOnConnectedDrive(sourceFolderPath, usbWatcher, isDevMode))
            throw new UnauthorizedAccessException("יש לבחור תיקייה מתוך כונן USB מחובר בלבד.");

        var preview = service.PreviewImport(sourceFolderPath);
        return Task.FromResult<object?>(new
        {
            validStudentCount = preview.ValidStudentCount,
            totalFileCount = preview.TotalFileCount,
            totalBytes = preview.TotalBytes,
            missingIdFolders = preview.MissingIdFolders,
            duplicateIdGroups = preview.DuplicateIdGroups.Select(g => new { id = g.Id, folderNames = g.FolderNames }),
            emptyFolders = preview.EmptyFolders
        });
    }
}

public class PriEtzChaimImportFolderCommand(
    IPriEtzChaimService service,
    IFileCopyService copyService,
    IUsbWatcherService usbWatcher,
    bool isDevMode = false) : IWebCommand
{
    public string Action => "priEtzChaimImportFolder";
    public bool RequiresAdmin => false;
    public AdminRole RequiredRole => AdminRole.PriEtzChaim;

    public async Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        string sourceFolderPath = payload.GetProperty("sourceFolderPath").GetString() ?? string.Empty;
        if (!PriEtzChaimUsbGuard.IsPathOnConnectedDrive(sourceFolderPath, usbWatcher, isDevMode))
            throw new UnauthorizedAccessException("יש לבחור תיקייה מתוך כונן USB מחובר בלבד.");

        if (copyService.GetActiveJobs().Count > 0)
        {
            return new
            {
                success = false,
                validStudentCount = 0,
                totalFileCount = 0,
                totalBytes = 0L,
                lastUpdatedUtc = (string?)null,
                error = "קיימת עבודת העתקה פעילה בעמדה. יש להמתין לסיומה לפני החלפת המאגר."
            };
        }

        var res = await service.ImportFromFolderAsync(sourceFolderPath, cancellationToken);
        return new
        {
            success = res.Success,
            validStudentCount = res.ValidStudentCount,
            totalFileCount = res.TotalFileCount,
            totalBytes = res.TotalBytes,
            lastUpdatedUtc = res.LastUpdatedUtc?.ToString("O"),
            error = res.Error
        };
    }
}
