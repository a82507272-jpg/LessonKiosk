using LessonKiosk.Core.Models;

namespace LessonKiosk.Core.Services;

/// <summary>
/// שירות ניהול הגדרות תצורה ועיצוב (קריאה וכתיבה של קובצי JSON מקומיים).
/// </summary>
public interface IConfigService
{
    /// <summary>
    /// הנתיב לקובץ התצורה בדיסק.
    /// </summary>
    string ConfigFilePath { get; }

    /// <summary>
    /// מחזיר את הגדרות העיצוב והטקסטים הנוכחיות.
    /// </summary>
    Task<AppDesignConfig> GetConfigAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// מעדכן את הגדרות העיצוב והטקסטים ושומר אותן בדיסק.
    /// </summary>
    Task UpdateConfigAsync(AppDesignConfig config, CancellationToken cancellationToken = default);

    /// <summary>
    /// בודק האם הסרת רעשים אוטומטית מופעלת עבור תיקייה ספציפית לפי ההגדרות.
    /// </summary>
    Task<bool> IsNoiseReductionEnabledForFolderAsync(string folderPath, CancellationToken cancellationToken = default);

    /// <summary>
    /// מנקה את ה-Cache בזיכרון ומכריח קריאה מחודשת מהקובץ בדיסק בקריאה הבאה.
    /// </summary>
    void InvalidateCache();
}
