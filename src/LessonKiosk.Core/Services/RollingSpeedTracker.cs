using System.Diagnostics;

namespace LessonKiosk.Core.Services;

/// <summary>
/// מחשב מהירות ממוצעת נעה (Rolling Average) על פני חלון זמן מוגדר (השניות האחרונות)
/// כדי למנוע קפיצות רגעיות בחישוב המהירות ובזמן המשוער הנותר לסיום ההעתקה.
/// </summary>
public sealed class RollingSpeedTracker
{
    private readonly double _windowSeconds;
    private readonly Queue<(long Ticks, long Bytes)> _samples = new();

    public RollingSpeedTracker(double windowSeconds = 3.5)
    {
        _windowSeconds = Math.Max(0.5, windowSeconds);
    }

    /// <summary>
    /// מעדכן את נקודת הזמן והבתים המצטברים, ומחזיר את המהירות הממוצעת בבתים לשנייה בחלון הזמן האחרון.
    /// </summary>
    public long Update(long currentTicks, long totalBytesTransferred)
    {
        _samples.Enqueue((currentTicks, totalBytesTransferred));

        long windowTicks = (long)(_windowSeconds * Stopwatch.Frequency);

        // הסרת דגימות שיצאו מחוץ לחלון השניות האחרונות
        while (_samples.Count > 1 && (currentTicks - _samples.Peek().Ticks) > windowTicks)
        {
            _samples.Dequeue();
        }

        if (_samples.Count <= 1)
        {
            return 0;
        }

        var oldest = _samples.Peek();
        long deltaTicks = currentTicks - oldest.Ticks;
        long deltaBytes = totalBytesTransferred - oldest.Bytes;

        if (deltaTicks <= 0 || deltaBytes <= 0)
        {
            return 0;
        }

        double elapsedSeconds = (double)deltaTicks / Stopwatch.Frequency;
        return elapsedSeconds > 0 ? (long)(deltaBytes / elapsedSeconds) : 0;
    }
}
