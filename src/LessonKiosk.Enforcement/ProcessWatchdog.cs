using System.Diagnostics;
using LessonKiosk.Enforcement.Models;

namespace LessonKiosk.Enforcement;

/// <summary>
/// תהליך ניטור רקע (Watchdog) לזיהוי וסגירה מיידית של תהליכים אסורים (כגון מנהל המשימות taskmgr).
/// </summary>
public class ProcessWatchdog : IDisposable
{
    private readonly HashSet<string> _forbiddenProcesses = new(StringComparer.OrdinalIgnoreCase);
    private readonly System.Timers.Timer _timer;
    private int _isChecking;
    private bool _isDisposed;

    /// <summary>
    /// אירוע ניסיון פריצה / פתיחת תהליך אסור שנסגר בכפייה.
    /// </summary>
    public event EventHandler<IntrusionAttemptEventArgs>? IntrusionAttemptDetected;

    public bool IsRunning => _timer.Enabled;

    /// <summary>
    /// יוצר מופע חדש של ProcessWatchdog.
    /// </summary>
    /// <param name="intervalMs">מרווח סריקה במילישניות (ברירת מחדל: 500ms)</param>
    /// <param name="forbiddenProcesses">שמות תהליכים לחסימה (ללא סיומת .exe)</param>
    public ProcessWatchdog(int intervalMs = 500, IEnumerable<string>? forbiddenProcesses = null)
    {
        if (forbiddenProcesses != null)
        {
            foreach (var p in forbiddenProcesses)
                _forbiddenProcesses.Add(p);
        }
        else
        {
            _forbiddenProcesses.Add("taskmgr");
        }

        _timer = new System.Timers.Timer(intervalMs);
        _timer.AutoReset = true;
        _timer.Elapsed += (_, _) => CheckProcesses();
    }

    /// <summary>
    /// מפעיל את ניטור התהליכים ברקע.
    /// </summary>
    public void Start()
    {
        if (!_timer.Enabled)
        {
            _timer.Start();
            CheckProcesses(); // בדיקה מיידית בהפעלה
        }
    }

    /// <summary>
    /// עוצר את הניטור.
    /// </summary>
    public void Stop()
    {
        if (_timer.Enabled)
        {
            _timer.Stop();
        }
    }

    /// <summary>
    /// מבצע בדיקה יזומה וסגירה של תהליכים אסורים.
    /// </summary>
    public void CheckProcesses()
    {
        if (Interlocked.CompareExchange(ref _isChecking, 1, 0) != 0) return;

        try
        {
            foreach (var procName in _forbiddenProcesses)
            {
                try
                {
                    var processes = Process.GetProcessesByName(procName);
                    foreach (var p in processes)
                    {
                        try
                        {
                            p.Kill();
                            IntrusionAttemptDetected?.Invoke(this, new IntrusionAttemptEventArgs(
                                "ForbiddenProcessTerminated",
                                $"נסגר תהליך אסור: {procName} (PID: {p.Id})"));
                        }
                        catch (Exception ex)
                        {
                            System.Diagnostics.Debug.WriteLine($"[ProcessWatchdog] Failed to kill process {procName}: {ex.Message}");
                        }
                        finally
                        {
                            p.Dispose();
                        }
                    }
                }
                catch
                {
                    // התעלמות משגיאות גישה
                }
            }
        }
        finally
        {
            _isChecking = 0;
        }
    }

    public void Dispose()
    {
        if (!_isDisposed)
        {
            _isDisposed = true;
            Stop();
            _timer.Dispose();
        }
        GC.SuppressFinalize(this);
    }
}
