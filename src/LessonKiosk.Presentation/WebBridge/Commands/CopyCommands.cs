using System.IO;
using System.Text.Json;
using LessonKiosk.Core.Services;

namespace LessonKiosk.Presentation.WebBridge.Commands;

public class StartCopyCommand : IWebCommand
{
    private readonly IFileCopyService _copyService;

    public string Action => "startCopy";
    public bool RequiresAdmin => false;

    public StartCopyCommand(IFileCopyService copyService)
    {
        _copyService = copyService;
    }

    public async Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        string targetDrive = payload.GetProperty("targetDrive").GetString()!;
        string? folderPassword = payload.TryGetProperty("folderPassword", out var pwd) ? pwd.GetString() : null;

        var duplicateAction = DuplicateAction.Overwrite;
        if (payload.TryGetProperty("duplicateAction", out var dup) && Enum.TryParse<DuplicateAction>(dup.GetString(), true, out var parsedAction))
        {
            duplicateAction = parsedAction;
        }

        Dictionary<string, string>? folderPasswords = null;
        if (payload.TryGetProperty("folderPasswords", out var pwdsProp) && pwdsProp.ValueKind == JsonValueKind.Object)
        {
            folderPasswords = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var prop in pwdsProp.EnumerateObject())
            {
                var val = prop.Value.GetString();
                if (!string.IsNullOrEmpty(val))
                {
                    folderPasswords[prop.Name] = val;
                }
            }
        }

        var files = new List<(string SourcePath, string RelativeDestinationPath)>();
        if (payload.TryGetProperty("files", out var filesArray))
        {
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

                if (item.TryGetProperty("folderPassword", out var itemPwdProp) || item.TryGetProperty("FolderPassword", out itemPwdProp))
                {
                    string? itemPwd = itemPwdProp.GetString();
                    if (!string.IsNullOrEmpty(itemPwd))
                    {
                        folderPasswords ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                        folderPasswords[src] = itemPwd;
                    }
                }
            }
        }

        string? destinationFolder = (payload.TryGetProperty("destinationFolder", out var dfProp) ? dfProp.GetString() : null)
            ?? (payload.TryGetProperty("DestinationFolder", out var dfProp2) ? dfProp2.GetString() : null);

        if (string.IsNullOrWhiteSpace(destinationFolder))
        {
            destinationFolder = null;
        }

        var job = await _copyService.StartCopyJobAsync(targetDrive, files, folderPassword, duplicateAction, null, folderPasswords, destinationFolder);
        return new { jobId = job.Id, status = job.Status.ToString(), totalFiles = job.TotalFiles, totalBytes = job.TotalBytes };
    }
}

public class AppendCopyCommand : IWebCommand
{
    private readonly IFileCopyService _copyService;

    public string Action => "appendCopy";
    public bool RequiresAdmin => false;

    public AppendCopyCommand(IFileCopyService copyService)
    {
        _copyService = copyService;
    }

    public async Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        string? jobId = payload.TryGetProperty("jobId", out var jId) ? jId.GetString() : null;
        string targetDrive = payload.GetProperty("targetDrive").GetString()!;
        string? folderPassword = payload.TryGetProperty("folderPassword", out var pwd) ? pwd.GetString() : null;

        var duplicateAction = DuplicateAction.Overwrite;
        if (payload.TryGetProperty("duplicateAction", out var dup) && Enum.TryParse<DuplicateAction>(dup.GetString(), true, out var parsedAction))
        {
            duplicateAction = parsedAction;
        }

        Dictionary<string, string>? folderPasswords = null;
        if (payload.TryGetProperty("folderPasswords", out var pwdsProp) && pwdsProp.ValueKind == JsonValueKind.Object)
        {
            folderPasswords = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var prop in pwdsProp.EnumerateObject())
            {
                var val = prop.Value.GetString();
                if (!string.IsNullOrEmpty(val))
                {
                    folderPasswords[prop.Name] = val;
                }
            }
        }

        var files = new List<(string SourcePath, string RelativeDestinationPath)>();
        if (payload.TryGetProperty("files", out var filesArray))
        {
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

                if (item.TryGetProperty("folderPassword", out var itemPwdProp) || item.TryGetProperty("FolderPassword", out itemPwdProp))
                {
                    string? itemPwd = itemPwdProp.GetString();
                    if (!string.IsNullOrEmpty(itemPwd))
                    {
                        folderPasswords ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                        folderPasswords[src] = itemPwd;
                    }
                }
            }
        }

        string? destinationFolder = (payload.TryGetProperty("destinationFolder", out var dfProp) ? dfProp.GetString() : null)
            ?? (payload.TryGetProperty("DestinationFolder", out var dfProp2) ? dfProp2.GetString() : null);

        if (string.IsNullOrWhiteSpace(destinationFolder))
        {
            destinationFolder = null;
        }

        var job = await _copyService.AppendFilesToJobAsync(jobId, targetDrive, files, folderPassword, folderPasswords, destinationFolder, duplicateAction);
        return new { jobId = job.Id, status = job.Status.ToString(), totalFiles = job.TotalFiles, totalBytes = job.TotalBytes, addedCount = files.Count };
    }
}

public class StartCopyFolderCommand : IWebCommand
{
    private readonly IFileCopyService _copyService;

    public string Action => "startCopyFolder";
    public bool RequiresAdmin => false;

    public StartCopyFolderCommand(IFileCopyService copyService)
    {
        _copyService = copyService;
    }

    public async Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        string sourceFolderPath = payload.GetProperty("sourceFolderPath").GetString()!;
        string targetDrive = payload.GetProperty("targetDrive").GetString()!;
        string relativeTargetRoot = payload.TryGetProperty("relativeTargetRoot", out var r) ? r.GetString() ?? "" : "";
        string? folderPassword = payload.TryGetProperty("folderPassword", out var pwd) ? pwd.GetString() : null;

        var duplicateAction = DuplicateAction.Overwrite;
        if (payload.TryGetProperty("duplicateAction", out var dup) && Enum.TryParse<DuplicateAction>(dup.GetString(), true, out var parsedAction))
        {
            duplicateAction = parsedAction;
        }

        var job = await _copyService.StartCopyFolderJobAsync(sourceFolderPath, targetDrive, relativeTargetRoot, folderPassword, duplicateAction);
        return new { jobId = job.Id, status = job.Status.ToString(), totalFiles = job.TotalFiles, totalBytes = job.TotalBytes };
    }
}

public class CancelCopyCommand : IWebCommand
{
    private readonly IFileCopyService _copyService;

    public string Action => "cancelCopy";
    public bool RequiresAdmin => false;

    public CancelCopyCommand(IFileCopyService copyService)
    {
        _copyService = copyService;
    }

    public Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        string jobId = payload.GetProperty("jobId").GetString()!;
        bool cancelled = _copyService.CancelJob(jobId);
        return Task.FromResult<object?>(new { success = cancelled });
    }
}

public class GetActiveJobsCommand : IWebCommand
{
    private readonly IFileCopyService _copyService;

    public string Action => "getActiveJobs";
    public bool RequiresAdmin => false;

    public GetActiveJobsCommand(IFileCopyService copyService)
    {
        _copyService = copyService;
    }

    public Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        var active = _copyService.GetActiveJobs();
        return Task.FromResult<object?>(active);
    }
}
