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

    /// <summary>
    /// מחזיר את מזהה המכונה (מחושב פעם אחת ומאוחסן במטמון).
    /// </summary>
    public string GetMachineId()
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
                "SELECT MACAddress FROM Win32_NetworkAdapter " +
                "WHERE PhysicalAdapter=True AND NetEnabled=True");

            foreach (ManagementObject obj in searcher.Get())
            {
                string? mac = obj["MACAddress"]?.ToString();
                if (!string.IsNullOrWhiteSpace(mac))
                    return mac.Replace(":", "").ToUpperInvariant();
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

            foreach (ManagementObject obj in searcher.Get())
            {
                string? serial = obj["VolumeSerialNumber"]?.ToString();
                if (!string.IsNullOrWhiteSpace(serial))
                    return serial.ToUpperInvariant();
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

            foreach (ManagementObject obj in searcher.Get())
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
        catch { /* fallback */ }

        return "NOUUID";
    }
}
