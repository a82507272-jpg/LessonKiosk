namespace LessonKiosk.Core.Models;

/// <summary>
/// מייצג כונן USB המחובר לעמדה (במודל נתוני הליבה).
/// מספק מידע על אות הכונן, שטח כולל, שטח פנוי ושטח פנוי מחושב (בניכוי עבודות העתקה פעילות).
/// </summary>
public class DriveInfo
{
    /// <summary>
    /// אות הכונן או נתיב השורש של הכונן (לדוגמה: "E:\\").
    /// </summary>
    public string DriveLetter { get; set; } = string.Empty;

    /// <summary>
    /// תווית הכרך של הכונן (לדוגמה: "DISK_ON_KEY" או "כונן USB").
    /// </summary>
    public string VolumeLabel { get; set; } = string.Empty;

    /// <summary>
    /// נפח הכונן הכולל בבתים.
    /// </summary>
    public long TotalSizeBytes { get; set; }

    /// <summary>
    /// שטח פנוי פיזי בדיסק לפי מערכת ההפעלה (בבתים).
    /// </summary>
    public long TotalFreeSpaceBytes { get; set; }

    /// <summary>
    /// שטח פנוי זמין בפועל (בבתים) – מחושב ע"י FreeSpaceCalculator
    /// בהפחתת שטח שמור (ledger) לעבודות העתקה פעילות/ממתינות על אותו כונן.
    /// </summary>
    public long AvailableFreeSpaceBytes { get; set; }

    /// <summary>
    /// מערכת הקבצים של הכונן (לדוגמה: "FAT32", "NTFS", "exFAT").
    /// </summary>
    public string DriveFormat { get; set; } = string.Empty;

    /// <summary>
    /// האם הכונן מוכן לפעולות קריאה/כתיבה.
    /// </summary>
    public bool IsReady { get; set; } = true;

    /// <summary>
    /// שם תצוגה ידידותי למשתמש עבור ממשק ה-UI (לדוגמה: "KINGSTON (E:) - 14.5 GB פנוי").
    /// </summary>
    public string DisplayName
    {
        get
        {
            string label = string.IsNullOrWhiteSpace(VolumeLabel) ? "כונן USB" : VolumeLabel;
            if (TotalSizeBytes > 0)
            {
                return $"{label} ({DriveLetter.TrimEnd('\\')}) - {FormattedAvailableSpace} פנוי מתוך {FormattedTotalSize}";
            }
            return $"{label} ({DriveLetter.TrimEnd('\\')}) - {FormattedAvailableSpace} פנוי";
        }
    }

    /// <summary>
    /// שטח פנוי זמין מפורמט לקריאה (לדוגמה: "14.5 GB").
    /// </summary>
    public string FormattedAvailableSpace => FormatBytes(AvailableFreeSpaceBytes > 0 ? AvailableFreeSpaceBytes : TotalFreeSpaceBytes);

    /// <summary>
    /// שטח כולל מפורמט לקריאה (לדוגמה: "32.0 GB").
    /// </summary>
    public string FormattedTotalSize => FormatBytes(TotalSizeBytes);

    private static string FormatBytes(long bytes)
    {
        string[] suffixes = ["B", "KB", "MB", "GB", "TB"];
        int counter = 0;
        decimal number = bytes;
        while (Math.Round(number / 1024) >= 1 && counter < suffixes.Length - 1)
        {
            number /= 1024;
            counter++;
        }
        return $"{number:n1} {suffixes[counter]}";
    }
}

/// <summary>
/// כינוי ייעודי לכונן USB למניעת התנגשות שמות עם System.IO.DriveInfo בקוד שמשתמש ב-System.IO.
/// </summary>
public class UsbDriveInfo : DriveInfo
{
}
