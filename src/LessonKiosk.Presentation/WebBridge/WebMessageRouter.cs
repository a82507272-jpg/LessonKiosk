using System.Text.Json;
using System.Text.Json.Serialization;
using LessonKiosk.Core.Exceptions;
using LessonKiosk.Core.Models;
using LessonKiosk.Core.Services;
using LessonKiosk.Enforcement;

namespace LessonKiosk.Presentation.WebBridge;

/// <summary>
/// שער יחיד לכל תקשורת JS ↔ C#.
/// מפענח הודעות שנשלחות מ-WebView2, בודק הרשאות (Kiosk מול Admin),
/// מנתב למחלקת ה-Command המתאימה ומחזיר מענה JSON מובנה.
/// </summary>
public class WebMessageRouter
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly Dictionary<string, IWebCommand> _commands = new(StringComparer.OrdinalIgnoreCase);
    private readonly AdminExitGate _adminExitGate;
    private readonly ILogService? _logService;

    public WebMessageRouter(
        IEnumerable<IWebCommand> commands,
        AdminExitGate adminExitGate,
        ILogService? logService = null)
    {
        _adminExitGate = adminExitGate ?? throw new ArgumentNullException(nameof(adminExitGate));
        _logService = logService;

        foreach (var cmd in commands)
        {
            _commands[cmd.Action] = cmd;
        }
    }

    /// <summary>
    /// מנתב ומעבד הודעה גולמית שהתקבלה מ-window.chrome.webview.postMessage.
    /// </summary>
    public async Task<string> RouteMessageAsync(string rawMessageJson, CancellationToken cancellationToken = default)
    {
        try
        {
            using var doc = JsonDocument.Parse(rawMessageJson);
            var root = doc.RootElement;

            // אם ההודעה התקבלה כמחרוזת JSON כפולה (למשל מ-JSON.stringify ב-JS)
            if (root.ValueKind == JsonValueKind.String)
            {
                string innerJson = root.GetString() ?? string.Empty;
                if (!string.IsNullOrWhiteSpace(innerJson))
                {
                    using var innerDoc = JsonDocument.Parse(innerJson);
                    return await RouteElementAsync(innerDoc.RootElement, cancellationToken);
                }
            }

            return await RouteElementAsync(root, cancellationToken);
        }
        catch (UnauthorizedFolderAccessException ex)
        {
            _ = _logService?.WriteLogAsync(new LogEntry
            {
                Category = LogCategory.Security,
                Severity = LogSeverity.Warning,
                Action = "UnauthorizedFolderAccess",
                Message = $"חריגת אבטחה בגישה לתיקייה: {ex.Message}",
                Details = new Dictionary<string, string>
                {
                    ["error"] = ex.ToString()
                }
            });
            return SerializeResponse(string.Empty, string.Empty, false, null, ex.Message, "UnauthorizedFolderAccess");
        }
        catch (Exception ex)
        {
            _ = _logService?.WriteLogAsync(new LogEntry
            {
                Category = LogCategory.System,
                Severity = LogSeverity.Error,
                Action = "WebMessageRouterError",
                Message = $"שגיאה בעיבוד הודעת WebMessage: {ex.Message}",
                Details = new Dictionary<string, string>
                {
                    ["rawMessage"] = rawMessageJson.Length > 200 ? rawMessageJson[..200] + "..." : rawMessageJson,
                    ["error"] = ex.ToString()
                }
            });
            return SerializeResponse(string.Empty, string.Empty, false, null, ex.Message, ex.GetType().Name);
        }
    }

    private async Task<string> RouteElementAsync(JsonElement root, CancellationToken cancellationToken)
    {
        string messageId = string.Empty;
        string action = string.Empty;

        if (root.ValueKind != JsonValueKind.Object)
        {
            return SerializeResponse(messageId, action, false, null, "מבנה הודעה שגוי (אינו אובייקט JSON).", "BadRequest");
        }

        if (root.TryGetProperty("id", out var idProp))
        {
            messageId = idProp.GetString() ?? string.Empty;
        }

        if (root.TryGetProperty("action", out var actionProp))
        {
            action = actionProp.GetString() ?? string.Empty;
        }

        if (string.IsNullOrWhiteSpace(action))
        {
            return SerializeResponse(messageId, action, false, null, "שדה 'action' חסר בהודעה.", "BadRequest");
        }

        if (!_commands.TryGetValue(action, out var command))
        {
            return SerializeResponse(messageId, action, false, null, $"פקודה לא מוכרת: '{action}'.", "CommandNotFound");
        }

        // בדיקת הרשאת תפקיד ברמת ה-Router (FullAdmin / PriEtzChaim / None)
        if (_adminExitGate.CurrentRole < command.RequiredRole)
        {
            _ = _logService?.WriteLogAsync(new LogEntry
            {
                Category = LogCategory.Security,
                Severity = LogSeverity.Warning,
                Action = "AdminPermissionDenied",
                Message = $"נחסמה פקודת '{action}' (נדרש תפקיד {command.RequiredRole}, בפועל {_adminExitGate.CurrentRole})",
                Details = new Dictionary<string, string>
                {
                    ["action"] = action,
                    ["requiredRole"] = command.RequiredRole.ToString(),
                    ["currentRole"] = _adminExitGate.CurrentRole.ToString(),
                    ["messageId"] = messageId
                }
            });

            return SerializeResponse(
                messageId,
                action,
                false,
                null,
                "פעולה זו דורשת הרשאת מנהל ונחסמה במצב הנוכחי.",
                "AdminPermissionDenied");
        }

        JsonElement payload = default;
        if (root.TryGetProperty("payload", out var payloadProp))
        {
            payload = payloadProp.Clone();
        }

        try
        {
            // הרצת הפקודה
            object? result = await command.ExecuteAsync(payload, cancellationToken);
            return SerializeResponse(messageId, action, true, result, null, null);
        }
        catch (UnauthorizedFolderAccessException ex)
        {
            _ = _logService?.WriteLogAsync(new LogEntry
            {
                Category = LogCategory.Security,
                Severity = LogSeverity.Warning,
                Action = "UnauthorizedFolderAccess",
                Message = $"ניסיון גישה לא מורשית לתיקייה בפקודת {action}: {ex.Message}",
                Details = new Dictionary<string, string>
                {
                    ["action"] = action,
                    ["messageId"] = messageId,
                    ["error"] = ex.ToString()
                }
            });
            return SerializeResponse(messageId, action, false, null, ex.Message, "UnauthorizedFolderAccess");
        }
        catch (Exception ex)
        {
            _ = _logService?.WriteLogAsync(new LogEntry
            {
                Category = LogCategory.System,
                Severity = LogSeverity.Error,
                Action = "WebCommandError",
                Message = $"שגיאה בביצוע פקודת {action}: {ex.Message}",
                Details = new Dictionary<string, string>
                {
                    ["action"] = action,
                    ["messageId"] = messageId,
                    ["error"] = ex.ToString()
                }
            });
            return SerializeResponse(messageId, action, false, null, ex.Message, ex.GetType().Name);
        }
    }

    private static string SerializeResponse(
        string id,
        string action,
        bool success,
        object? data,
        string? error,
        string? errorType)
    {
        var response = new
        {
            id,
            action,
            success,
            data,
            error,
            errorType
        };

        return JsonSerializer.Serialize(response, JsonOptions);
    }
}
