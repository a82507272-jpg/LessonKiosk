using System.Text.Json;
using LessonKiosk.Core.Services;

namespace LessonKiosk.Presentation.WebBridge.Commands;

public class GetConnectedDrivesCommand : IWebCommand
{
    private readonly IUsbWatcherService _usbWatcher;

    public string Action => "getConnectedDrives";
    public bool RequiresAdmin => false;

    public GetConnectedDrivesCommand(IUsbWatcherService usbWatcher)
    {
        _usbWatcher = usbWatcher;
    }

    public Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        var drives = _usbWatcher.GetConnectedDrives();
        return Task.FromResult<object?>(drives);
    }
}
