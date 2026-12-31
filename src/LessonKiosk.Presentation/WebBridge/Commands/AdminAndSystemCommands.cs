using System.Text.Json;
using LessonKiosk.Core.Models;
using LessonKiosk.Core.Services;
using LessonKiosk.Enforcement;
using LessonKiosk.Enforcement.Models;

namespace LessonKiosk.Presentation.WebBridge.Commands;

public class LoginAdminCommand : IWebCommand
{
    private readonly AdminExitGate _adminExitGate;
    private readonly ILogService _logService;

    public string Action => "loginAdmin";
    public bool RequiresAdmin => false;

    public LoginAdminCommand(AdminExitGate adminExitGate, ILogService logService)
    {
        _adminExitGate = adminExitGate;
        _logService = logService;
    }

    public async Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        string password = payload.TryGetProperty("password", out var p) ? p.GetString() ?? "" : "";
        AdminRole role = await _adminExitGate.TryEnterRoleAsync(password);
        bool success = role != AdminRole.None;

        if (success)
        {
            string roleDesc = role == AdminRole.PriEtzChaim ? "כניסה למסך אחראי פרי עץ חיים" : "כניסה למסך ניהול";
            await _logService.RecordAdminSessionAsync("LoginSuccess", roleDesc, cancellationToken);
        }

        return new { success, role = ToRoleString(role) };
    }

    internal static string ToRoleString(AdminRole role) => role switch
    {
        AdminRole.FullAdmin => "admin",
        AdminRole.PriEtzChaim => "priEtzChaim",
        _ => "none"
    };
}

public class LogoutAdminCommand : IWebCommand
{
    private readonly AdminExitGate _adminExitGate;
    private readonly ILogService _logService;

    public string Action => "logoutAdmin";
    public bool RequiresAdmin => true;
    public AdminRole RequiredRole => AdminRole.PriEtzChaim;

    public LogoutAdminCommand(AdminExitGate adminExitGate, ILogService logService)
    {
        _adminExitGate = adminExitGate;
        _logService = logService;
    }

    public async Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        _adminExitGate.ReturnToKiosk();
        await _logService.RecordAdminSessionAsync("Logout", "חזרה למצב קיוסק", cancellationToken);
        return new { success = true };
    }
}

public class VerifyAdminPasswordCommand : IWebCommand
{
    private readonly IAdminPasswordService _adminPasswordService;

    public string Action => "verifyAdminPassword";
    public bool RequiresAdmin => false;

    public VerifyAdminPasswordCommand(IAdminPasswordService adminPasswordService)
    {
        _adminPasswordService = adminPasswordService ?? throw new ArgumentNullException(nameof(adminPasswordService));
    }

    public async Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        string password = payload.TryGetProperty("password", out var p) ? p.GetString() ?? "" : "";
        bool isValid = await _adminPasswordService.VerifyAdminPasswordAsync(password, cancellationToken);
        return new { isValid };
    }
}

public class ChangeAdminPasswordCommand : IWebCommand
{
    private readonly IAdminPasswordService _adminPasswordService;
    private readonly ILogService _logService;

    public string Action => "changeAdminPassword";
    public bool RequiresAdmin => true;

    public ChangeAdminPasswordCommand(IAdminPasswordService adminPasswordService, ILogService logService)
    {
        _adminPasswordService = adminPasswordService;
        _logService = logService;
    }

    public async Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        string newPassword = payload.GetProperty("newPassword").GetString()!;
        await _adminPasswordService.SetAdminPasswordAsync(newPassword, cancellationToken);
        await _logService.RecordAdminSessionAsync("ChangeAdminPassword", "סיסמת מנהל עודכנה בהצלחה", cancellationToken);
        return new { success = true };
    }
}

public class ChangePriEtzChaimPasswordCommand : IWebCommand
{
    private readonly IAdminPasswordService _adminPasswordService;
    private readonly ILogService _logService;

