using System.Runtime.InteropServices;
using LessonKiosk.Core.Models;

namespace LessonKiosk.Core.Services;

/// <summary>
/// מימוש שירות ניטור כונני USB.
/// מאזין לאירועי מערכת ההפעלה, מעדכן את מצב הכוננים ומשלב את ה-Ledger של FreeSpaceCalculator.
/// </summary>
public class UsbWatcherService : IUsbWatcherService
{
    public const int WM_DEVICECHANGE = 0x0219;
    public const int DBT_DEVICEARRIVAL = 0x8000;
    public const int DBT_DEVICEREMOVECOMPLETE = 0x8004;

    private readonly IFreeSpaceCalculator _freeSpaceCalculator;
    private readonly Func<IEnumerable<System.IO.DriveInfo>> _driveInfoProvider;
    private readonly ILogService? _logService;
    private readonly object _lock = new();
    private readonly Timer _pollingTimer;
    private int _isRefreshing;

    private readonly HashSet<string> _excludedDrives = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _lastScanErrors = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, UsbDriveInfo> _activeDrives = new(StringComparer.OrdinalIgnoreCase);
    private bool _includeInternalDrives;

    public event EventHandler<UsbDriveInfo>? DriveConnected;
    public event EventHandler<string>? DriveDisconnected;
    public event EventHandler<IReadOnlyList<UsbDriveInfo>>? DrivesChanged;

    /// <inheritdoc />
    public IReadOnlyCollection<string> ExcludedDrives => _excludedDrives;

    /// <inheritdoc />
    public bool IncludeInternalDrives
    {
        get
        {
            lock (_lock)
            {
                return _includeInternalDrives;
            }
        }
        set
        {
            lock (_lock)
            {
                if (_includeInternalDrives == value)
                    return;
                _includeInternalDrives = value;
            }
            RefreshDrives();
        }
    }

    public UsbWatcherService(
        IFreeSpaceCalculator freeSpaceCalculator,
        Func<IEnumerable<System.IO.DriveInfo>>? driveInfoProvider = null,
        ILogService? logService = null,
        IEnumerable<string>? excludedDrives = null)
    {
        _freeSpaceCalculator = freeSpaceCalculator ?? throw new ArgumentNullException(nameof(freeSpaceCalculator));
        _driveInfoProvider = driveInfoProvider ?? (() => System.IO.DriveInfo.GetDrives());
        _logService = logService;

        var drivesToExclude = excludedDrives ?? ["I:\\", "W:\\"];
        foreach (var drive in drivesToExclude)
        {
            if (!string.IsNullOrWhiteSpace(drive))
            {
                _excludedDrives.Add(NormalizeDriveLetter(drive));
            }
        }

        // סריקה ראשונית בעת אתחול
        RefreshDrives();

        // סריקת רקע תקופתית כל 1.5 שניות (גיבוי להודעות מערכת הפעלה שהוחמצו או עוכבו)
        _pollingTimer = new Timer(_ => RefreshDrives(), null, TimeSpan.FromSeconds(1.5), TimeSpan.FromSeconds(1.5));
    }

    /// <inheritdoc />
    public IReadOnlyList<UsbDriveInfo> GetConnectedDrives()
    {
        lock (_lock)
        {
            return _activeDrives.Values.ToList();
        }
    }

    /// <inheritdoc />
    public UsbDriveInfo? GetDrive(string driveLetter)
    {
        if (string.IsNullOrWhiteSpace(driveLetter))
            return null;

        string normalized = NormalizeDriveLetter(driveLetter);

        lock (_lock)
        {
            _activeDrives.TryGetValue(normalized, out var drive);
            return drive;
        }
    }

    // כוננים פנימיים שיש להוציא מהסריקה (כונן מערכת)
    private static readonly HashSet<string> _internalDriveRoots = BuildInternalDriveSet();

    private static HashSet<string> BuildInternalDriveSet()
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        string? systemDrive = Environment.GetEnvironmentVariable("SystemDrive");
        if (!string.IsNullOrEmpty(systemDrive))
        {
            set.Add(systemDrive.TrimEnd('\\', '/').ToUpperInvariant() + "\\");
        }

