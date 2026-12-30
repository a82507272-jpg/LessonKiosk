using Microsoft.Win32;

namespace LessonKiosk.Enforcement;

/// <summary>
/// מנגנון אכיפת מדיניות מערכת ברג'יסטרי של Windows (HKCU).
/// משבית מחוות משטח מגע, משיכות מקצוות המסך, ומנהל המשימות,
/// וכולל מנגנון גיבוי ושחזור מלא של הערכים המקוריים ביציאה.
/// </summary>
public class SystemPolicyGuard : IDisposable
{
    private class PolicyEntry
    {
        public string SubKey { get; }
        public string ValueName { get; }
        public object NewValue { get; }
        public RegistryValueKind ValueKind { get; }
        public bool ExistedBefore { get; set; }
        public object? OriginalValue { get; set; }
        public RegistryValueKind OriginalKind { get; set; }

        public PolicyEntry(string subKey, string valueName, object newValue, RegistryValueKind valueKind = RegistryValueKind.DWord)
        {
            SubKey = subKey;
            ValueName = valueName;
            NewValue = newValue;
            ValueKind = valueKind;
        }
    }

    private readonly List<PolicyEntry> _policies = new();
    private readonly string _subKeyPrefix;
    private bool _isApplied;
    private bool _isDisposed;

    public bool IsApplied => _isApplied;

    /// <summary>
    /// יוצר מופע חדש של SystemPolicyGuard.
    /// </summary>
    /// <param name="subKeyPrefix">קידומת לנתיבי המפתחות ברג'יסטרי (משמש בעיקר לבידוד בבדיקות יחידה)</param>
    public SystemPolicyGuard(string subKeyPrefix = "")
    {
        _subKeyPrefix = subKeyPrefix;

        // 1. השבתת מנהל המשימות, נעילת תחנה ושינוי סיסמה
        const string policiesSystem = @"Software\Microsoft\Windows\CurrentVersion\Policies\System";
        _policies.Add(new PolicyEntry(policiesSystem, "DisableTaskMgr", 1));
        _policies.Add(new PolicyEntry(policiesSystem, "DisableLockWorkstation", 1));
        _policies.Add(new PolicyEntry(policiesSystem, "DisableChangePassword", 1));

        // 2. השבתת מחוות משטח מגע (Precision Touchpad - 3 ו-4 אצבעות)
        const string precisionTouchpad = @"Software\Microsoft\Windows\CurrentVersion\PrecisionTouchPad";
        _policies.Add(new PolicyEntry(precisionTouchpad, "ThreeFingerSlideEnabled", 0));
        _policies.Add(new PolicyEntry(precisionTouchpad, "ThreeFingerTapEnabled", 0));
        _policies.Add(new PolicyEntry(precisionTouchpad, "FourFingerSlideEnabled", 0));
        _policies.Add(new PolicyEntry(precisionTouchpad, "FourFingerTapEnabled", 0));

        // 3. השבתת משיכה מקצוות המסך (Edge Swipes)
        const string edgeUi = @"SOFTWARE\Policies\Microsoft\Windows\EdgeUI";
        _policies.Add(new PolicyEntry(edgeUi, "AllowEdgeSwipe", 0));
    }

    private string ResolveSubKey(string subKey)
    {
        if (string.IsNullOrEmpty(_subKeyPrefix))
            return subKey;

        return Path.Combine(_subKeyPrefix, subKey).Replace('/', '\\');
    }

    /// <summary>
    /// מגבה את הערכים הקיימים ברג'יסטרי ומחיל את המדיניות המאובטחת.
    /// </summary>
    public void ApplyPolicies()
    {
        if (_isApplied)
            return;

        try
        {
            foreach (var entry in _policies)
            {
                string fullSubKey = ResolveSubKey(entry.SubKey);
                using var key = Registry.CurrentUser.OpenSubKey(fullSubKey, writable: true)
                                ?? Registry.CurrentUser.CreateSubKey(fullSubKey);

                if (key != null)
                {
                    var existingVal = key.GetValue(entry.ValueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                    if (existingVal != null)
                    {
                        entry.ExistedBefore = true;
                        entry.OriginalValue = existingVal;
                        entry.OriginalKind = key.GetValueKind(entry.ValueName);
                    }
                    else
                    {
                        entry.ExistedBefore = false;
                        entry.OriginalValue = null;
                    }

                    key.SetValue(entry.ValueName, entry.NewValue, entry.ValueKind);
                }
            }

            _isApplied = true;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[SystemPolicyGuard] Error applying policies: {ex.Message}");
        }
    }

    /// <summary>
    /// משחזר את כל ערכי הרג'יסטרי למצבם המקורי לפני שהוחלו.
    /// </summary>
    public void RestorePolicies()
    {
        if (!_isApplied)
            return;

        try
        {
            foreach (var entry in _policies)
            {
                string fullSubKey = ResolveSubKey(entry.SubKey);
                using var key = Registry.CurrentUser.OpenSubKey(fullSubKey, writable: true);
                if (key != null)
                {
                    bool isAdminRestrictionPolicy = entry.ValueName is "DisableTaskMgr" or "DisableLockWorkstation" or "DisableChangePassword";
                    if (isAdminRestrictionPolicy)
                    {
                        // בעת יציאה לתחזוקה, תמיד מאפשרים כלי מערכת (מנהל משימות ונעילת תחנה)
                        // גם אם האפליקציה קרסה בסבב קודם והערך שנקרא כ-Original היה 1
                        try
                        {
                            key.DeleteValue(entry.ValueName, throwOnMissingValue: false);
                        }
                        catch
                        {
                            key.SetValue(entry.ValueName, 0, RegistryValueKind.DWord);
                        }
                    }
                    else if (entry.ExistedBefore && entry.OriginalValue != null)
                    {
                        key.SetValue(entry.ValueName, entry.OriginalValue, entry.OriginalKind);
                    }
                    else
                    {
                        try
                        {
                            key.DeleteValue(entry.ValueName, throwOnMissingValue: false);
                        }
                        catch
                        {
                            // התעלמות אם נמחק כבר
                        }
                    }
                }
            }

            _isApplied = false;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[SystemPolicyGuard] Error restoring policies: {ex.Message}");
        }
    }

    public void Dispose()
    {
        if (!_isDisposed)
        {
            _isDisposed = true;
            RestorePolicies();
        }
        GC.SuppressFinalize(this);
    }
}