    public string Action => "changePriEtzChaimPassword";
    public bool RequiresAdmin => true;

    public ChangePriEtzChaimPasswordCommand(IAdminPasswordService adminPasswordService, ILogService logService)
    {
        _adminPasswordService = adminPasswordService;
        _logService = logService;
    }

    public async Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        string? newPassword = payload.TryGetProperty("newPassword", out var p) && p.ValueKind == JsonValueKind.String
            ? p.GetString()
            : null;
        await _adminPasswordService.SetPriEtzChaimPasswordAsync(newPassword, cancellationToken);
        bool hasPassword = !string.IsNullOrWhiteSpace(newPassword);
        await _logService.RecordAdminSessionAsync(
            "ChangePriEtzChaimPassword",
            hasPassword ? "סיסמת אחראי פרי עץ חיים עודכנה בהצלחה" : "סיסמת אחראי פרי עץ חיים הושבתה",
            cancellationToken);
        return new { success = true, hasPassword };
    }
}

public class GetConfigCommand : IWebCommand
{
    private readonly IConfigService _configService;
    private readonly ILessonsPathProvider? _pathProvider;

    public string Action => "getConfig";
    public bool RequiresAdmin => false;

    public GetConfigCommand(IConfigService configService, ILessonsPathProvider? pathProvider = null)
    {
        _configService = configService;
        _pathProvider = pathProvider;
    }

    public async Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        var config = await _configService.GetConfigAsync(cancellationToken);
        if (_pathProvider != null && string.IsNullOrWhiteSpace(config.LessonsRootPath))
        {
            config.LessonsRootPath = _pathProvider.CurrentLessonsRoot;
        }
        return config;
    }
}

public class UpdateConfigCommand : IWebCommand
{
    private readonly IConfigService _configService;

    public string Action => "updateConfig";
    public bool RequiresAdmin => true;

    public UpdateConfigCommand(IConfigService configService)
    {
        _configService = configService;
    }

    public async Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        var existing = await _configService.GetConfigAsync(cancellationToken);
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

        var currentObj = System.Text.Json.Nodes.JsonNode.Parse(JsonSerializer.Serialize(existing, options))?.AsObject();
        var patchObj = System.Text.Json.Nodes.JsonNode.Parse(payload.GetRawText())?.AsObject();

        if (currentObj == null || patchObj == null)
        {
            throw new ArgumentException("נתוני תצורה לא תקינים.");
        }

        foreach (var property in patchObj)
        {
            var targetProp = currentObj.FirstOrDefault(p => string.Equals(p.Key, property.Key, StringComparison.OrdinalIgnoreCase)).Key;
            if (targetProp != null)
            {
                currentObj[targetProp] = property.Value?.DeepClone();
            }
            else
            {
                currentObj[property.Key] = property.Value?.DeepClone();
            }
        }

        var updatedConfig = currentObj.Deserialize<AppDesignConfig>(options);
        if (updatedConfig == null)
        {
            throw new ArgumentException("נתוני תצורה לא תקינים.");
        }

        await _configService.UpdateConfigAsync(updatedConfig, cancellationToken);
        return new { success = true };
    }
}

public class GetLogsCommand : IWebCommand
{
    private readonly ILogService _logService;

    public string Action => "getLogs";
    public bool RequiresAdmin => true;

    public GetLogsCommand(ILogService logService)
    {
        _logService = logService;
    }

    public async Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        LogCategory? category = null;
        if (payload.TryGetProperty("category", out var cat) && Enum.TryParse<LogCategory>(cat.GetString(), true, out var parsedCategory))
        {
            category = parsedCategory;
        }

        int limit = payload.TryGetProperty("limit", out var l) ? l.GetInt32() : 100;
        int skip = payload.TryGetProperty("skip", out var s) ? s.GetInt32() : 0;

        return await _logService.GetLogsAsync(category, limit: limit, skip: skip, cancellationToken: cancellationToken);
    }
}

