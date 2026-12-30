using System.Management;
using System.Security.Cryptography;
using System.Text;

namespace LessonKiosk.Core.Services;

/// <summary>
/// מייצר מזהה מכונה ייחודי מבוסס-חומרה (MAC + DiskSerial + BIOS UUID).
/// המזהה הוא SHA256 של שרשור שלושת הערכים, ונועד לזיהוי המחשב הספציפי.
/// </summary>
public class MachineIdService
{
    private string? _cachedId;

    public MachineIdService(string? fixedMachineId = null)
    {
        _cachedId = fixedMachineId;
    }

    /// <summary>
    /// מחזיר את מזהה המכונה (מחושב פעם אחת ומאוחסן במטמון).
    /// </summary>
    public virtual string GetMachineId()
    {
        return _cachedId ??= ComputeMachineId();
    }

    private static string ComputeMachineId()
    {
        string mac        = GetPrimaryMacAddress();
        string diskSerial = GetDiskVolumeSerial();
        string biosUuid   = GetBiosUuid();

        string raw = $"{mac}:{diskSerial}:{biosUuid}";
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(raw));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static string GetPrimaryMacAddress()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT MACAddress FROM Win32_NetworkAdapter WHERE PhysicalAdapter=True");
            using var collection = searcher.Get();

            var macs = new List<string>();
            foreach (ManagementObject obj in collection)
            {
                using (obj)
                {
                    string? mac = obj["MACAddress"]?.ToString();
                    if (!string.IsNullOrWhiteSpace(mac))
                    {
                        macs.Add(mac.Replace(":", "").Replace("-", "").ToUpperInvariant());
                    }
                }
            }

            if (macs.Count > 0)
            {
                macs.Sort(StringComparer.Ordinal);
                return macs[0];
            }
        }
        catch { /* fallback */ }

        return "NOMAC";
    }

    private static string GetDiskVolumeSerial()
    {
        try
        {
            string systemDrive = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";
            string driveLetter = systemDrive.TrimEnd('\\');

            using var searcher = new ManagementObjectSearcher(
                $"SELECT VolumeSerialNumber FROM Win32_LogicalDisk WHERE DeviceID='{driveLetter}'");
            using var collection = searcher.Get();

            foreach (ManagementObject obj in collection)
            {
                using (obj)
                {
                    string? serial = obj["VolumeSerialNumber"]?.ToString();
                    if (!string.IsNullOrWhiteSpace(serial))
                        return serial.ToUpperInvariant();
                }
            }
        }
        catch { /* fallback */ }

        return "NODISK";
    }

    private static string GetBiosUuid()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT UUID FROM Win32_ComputerSystemProduct");
            using var collection = searcher.Get();

            foreach (ManagementObject obj in collection)
            {
                using (obj)
                {
                    string? uuid = obj["UUID"]?.ToString();
                    if (!string.IsNullOrWhiteSpace(uuid) &&
                        !uuid.Equals("FFFFFFFF-FFFF-FFFF-FFFF-FFFFFFFFFFFF", StringComparison.OrdinalIgnoreCase) &&
                        !uuid.Equals("00000000-0000-0000-0000-000000000000", StringComparison.OrdinalIgnoreCase))
                    {
                        return uuid.ToUpperInvariant();
                    }
                }
            }
        }
        catch { /* fallback */ }

        return "NOUUID";
    }
}
