using System.IO;
using System.Linq;
using System.Text.Json;
using LessonKiosk.Core.Services;
using LessonKiosk.Enforcement;

namespace LessonKiosk.Presentation.WebBridge.Commands;

public class SubmitRequestCommand : IWebCommand
{
    private readonly IRequestQueueService _queueService;
    private readonly IUsbWatcherService? _usbWatcher;
    private readonly AdminExitGate? _adminExitGate;

    public string Action => "submitRequest";
    public bool RequiresAdmin => false;

    public SubmitRequestCommand(
        IRequestQueueService queueService,
        IUsbWatcherService? usbWatcher = null,
        AdminExitGate? adminExitGate = null)
    {
        _queueService = queueService ?? throw new ArgumentNullException(nameof(queueService));
        _usbWatcher = usbWatcher;
        _adminExitGate = adminExitGate;
    }

    public async Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        string sourceFilePath = payload.GetProperty("sourceFilePath").GetString()!;
        string studentName = payload.GetProperty("studentName").GetString()!;
        string? lessonName = payload.TryGetProperty("lessonName", out var ln) ? ln.GetString() : null;
        string? note = payload.TryGetProperty("note", out var n) ? n.GetString() : null;
        string? requestedTarget = payload.TryGetProperty("requestedTargetFolderPath", out var rt) ? rt.GetString() : null;

        // וידוא שהקובץ מגיע מכונן USB חיצוני מחובר במצב קיוסק (למעט מנהל או מצב פיתוח)
        bool isAdmin = _adminExitGate?.IsInAdminMode == true;
        bool isDev = _usbWatcher?.IncludeInternalDrives == true;

        if (!isAdmin && !isDev && _usbWatcher != null)
        {
            var drives = _usbWatcher.GetConnectedDrives();
            string fullPath = Path.GetFullPath(sourceFilePath);
            bool isOnConnectedDrive = drives.Any(d =>
            {
                if (string.IsNullOrWhiteSpace(d.DriveLetter)) return false;
                string root = Path.GetFullPath(d.DriveLetter).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
                return fullPath.StartsWith(root, StringComparison.OrdinalIgnoreCase);
            });

            if (!isOnConnectedDrive)
            {
                throw new UnauthorizedAccessException("חריגת הרשאה: מותר להגיש שיעור אך ורק מתוך כונן USB חיצוני מחובר.");
            }
        }

        var request = await _queueService.SubmitRequestAsync(sourceFilePath, studentName, note, requestedTarget, lessonName, cancellationToken);
        return request;
    }
}

public class GetPendingRequestsCommand : IWebCommand
{
    private readonly IRequestQueueService _queueService;

    public string Action => "getPendingRequests";
    public bool RequiresAdmin => true;

    public GetPendingRequestsCommand(IRequestQueueService queueService)
    {
        _queueService = queueService;
    }

    public async Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        return await _queueService.GetPendingRequestsAsync(cancellationToken);
    }
}

public class GetAllRequestsCommand : IWebCommand
{
    private readonly IRequestQueueService _queueService;

    public string Action => "getAllRequests";
    public bool RequiresAdmin => true;

    public GetAllRequestsCommand(IRequestQueueService queueService)
    {
        _queueService = queueService;
    }

    public async Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        return await _queueService.GetAllRequestsAsync(cancellationToken);
    }
}

public class ApproveRequestCommand : IWebCommand
{
    private readonly IRequestQueueService _queueService;

    public string Action => "approveRequest";
    public bool RequiresAdmin => true;

    public ApproveRequestCommand(IRequestQueueService queueService)
    {
        _queueService = queueService;
    }

    public async Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        string requestId = payload.GetProperty("requestId").GetString()!;
        string? overrideTarget = payload.TryGetProperty("overrideTargetFolderPath", out var ot) ? ot.GetString() : null;
        string? adminPassword = payload.TryGetProperty("adminPassword", out var pwd) ? pwd.GetString() : null;

        var approved = await _queueService.ApproveRequestAsync(requestId, overrideTarget, adminPassword, cancellationToken);
        return approved;
    }
}

public class RejectRequestCommand : IWebCommand
{
    private readonly IRequestQueueService _queueService;

    public string Action => "rejectRequest";
    public bool RequiresAdmin => true;

    public RejectRequestCommand(IRequestQueueService queueService)
    {
        _queueService = queueService;
    }

    public async Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        string requestId = payload.GetProperty("requestId").GetString()!;
        var rejected = await _queueService.RejectRequestAsync(requestId, cancellationToken);
        return rejected;
    }
}
