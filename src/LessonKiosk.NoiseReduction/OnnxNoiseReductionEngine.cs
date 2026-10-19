using LessonKiosk.Core.Extensibility;

namespace LessonKiosk.NoiseReduction;

/// <summary>
/// שלד מנוע סינון רעשים מקומי עתידי מבוסס ONNX Runtime / AI מקומי (סעיף 10 באפיון).
/// כשיתווסף מודל שמע מקומי (למשל DTLN או RNNoise בפורמט ONNX), ימומש כאן העיבוד המלא.
/// </summary>
public class OnnxNoiseReductionEngine : INoiseReductionEngine
{
    private readonly HashSet<string> _enabledFolders = new(StringComparer.OrdinalIgnoreCase);

    public void EnableForFolder(string folderPath)
    {
        if (!string.IsNullOrWhiteSpace(folderPath))
        {
            _enabledFolders.Add(folderPath.Trim().Replace('\\', '/').Trim('/'));
        }
    }

    public bool IsEnabledForFolder(string folderPath)
    {
        if (string.IsNullOrWhiteSpace(folderPath))
            return false;

        string normalized = folderPath.Trim().Replace('\\', '/').Trim('/');
        return _enabledFolders.Contains(normalized);
    }

    public Task<string> ProcessAsync(string sourceFilePath)
    {
        // כרגע מחזיר את קובץ המקור (Stub להרחבה עתידית עם ONNX Runtime)
        return Task.FromResult(sourceFilePath);
    }
}
