using LessonKiosk.Core.Models;

namespace LessonKiosk.Core.Services;

/// <summary>
/// שירות ניטור וזיהוי כונני USB מחוברים (Plug & Play).
/// מזהה הודעות WM_DEVICECHANGE ממערכת ההפעלה, מעדכן את רשימת הכוננים הפעילים,
/// ומפרסם אירועים לממשק המשתמש ולשירותי המערכת.
/// </summary>
public interface IUsbWatcherService : IDisposable
{
    /// <summary>
    /// אירוע חיבור כונן USB חדש לעמדה.
    /// </summary>
    event EventHandler<UsbDriveInfo>? DriveConnected;

    /// <summary>
    /// אירוע ניתוק כונן USB מהעמדה.
    /// </summary>
    event EventHandler<string>? DriveDisconnected;

    /// <summary>
    /// אירוע שינוי ברשימת הכוננים המחוברים (חיבור, ניתוק, או שינוי שטח זמין).
    /// </summary>
    event EventHandler<IReadOnlyList<UsbDriveInfo>>? DrivesChanged;

    /// <summary>
    /// האם לכלול כוננים פנימיים וקשיחים בסריקת הכוננים (מיועד לבדיקות במצב פיתוח בלבד).
    /// </summary>
    bool IncludeInternalDrives { get; set; }

    /// <summary>
    /// רשימת אותיות הכוננים המוחרגות מסריקת USB (כונני גיבוי ייעודיים).
    /// </summary>
    IReadOnlyCollection<string> ExcludedDrives { get; }

    /// <summary>
    /// מחזיר את רשימת כל כונני ה-USB הנגישים והמוכנים כרגע.
    /// </summary>
    IReadOnlyList<UsbDriveInfo> GetConnectedDrives();

    /// <summary>
    /// מחזיר מידע על כונן לפי אות הכונן שלו.
    /// </summary>
    UsbDriveInfo? GetDrive(string driveLetter);

    /// <summary>
    /// מרענן באופן ידני את רשימת הכוננים הפעילים ומפרסם אירוע עדכון.
    /// </summary>
    void RefreshDrives();

    /// <summary>
    /// מעבד הודעת WM_DEVICECHANGE מחלון ה-WPF (HwndSource).
    /// </summary>
    /// <param name="msg">קוד הודעת ה-Windows (0x0219 = WM_DEVICECHANGE)</param>
    /// <param name="wParam">פרמטר האירוע (DBT_DEVICEARRIVAL, DBT_DEVICEREMOVECOMPLETE וכו')</param>
    /// <param name="lParam">מצביע למבנה DEV_BROADCAST_HDR</param>
    void HandleDeviceChangeMessage(int msg, nint wParam, nint lParam);
}
