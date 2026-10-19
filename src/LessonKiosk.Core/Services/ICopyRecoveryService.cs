namespace LessonKiosk.Core.Services;

/// <summary>
/// שירות התאוששות מתקלות (Fault Recovery) המנקה שאריות קבצים זמניים (.tmp / .partial)
/// שנוצרו בעקבות קריסה, ניתוק פתאומי של USB או הפסקת חשמל.
/// רץ בעליית האפליקציה (Startup) וכן בכל אירוע חיבור USB חדש.
/// </summary>
public interface ICopyRecoveryService
{
    /// <summary>
    /// סורק את כל הכוננים המחוברים בעליית המערכת (Startup), מנקה קבצים ותיקיות .tmp/.partial יתומים,
    /// ורושם לוג במידה ונוקו שאריות מתקלה קודמת (סעיף 9 באפיון הארכיטקטורה).
    /// </summary>
    /// <param name="driveRoots">רשימת כוננים אופציונלית לסריקה (אם null - סורק את כל הכוננים הזמינים במערכת)</param>
    /// <param name="cancellationToken">אסימון ביטול</param>
    /// <returns>סך כל הקבצים/התיקיות הזמניים שנוקו</returns>
    Task<int> RunStartupRecoveryAsync(IEnumerable<string>? driveRoots = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// סורק כונן מסוים ומנקה תיקיות וקבצים זמניים יתומים מתחת לתיקיית .tmp.
    /// </summary>
    /// <param name="driveRootPath">אות/נתיב שורש של הכונן</param>
    /// <param name="cancellationToken">אסימון ביטול</param>
    /// <returns>מספר הקבצים/התיקיות הזמניים שנוקו</returns>
    Task<int> CleanDriveTempFilesAsync(string driveRootPath, CancellationToken cancellationToken = default);

    /// <summary>
    /// מנקה את תיקיית ה-tmp הספציפית של עבודת העתקה מסוימת.
    /// </summary>
    Task CleanJobTempFolderAsync(string driveRootPath, string jobId, CancellationToken cancellationToken = default);
}
