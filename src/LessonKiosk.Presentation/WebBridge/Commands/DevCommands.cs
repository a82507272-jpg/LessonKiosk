using System.Text.Json;
using LessonKiosk.Core.Services;

namespace LessonKiosk.Presentation.WebBridge.Commands;

/// <summary>
/// פקודת מעבר מצב פיתוח (Dev Mode) להכללת כוננים פנימיים וקשיחים בסריקת ה-USB לצורכי בדיקות.
/// פעילה אך ורק כאשר המערכת מופעלת במצב dev.
/// </summary>
public class DevToggleInternalDrivesCommand : IWebCommand
{
    private readonly IUsbWatcherService _usbWatcher;
    private readonly bool _isDevMode;

    public string Action => "devToggleInternalDrives";
    public bool RequiresAdmin => false;

    public DevToggleInternalDrivesCommand(IUsbWatcherService usbWatcher, bool isDevMode = false)
    {
        _usbWatcher = usbWatcher;
        _isDevMode = isDevMode;
    }

    public Task<object?> ExecuteAsync(JsonElement payload, CancellationToken cancellationToken = default)
    {
        if (!_isDevMode)
        {
            return Task.FromResult<object?>(new
            {
                success = false,
                message = "קיצור זה ופקודה זו פעילים במצב פיתוח (dev) בלבד."
            });
        }

        _usbWatcher.IncludeInternalDrives = !_usbWatcher.IncludeInternalDrives;
        return Task.FromResult<object?>(new
        {
            success = true,
            enabled = _usbWatcher.IncludeInternalDrives,
            drives = _usbWatcher.GetConnectedDrives()
        });
    }
}