        return set;
    }

    /// <inheritdoc />
    public void RefreshDrives()
    {
        if (Interlocked.CompareExchange(ref _isRefreshing, 1, 0) != 0)
            return;

        try
        {
            var currentDisks = new Dictionary<string, UsbDriveInfo>(StringComparer.OrdinalIgnoreCase);

        try
        {
            var systemDrives = _driveInfoProvider();
            var encounteredDrives = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var d in systemDrives)
            {
                string driveLetter = string.Empty;
                try
                {
                    driveLetter = NormalizeDriveLetter(d?.Name ?? string.Empty);
                    if (!string.IsNullOrEmpty(driveLetter))
                    {
                        encounteredDrives.Add(driveLetter);
                    }

                    if (d == null || !IsCandidateUsbDrive(d, driveLetter))
                        continue;

                    long physicalFree = d.AvailableFreeSpace;
                    long availableCalculated = _freeSpaceCalculator.GetAvailableFreeSpaceBytes(driveLetter);

                    string label = string.IsNullOrWhiteSpace(d.VolumeLabel)
                        ? (d.DriveType == DriveType.Fixed ? "כונן פנימי" : "כונן USB")
                        : d.VolumeLabel;

                    if (IncludeInternalDrives && (d.DriveType == DriveType.Fixed || _internalDriveRoots.Contains(driveLetter)))
                    {
                        label = $"{label} [פנימי/בדיקה]";
                    }

                    var usbDrive = new UsbDriveInfo
                    {
                        DriveLetter = driveLetter,
                        VolumeLabel = label,
                        TotalSizeBytes = d.TotalSize,
                        TotalFreeSpaceBytes = physicalFree,
                        AvailableFreeSpaceBytes = availableCalculated,
                        DriveFormat = d.DriveFormat,
                        IsReady = d.IsReady
                    };

                    currentDisks[driveLetter] = usbDrive;

                    // התאוששות משגיאה קודמת — איפוס מעקב השגיאות לכונן זה
                    lock (_lock)
                    {
                        _lastScanErrors.Remove(driveLetter);
                    }
                }
                catch (Exception ex)
                {
                    // כוננים שאינם מוכנים זמנית או נכשלו בקריאה - רישום רק בשינוי מצב/הודעת שגיאה (Throttling)
                    bool shouldLog = false;
                    lock (_lock)
                    {
                        if (!_lastScanErrors.TryGetValue(driveLetter, out var prevError) || prevError != ex.Message)
                        {
                            _lastScanErrors[driveLetter] = ex.Message;
                            shouldLog = true;
                        }
                    }

                    if (shouldLog)
                    {
                        _ = _logService?.WriteLogAsync(new LogEntry
                        {
                            Category = LogCategory.System,
                            Severity = LogSeverity.Warning,
                            Action = "UsbDriveScanWarning",
                            Message = $"התרעת קריאת כונן {driveLetter}: {ex.Message}",
                            Details = new Dictionary<string, string>
                            {
                                ["driveLetter"] = driveLetter,
                                ["driveName"] = d?.Name ?? string.Empty,
                                ["error"] = ex.Message
                            }
                        });
                    }
                }
            }

            // ניקוי כוננים שהוסרו לחלוטין ממעקב השגיאות
            lock (_lock)
            {
                var obsoleteErrors = _lastScanErrors.Keys.Where(k => !encounteredDrives.Contains(k)).ToList();
                foreach (var k in obsoleteErrors)
                {
                    _lastScanErrors.Remove(k);
                }
            }
        }
        catch
        {
            // התעלמות
        }

        List<UsbDriveInfo> connected = [];
        List<string> disconnected = [];
        List<UsbDriveInfo> currentDrivesSnapshot;
        bool changed;

        lock (_lock)
        {
            // בדיקת כוננים שנותקו
            foreach (var oldLetter in _activeDrives.Keys)
            {
                if (!currentDisks.ContainsKey(oldLetter))
                {
                    disconnected.Add(oldLetter);
                }
            }

            // בדיקת כוננים חדשים שחוברו
            foreach (var (letter, drive) in currentDisks)
            {
                if (!_activeDrives.ContainsKey(letter))
                {
                    connected.Add(drive);
                }
            }

            // בדיקת שינוי בנפח הפנוי של כוננים קיימים
            bool spaceChanged = false;
            foreach (var (letter, drive) in currentDisks)
            {
                if (_activeDrives.TryGetValue(letter, out var existing))
                {
                    if (Math.Abs(existing.AvailableFreeSpaceBytes - drive.AvailableFreeSpaceBytes) > 512 * 1024)
                    {
                        spaceChanged = true;
                    }
                }
            }

            changed = connected.Count > 0 || disconnected.Count > 0 || spaceChanged;
            _activeDrives = currentDisks;
            currentDrivesSnapshot = _activeDrives.Values.ToList();
        }

        // הפעלת האירועים מחוץ לנעילה למניעת Deadlock מול מתודות קריאה
        if (changed)
        {
            foreach (var dc in disconnected)
            {
                DriveDisconnected?.Invoke(this, dc);
                _ = _logService?.WriteLogAsync(new LogEntry
                {
                    Category = LogCategory.System,
                    Severity = LogSeverity.Info,
                    Action = "UsbDriveDisconnected",
                    Message = $"נותק כונן {dc}",
                    Details = new Dictionary<string, string>
                    {
                        ["driveLetter"] = dc
                    }
                });
            }

            foreach (var conn in connected)
            {
                DriveConnected?.Invoke(this, conn);
                _ = _logService?.WriteLogAsync(new LogEntry
                {
                    Category = LogCategory.System,
                    Severity = LogSeverity.Info,
                    Action = "UsbDriveConnected",
                    Message = $"חובר כונן {conn.DriveLetter} ({conn.VolumeLabel}) - שטח פנוי: {conn.AvailableFreeSpaceBytes:N0} בתים מתוך {conn.TotalSizeBytes:N0} בתים",
                    Details = new Dictionary<string, string>
                    {
                        ["driveLetter"] = conn.DriveLetter,
                        ["volumeLabel"] = conn.VolumeLabel,
                        ["format"] = conn.DriveFormat,
                        ["totalBytes"] = conn.TotalSizeBytes.ToString(),
                        ["availableFreeBytes"] = conn.AvailableFreeSpaceBytes.ToString()
                    }
                });
            }

            DrivesChanged?.Invoke(this, currentDrivesSnapshot);
        }
        }
        finally
        {
            _isRefreshing = 0;
        }
    }

    /// <inheritdoc />
    public void HandleDeviceChangeMessage(int msg, nint wParam, nint lParam)
    {
        if (msg == WM_DEVICECHANGE)
        {
            int eventType = (int)wParam;
            if (eventType is DBT_DEVICEARRIVAL or DBT_DEVICEREMOVECOMPLETE)
            {
                string signalName = eventType == DBT_DEVICEARRIVAL ? "DBT_DEVICEARRIVAL" : "DBT_DEVICEREMOVECOMPLETE";
                _ = _logService?.WriteLogAsync(new LogEntry
                {
                    Category = LogCategory.System,
                    Severity = LogSeverity.Info,
                    Action = "UsbSignalReceived",
                    Message = $"התקבל אות מערכת הפעלה עבור התקן USB: {signalName}",
                    Details = new Dictionary<string, string>
                    {
                        ["signal"] = signalName,
                        ["wParam"] = wParam.ToString()
                    }
                });

                // רענון מיידי
                RefreshDrives();

                // בעת חיבור התקן חדש (DBT_DEVICEARRIVAL), מערכת ההפעלה זקוקה לזמן מה לטעון את ה-Volume
                // נבצע סריקות חוזרות מושהות ברקע (Retry Polling) כדי לקלוט את הכונן ברגע ש-IsReady הופך ל-true
                if (eventType == DBT_DEVICEARRIVAL)
                {
                    _ = Task.Run(async () =>
                    {
                        try
                        {
                            await Task.Delay(500);
                            RefreshDrives();
                            await Task.Delay(1000);
                            RefreshDrives();
                            await Task.Delay(1500);
                            RefreshDrives();
                        }
                        catch
                        {
                            // התעלמות משגיאות במשימת רקע
                        }
                    });
                }
            }
        }
    }

    public void Dispose()
    {
        _pollingTimer.Dispose();
        GC.SuppressFinalize(this);
    }

    private static string NormalizeDriveLetter(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return string.Empty;

        string trimmed = path.Trim();
        if (trimmed.Length == 1 && char.IsLetter(trimmed[0]))
        {
            return char.ToUpperInvariant(trimmed[0]) + ":\\";
        }

        string? root = Path.GetPathRoot(trimmed);
        if (string.IsNullOrEmpty(root))
            root = trimmed;

        return root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).ToUpperInvariant() + "\\";
    }

    private bool IsCandidateUsbDrive(System.IO.DriveInfo d, string driveLetter)
    {
        if (d.DriveType is DriveType.Network or DriveType.CDRom or DriveType.NoRootDirectory or DriveType.Unknown)
            return false;

        // במצב בדיקה/פיתוח: כולל כוננים פנימיים (כונן מערכת ו-Fixed)
        if (IncludeInternalDrives)
            return true;

        if (!d.IsReady)
            return false;

        // סינון כוננים ספציפיים לעמדה (מוחרגים מתצורה)
        if (_excludedDrives.Contains(driveLetter))
            return false;

        // תמיד לסנן את כונן המערכת
        if (_internalDriveRoots.Contains(driveLetter))
            return false;

        // 1. כונני פלאש טיפוסיים מדווחים כ-Removable
        if (d.DriveType == DriveType.Removable)
            return true;

        // 2. כונני USB שמפורמטים ב-GPT או כוננים קשיחים חיצוניים USB מדווחים ע"י Windows כ-Fixed.
        // נבדוק האם האפיק הוא USB (BusType 7) או RemovableMedia
        if (d.DriveType == DriveType.Fixed)
        {
            return CheckStorageBusTypeIsUsb(driveLetter);
        }

        return false;
    }

    private static bool CheckStorageBusTypeIsUsb(string driveLetter)
    {
        try
        {
            string drive = driveLetter.TrimEnd('\\');
            string devicePath = @"\\.\" + drive;

            using var handle = CreateFile(
                devicePath,
                0, // FILE_READ_ATTRIBUTES / No access required
                FILE_SHARE_READ | FILE_SHARE_WRITE,
                IntPtr.Zero,
                OPEN_EXISTING,
                0,
                IntPtr.Zero);

            if (handle.IsInvalid)
                return false;

            var query = new STORAGE_PROPERTY_QUERY
            {
                PropertyId = 0, // StorageDeviceProperty
                QueryType = 0  // PropertyStandardQuery
            };

            uint returned = 0;
            bool success = DeviceIoControl(
                handle,
                IOCTL_STORAGE_QUERY_PROPERTY,
                ref query,
                (uint)Marshal.SizeOf(query),
                out var descriptor,
                (uint)Marshal.SizeOf<STORAGE_DEVICE_DESCRIPTOR>(),
                out returned,
                IntPtr.Zero);

            if (success)
            {
                // BusType 7 = BusTypeUsb
                return descriptor.BusType == 7 || descriptor.RemovableMedia == 1;
            }
        }
        catch
        {
            // התעלמות
        }

        return false;
    }

    private const uint IOCTL_STORAGE_QUERY_PROPERTY = 0x002D1400;
    private const uint FILE_SHARE_READ = 1;
    private const uint FILE_SHARE_WRITE = 2;
    private const uint OPEN_EXISTING = 3;

    [StructLayout(LayoutKind.Sequential)]
    private struct STORAGE_PROPERTY_QUERY
    {
        public uint PropertyId;
        public uint QueryType;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 1)]
        public byte[] AdditionalParameters;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct STORAGE_DEVICE_DESCRIPTOR
    {
        public uint Version;
        public uint Size;
        public byte DeviceType;
        public byte DeviceTypeModifier;
        public byte RemovableMedia;
        public byte CommandQueueing;
        public uint VendorIdOffset;
        public uint ProductIdOffset;
        public uint ProductRevisionOffset;
        public uint SerialNumberOffset;
        public uint BusType; // 7 = BusTypeUsb
        public uint RawPropertiesLength;
    }

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    private static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFile(
        string lpFileName,
        uint dwDesiredAccess,
        uint dwShareMode,
        IntPtr lpSecurityAttributes,
        uint dwCreationDisposition,
        uint dwFlagsAndAttributes,
        IntPtr hTemplateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(
        Microsoft.Win32.SafeHandles.SafeFileHandle hDevice,
        uint dwIoControlCode,
        ref STORAGE_PROPERTY_QUERY lpInBuffer,
        uint nInBufferSize,
        out STORAGE_DEVICE_DESCRIPTOR lpOutBuffer,
        uint nOutBufferSize,
        out uint lpBytesReturned,
        IntPtr lpOverlapped);
}
