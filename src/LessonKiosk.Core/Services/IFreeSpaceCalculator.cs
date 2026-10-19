namespace LessonKiosk.Core.Services;

/// <summary>
/// מחשב שטח פנוי בכונני יעד ומנהל ספר החזקות (Ledger) לשמירת שטח עתידי
/// עבור עבודות העתקה פעילות או ממתינות, למניעת חריגת מקום בהרצת מספר עבודות במקביל.
/// </summary>
public interface IFreeSpaceCalculator
{
    /// <summary>
    /// מחזיר את סך כל השטח הפנוי הפיזי בכונן לפי מערכת ההפעלה (בבתים).
    /// </summary>
    long GetPhysicalFreeSpaceBytes(string driveRootPath);

    /// <summary>
    /// מחזיר את השטח הפנוי הזמין בפועל להעתקה חדשה (בבתים),
    /// כלומר: שטח פיזי פחות סך כל השטח השמור בספר ההחזקות (Ledger).
    /// </summary>
    long GetAvailableFreeSpaceBytes(string driveRootPath);

    /// <summary>
    /// מחזיר את סך כל השטח השמור כרגע בכונן עבור עבודות פעילות וממתינות (בבתים).
    /// </summary>
    long GetReservedBytes(string driveRootPath);

    /// <summary>
    /// בודק האם יש מספיק מקום פנוי זמין בכונן עבור כמות בתים מבוקשת.
    /// </summary>
    bool HasEnoughSpace(string driveRootPath, long requiredBytes);

    /// <summary>
    /// שומר שטח בספר ההחזקות (Ledger) עבור עבודת העתקה.
    /// מחזיר true אם היה מספיק מקום והשטח נשמר בהצלחה, או false אם אין די מקום.
    /// </summary>
    /// <param name="driveRootPath">אות/נתיב כונן היעד</param>
    /// <param name="jobId">מזהה העבודה</param>
    /// <param name="bytesToReserve">כמות הבתים לשמירה</param>
    bool TryReserveSpace(string driveRootPath, string jobId, long bytesToReserve);

    /// <summary>
    /// מעדכן את כמות השטח השמור עבור עבודה פעילה (למשל כאשר חלק מהקבצים כבר הועתקו פיזית לדיסק).
    /// </summary>
    void UpdateReservedSpace(string driveRootPath, string jobId, long remainingBytesToReserve);

    /// <summary>
    /// משחרר את כל השטח השמור לעבודה בספר ההחזקות (בסיום עבודה, ביטול או כשל).
    /// </summary>
    void ReleaseSpace(string driveRootPath, string jobId);
}
