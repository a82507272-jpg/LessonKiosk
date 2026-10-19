using System.Collections.Concurrent;

namespace LessonKiosk.Core.Services;

/// <summary>
/// מימוש מחשב שטח פנוי וספר החזקות (Ledger).
/// מנהל מעקב חוט-בטוח (Thread-Safe) אחר שטח שהובטח לעבודות העתקה שטרם הסתיימו.
/// </summary>
public class FreeSpaceCalculator : IFreeSpaceCalculator
{
    private readonly Func<string, long> _physicalSpaceProvider;
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, long>> _ledgers = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _syncLock = new();

    /// <summary>
    /// בנאי ראשי.
    /// </summary>
    /// <param name="physicalSpaceProvider">ספק שטח פנוי פיזי (אופציונלי, ברירת מחדל משתמשת ב-System.IO.DriveInfo)</param>
    public FreeSpaceCalculator(Func<string, long>? physicalSpaceProvider = null)
    {
        _physicalSpaceProvider = physicalSpaceProvider ?? DefaultPhysicalSpaceProvider;
    }

    /// <inheritdoc />
    public long GetPhysicalFreeSpaceBytes(string driveRootPath)
    {
        string root = NormalizeDrivePath(driveRootPath);
        return _physicalSpaceProvider(root);
    }

    /// <inheritdoc />
    public long GetAvailableFreeSpaceBytes(string driveRootPath)
    {
        string root = NormalizeDrivePath(driveRootPath);
        lock (_syncLock)
        {
            return GetAvailableFreeSpaceBytesNoLock(root);
        }
    }

    private long GetAvailableFreeSpaceBytesNoLock(string normalizedRoot)
    {
        long physical = GetPhysicalFreeSpaceBytes(normalizedRoot);
        long reserved = GetReservedBytes(normalizedRoot);
        return Math.Max(0, physical - reserved);
    }

    /// <inheritdoc />
    public long GetReservedBytes(string driveRootPath)
    {
        string root = NormalizeDrivePath(driveRootPath);
        if (_ledgers.TryGetValue(root, out var jobLedger))
        {
            return jobLedger.Values.Sum();
        }
        return 0;
    }

    /// <inheritdoc />
    public bool HasEnoughSpace(string driveRootPath, long requiredBytes)
    {
        return GetAvailableFreeSpaceBytes(driveRootPath) >= requiredBytes;
    }

    /// <inheritdoc />
    public bool TryReserveSpace(string driveRootPath, string jobId, long bytesToReserve)
    {
        if (bytesToReserve <= 0)
            return true;

        string root = NormalizeDrivePath(driveRootPath);

        lock (_syncLock)
        {
            long available = GetAvailableFreeSpaceBytesNoLock(root);
            if (available < bytesToReserve)
            {
                return false;
            }

            var jobLedger = _ledgers.GetOrAdd(root, _ => new ConcurrentDictionary<string, long>(StringComparer.OrdinalIgnoreCase));
            jobLedger.AddOrUpdate(jobId, bytesToReserve, (_, current) => current + bytesToReserve);
            return true;
        }
    }

    /// <inheritdoc />
    public void UpdateReservedSpace(string driveRootPath, string jobId, long remainingBytesToReserve)
    {
        string root = NormalizeDrivePath(driveRootPath);

        lock (_syncLock)
        {
            if (_ledgers.TryGetValue(root, out var jobLedger))
            {
                if (remainingBytesToReserve <= 0)
                {
                    jobLedger.TryRemove(jobId, out _);
                }
                else
                {
                    jobLedger[jobId] = remainingBytesToReserve;
                }
            }
        }
    }

    /// <inheritdoc />
    public void ReleaseSpace(string driveRootPath, string jobId)
    {
        string root = NormalizeDrivePath(driveRootPath);

        lock (_syncLock)
        {
            if (_ledgers.TryGetValue(root, out var jobLedger))
            {
                jobLedger.TryRemove(jobId, out _);
            }
        }
    }

    private static string NormalizeDrivePath(string drivePath)
    {
        if (string.IsNullOrWhiteSpace(drivePath))
            return string.Empty;

        string? root = Path.GetPathRoot(drivePath);
        if (string.IsNullOrEmpty(root))
            root = drivePath;

        return root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).ToUpperInvariant();
    }

    private static long DefaultPhysicalSpaceProvider(string driveRootPath)
    {
        try
        {
            string pathWithSlash = driveRootPath.EndsWith('\\') ? driveRootPath : driveRootPath + "\\";
            var drive = new System.IO.DriveInfo(pathWithSlash);
            return drive.AvailableFreeSpace;
        }
        catch
        {
            return 0;
        }
    }
}
