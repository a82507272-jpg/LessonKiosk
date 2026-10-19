using System.Text.Json;
using LessonKiosk.Core.Exceptions;
using LessonKiosk.Core.Services;
using LessonKiosk.Enforcement;

namespace LessonKiosk.Presentation.WebBridge.Commands;

public class GetFolderTreeCommand : IWebCommand
{
    private readonly IFolderTreeService _treeService;

    public string Action => "getFolderTree";
    public bool RequiresAdmin => false;

    public GetFolderTreeCommand(IFolderTreeService treeService)
    {
        _treeService = treeService;
    }

    public async Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        bool includeFiles = payload.ValueKind == JsonValueKind.Object &&
                            payload.TryGetProperty("includeFiles", out var inc) &&
                            inc.GetBoolean();

        return await _treeService.GetTreeAsync(includeFiles, cancellationToken);
    }
}

public class GetFolderFilesCommand : IWebCommand
{
    private readonly IFolderTreeService _treeService;
    private readonly IConfigService? _configService;
    private readonly IFolderPasswordService? _passwordService;
    private readonly AdminExitGate? _adminExitGate;

    public string Action => "getFolderFiles";
    public bool RequiresAdmin => false;

    public GetFolderFilesCommand(
        IFolderTreeService treeService,
        IConfigService? configService = null,
        IFolderPasswordService? passwordService = null,
        AdminExitGate? adminExitGate = null)
    {
        _treeService = treeService;
        _configService = configService;
        _passwordService = passwordService;
        _adminExitGate = adminExitGate;
    }

    public async Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        string folderPath = payload.ValueKind == JsonValueKind.Object && payload.TryGetProperty("folderPath", out var p) ? p.GetString() ?? string.Empty : string.Empty;
        string? password = payload.ValueKind == JsonValueKind.Object && payload.TryGetProperty("password", out var pwd) ? pwd.GetString() : null;
        bool recursive = payload.ValueKind == JsonValueKind.Object && payload.TryGetProperty("recursive", out var r) && r.GetBoolean();

        if (_configService != null && _passwordService != null && (_adminExitGate?.IsInAdminMode != true))
        {
            var config = await _configService.GetConfigAsync(cancellationToken);
            if (config.BlockProtectedFoldersAccess)
            {
                bool isProtected = await _passwordService.IsFolderProtectedAsync(folderPath, cancellationToken);
                if (isProtected)
                {
                    throw new UnauthorizedFolderAccessException(folderPath);
                }
            }
        }

        return await _treeService.GetFilesAsync(folderPath, password, recursive, cancellationToken);
    }
}

public class VerifyFolderPasswordCommand : IWebCommand
{
    private readonly IFolderPasswordService _passwordService;
    private readonly IConfigService? _configService;
    private readonly AdminExitGate? _adminExitGate;

    public string Action => "verifyFolderPassword";
    public bool RequiresAdmin => false;

    public VerifyFolderPasswordCommand(
        IFolderPasswordService passwordService,
        IConfigService? configService = null,
        AdminExitGate? adminExitGate = null)
    {
        _passwordService = passwordService;
        _configService = configService;
        _adminExitGate = adminExitGate;
    }

    public async Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        string folderPath = payload.TryGetProperty("folderPath", out var p) ? p.GetString() ?? string.Empty : string.Empty;
        string? password = payload.TryGetProperty("password", out var pwd) ? pwd.GetString() : null;

        if (_configService != null && (_adminExitGate?.IsInAdminMode != true))
        {
            var config = await _configService.GetConfigAsync(cancellationToken);
            if (config.BlockProtectedFoldersAccess)
            {
                bool isProtected = await _passwordService.IsFolderProtectedAsync(folderPath, cancellationToken);
                if (isProtected)
                {
                    return new { isValid = false, isBlocked = true };
                }
            }
        }

        bool isValid = await _passwordService.VerifyPasswordAsync(folderPath, password, cancellationToken);
        return new { isValid };
    }
}

public class VerifyContentPasswordCommand : IWebCommand
{
    private readonly IFolderPasswordService _passwordService;

    public string Action => "verifyContentPassword";
    public bool RequiresAdmin => false;

    public VerifyContentPasswordCommand(IFolderPasswordService passwordService)
    {
        _passwordService = passwordService;
    }

    public async Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        string password = payload.TryGetProperty("password", out var p) ? p.GetString() ?? string.Empty : string.Empty;
        bool isValid = await _passwordService.VerifyContentPasswordAsync(password, cancellationToken);
        return new { isValid };
    }
}

public class ChangeContentPasswordCommand : IWebCommand
{
    private readonly IFolderPasswordService _passwordService;
    private readonly IFolderTreeService? _treeService;

    public string Action => "changeContentPassword";
    public bool RequiresAdmin => true;

    public ChangeContentPasswordCommand(IFolderPasswordService passwordService, IFolderTreeService? treeService = null)
    {
        _passwordService = passwordService;
        _treeService = treeService;
    }

    public async Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        string newPassword = payload.GetProperty("newPassword").GetString()!;
        await _passwordService.SetUnifiedContentPasswordAsync(newPassword, cancellationToken);
        _treeService?.InvalidateSearchCache();
        return new { success = true };
    }
}

public class SetFolderPasswordCommand : IWebCommand
{
    private readonly IFolderPasswordService _passwordService;
    private readonly IFolderTreeService? _treeService;

    public string Action => "setFolderPassword";
    public bool RequiresAdmin => true;

    public SetFolderPasswordCommand(IFolderPasswordService passwordService, IFolderTreeService? treeService = null)
    {
        _passwordService = passwordService;
        _treeService = treeService;
    }

    public async Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        string folderPath = payload.GetProperty("folderPath").GetString()!;
        string? password = payload.TryGetProperty("password", out var p) ? p.GetString() : null;

        if (string.IsNullOrWhiteSpace(password))
        {
            await _passwordService.ProtectFolderAsync(folderPath, cancellationToken);
        }
        else
        {
            await _passwordService.SetFolderPasswordAsync(folderPath, password, cancellationToken);
        }

        _treeService?.InvalidateSearchCache();

        return new { success = true };
    }
}

public class RemoveFolderPasswordCommand : IWebCommand
{
    private readonly IFolderPasswordService _passwordService;
    private readonly IFolderTreeService? _treeService;

    public string Action => "removeFolderPassword";
    public bool RequiresAdmin => true;

    public RemoveFolderPasswordCommand(IFolderPasswordService passwordService, IFolderTreeService? treeService = null)
    {
        _passwordService = passwordService;
        _treeService = treeService;
    }

    public async Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        string folderPath = payload.GetProperty("folderPath").GetString()!;
        await _passwordService.RemoveFolderPasswordAsync(folderPath, cancellationToken);
        _treeService?.InvalidateSearchCache();
        return new { success = true };
    }
}
