namespace LessonKiosk.Core.Services;

/// <summary>
/// מימוש מרשם נעילות נתיב יעד למניעת כתיבה כפולה לאותו קובץ במקביל.
/// </summary>
public class DestinationLockRegistry : IDestinationLockRegistry
{
    private readonly Dictionary<string, RefCountedLock> _locks = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _syncLock = new();

    /// <inheritdoc />
    public async Task<IDisposable> AcquireLockAsync(string targetFilePath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(targetFilePath);

        string normalizedPath = NormalizePath(targetFilePath);
        RefCountedLock refLock;

        lock (_syncLock)
        {
            if (!_locks.TryGetValue(normalizedPath, out refLock!))
            {
                refLock = new RefCountedLock();
                _locks[normalizedPath] = refLock;
            }
            else
            {
                refLock.RefCount++;
            }
        }

        try
        {
            await refLock.Semaphore.WaitAsync(cancellationToken);
            return new LockReleaser(this, normalizedPath, refLock);
        }
        catch
        {
            lock (_syncLock)
            {
                refLock.RefCount--;
                if (refLock.RefCount <= 0)
                {
                    _locks.Remove(normalizedPath);
                    refLock.Semaphore.Dispose();
                }
            }
            throw;
        }
    }

    /// <inheritdoc />
    public bool IsLocked(string targetFilePath)
    {
        if (string.IsNullOrWhiteSpace(targetFilePath))
            return false;

        string normalizedPath = NormalizePath(targetFilePath);
        lock (_syncLock)
        {
            return _locks.TryGetValue(normalizedPath, out var refLock) && refLock.Semaphore.CurrentCount == 0;
        }
    }

    internal int GetWaiterCount(string targetFilePath)
    {
        if (string.IsNullOrWhiteSpace(targetFilePath))
            return 0;

        string normalizedPath = NormalizePath(targetFilePath);
        lock (_syncLock)
        {
            if (_locks.TryGetValue(normalizedPath, out var refLock))
            {
                return Math.Max(0, refLock.RefCount - 1);
            }
            return 0;
        }
    }

    private void ReleaseLock(string normalizedPath, RefCountedLock refLock)
    {
        lock (_syncLock)
        {
            refLock.Semaphore.Release();
            refLock.RefCount--;
            if (refLock.RefCount <= 0)
            {
                _locks.Remove(normalizedPath);
                refLock.Semaphore.Dispose();
            }
        }
    }

    private static string NormalizePath(string path)
    {
        return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    private sealed class RefCountedLock
    {
        public readonly SemaphoreSlim Semaphore = new(1, 1);
        public int RefCount = 1;
    }

    private sealed class LockReleaser : IDisposable
    {
        private readonly DestinationLockRegistry _registry;
        private readonly string _normalizedPath;
        private readonly RefCountedLock _refLock;
        private bool _disposed;

        public LockReleaser(DestinationLockRegistry registry, string normalizedPath, RefCountedLock refLock)
        {
            _registry = registry;
            _normalizedPath = normalizedPath;
            _refLock = refLock;
        }

        public void Dispose()
        {
            if (!_disposed)
            {
                _disposed = true;
                _registry.ReleaseLock(_normalizedPath, _refLock);
            }
        }
    }
}
