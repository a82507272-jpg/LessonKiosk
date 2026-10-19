namespace LessonKiosk.Watchdog;

public class CrashCircuitBreaker
{
    private readonly List<DateTime> _crashTimestamps = new();
    private readonly object _lock = new();

    public int MaxCrashesInWindow { get; }
    public TimeSpan CrashWindow { get; }
    public TimeSpan CooldownDuration { get; }

    private DateTime? _trippedUntil;

    public CrashCircuitBreaker(int maxCrashesInWindow = 5, TimeSpan? crashWindow = null, TimeSpan? cooldownDuration = null)
    {
        MaxCrashesInWindow = maxCrashesInWindow;
        CrashWindow = crashWindow ?? TimeSpan.FromSeconds(60);
        CooldownDuration = cooldownDuration ?? TimeSpan.FromSeconds(30);
    }

    public bool RecordCrash(DateTime? now = null)
    {
        DateTime current = now ?? DateTime.UtcNow;

        lock (_lock)
        {
            _crashTimestamps.Add(current);
            PruneOldCrashes(current);

            if (_crashTimestamps.Count >= MaxCrashesInWindow)
            {
                _trippedUntil = current + CooldownDuration;
                return true; // Tripped!
            }

            return false;
        }
    }

    public bool IsInCooldown(DateTime? now = null)
    {
        DateTime current = now ?? DateTime.UtcNow;

        lock (_lock)
        {
            if (_trippedUntil == null)
            {
                return false;
            }

            if (current < _trippedUntil.Value)
            {
                return true;
            }

            // Cooldown has expired, clear history to start fresh
            _trippedUntil = null;
            _crashTimestamps.Clear();
            return false;
        }
    }

    public TimeSpan GetRemainingCooldown(DateTime? now = null)
    {
        DateTime current = now ?? DateTime.UtcNow;

        lock (_lock)
        {
            if (_trippedUntil == null || current >= _trippedUntil.Value)
            {
                return TimeSpan.Zero;
            }

            return _trippedUntil.Value - current;
        }
    }

    public int GetRecentCrashCount(DateTime? now = null)
    {
        DateTime current = now ?? DateTime.UtcNow;
        lock (_lock)
        {
            PruneOldCrashes(current);
            return _crashTimestamps.Count;
        }
    }

    public void Reset()
    {
        lock (_lock)
        {
            _crashTimestamps.Clear();
            _trippedUntil = null;
        }
    }

    private void PruneOldCrashes(DateTime current)
    {
        DateTime cutoff = current - CrashWindow;
        _crashTimestamps.RemoveAll(t => t < cutoff);
    }
}