public class RequestMaintenanceExitCommand : IWebCommand
{
    private readonly ILockdownProvider _lockdownProvider;
    private readonly ILogService _logService;

    public string Action => "requestMaintenanceExit";
    public bool RequiresAdmin => true;

    public RequestMaintenanceExitCommand(ILockdownProvider lockdownProvider, ILogService logService)
    {
        _lockdownProvider = lockdownProvider;
        _logService = logService;
    }

    public async Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        var reason = MaintenanceExitReason.AdminRequested;
        if (payload.TryGetProperty("reason", out var r) && Enum.TryParse<MaintenanceExitReason>(r.GetString(), true, out var parsedReason))
        {
            reason = parsedReason;
        }

        await _logService.RecordAdminSessionAsync("MaintenanceExitRequested", $"יציאה לתחזוקת Windows: {reason}", cancellationToken);

        // זוהי הפעולה היחידה שסוגרת את הנעילה בכוונה (סעיף 3.4 בארכיטקטורה)
        _ = Task.Run(async () =>
        {
            await Task.Delay(200); // אפשור שליחת המענה ל-JS לפני סגירת התהליך
            await _lockdownProvider.ExitToMaintenanceAsync(reason);
        });

        return new { success = true, exiting = true };
    }
}

public class GetSystemInfoCommand : IWebCommand
{
    private readonly bool _isDevMode;
    private readonly AdminExitGate? _adminExitGate;
    private readonly IAdminPasswordService? _adminPasswordService;

    public string Action => "getSystemInfo";
    public bool RequiresAdmin => false;

    public GetSystemInfoCommand(
        bool isDevMode = false,
        AdminExitGate? adminExitGate = null,
        IAdminPasswordService? adminPasswordService = null)
    {
        _isDevMode = isDevMode;
        _adminExitGate = adminExitGate;
        _adminPasswordService = adminPasswordService;
    }

    public async Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        string osVersion = GetFriendlyOsVersion();
        string adminRole = LoginAdminCommand.ToRoleString(_adminExitGate?.CurrentRole ?? AdminRole.None);
        bool hasPriEtzChaimPassword = _adminPasswordService != null
            && await _adminPasswordService.HasPriEtzChaimPasswordAsync(cancellationToken);

        return new
        {
            machineName = Environment.MachineName,
            osVersion,
            appVersion = "3.0.0",
            isDevMode = _isDevMode,
            adminRole,
            hasPriEtzChaimPassword
        };
    }

    public static string GetFriendlyOsVersion()
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
                if (key != null)
                {
                    var prodName = key.GetValue("ProductName") as string;
                    var buildStr = key.GetValue("CurrentBuild") as string ?? key.GetValue("CurrentBuildNumber") as string;

                    if (int.TryParse(buildStr, out int build))
                    {
                        if (build >= 22000 && !string.IsNullOrEmpty(prodName) && prodName.Contains("Windows 10"))
                        {
                            prodName = prodName.Replace("Windows 10", "Windows 11");
                        }
                    }

                    if (!string.IsNullOrWhiteSpace(prodName))
                    {
                        return prodName;
                    }
                }
            }
        }
        catch
        {
            // fallback
        }

        if (OperatingSystem.IsWindows())
        {
            var v = Environment.OSVersion.Version;
            if (v.Major >= 10)
            {
                return v.Build >= 22000 ? "Windows 11 Pro" : "Windows 10 Pro";
            }
        }

        return System.Runtime.InteropServices.RuntimeInformation.OSDescription;
    }
}

public class OpenEmergencyExitCommand : IWebCommand
{
    public string Action => "openEmergencyExit";
    public bool RequiresAdmin => false;
    private readonly Action _openDialog;

    public OpenEmergencyExitCommand(Action openDialog)
    {
        _openDialog = openDialog ?? throw new ArgumentNullException(nameof(openDialog));
    }

    public Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        _openDialog();
        return Task.FromResult<object?>(new { success = true });
    }
}

