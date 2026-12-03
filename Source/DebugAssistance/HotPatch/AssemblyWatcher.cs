namespace DebugAssistance.HotPatch;

// The outcome of one watcher-triggered reload: Loaded and Sync on success, Error otherwise.
// Sequence counts up across every path, so a poller can tell a new result from one it has seen.
internal sealed record AutoReloadResult(
    int Sequence,
    string Path,
    LoadedAssembly? Loaded,
    SyncResult? Sync,
    string? Error
);

// Polls the files of watched hot-patch assembly paths and runs a sync reload once a changed file
// has kept the same last-write time and size for StablePollsRequired further polls, so a build
// that is still writing the file isn't read half-way. Polling is used rather than
// FileSystemWatcher, which is unreliable under Unity's Mono on Linux. Watched paths are
// session-only, like the loaded paths themselves.
internal sealed class AssemblyWatcher : IDisposable
{
    internal static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(1);
    internal const int StablePollsRequired = 2;

    private sealed class WatchState
    {
        internal FileStamp? Pending;
        internal int StablePolls;

        // The stamp of the last reload attempt, so a build that fails to load is tried once
        // rather than on every poll until the file changes again.
        internal FileStamp? LastAttempted;
        internal AutoReloadResult? LastResult;
    }

    private readonly Lock _lock = new();
    private readonly object _pollLock = new();
    private readonly Dictionary<string, WatchState> _watched = [];
    private readonly Func<string, FileStamp?> _readStamp;
    private readonly Func<string, FileStamp?> _loadedStamp;
    private readonly Func<string, (LoadedAssembly Loaded, SyncResult Sync)> _reload;
    private readonly Action<AutoReloadResult> _onReloaded;
    private readonly Timer? _timer;
    private int _sequence;

    // `loadedStamp` is the stamp the path's current generation was loaded from, so a reload the
    // player triggered by hand isn't repeated by the watcher. `reload` throws on failure.
    internal AssemblyWatcher(
        Func<string, FileStamp?> readStamp,
        Func<string, FileStamp?> loadedStamp,
        Func<string, (LoadedAssembly Loaded, SyncResult Sync)> reload,
        Action<AutoReloadResult> onReloaded,
        bool startTimer
    )
    {
        _readStamp = readStamp;
        _loadedStamp = loadedStamp;
        _reload = reload;
        _onReloaded = onReloaded;
        if (startTimer)
        {
            _timer = new Timer(_ => Poll(), null, PollInterval, PollInterval);
        }
    }

    internal void Watch(string path)
    {
        lock (_lock)
        {
            if (!_watched.ContainsKey(path))
            {
                _watched[path] = new WatchState();
            }
        }
    }

    internal void Unwatch(string path)
    {
        lock (_lock)
        {
            _ = _watched.Remove(path);
        }
    }

    internal bool IsWatching(string path)
    {
        lock (_lock)
        {
            return _watched.ContainsKey(path);
        }
    }

    internal AutoReloadResult? LastResult(string path)
    {
        lock (_lock)
        {
            return _watched.TryGetValue(path, out var state) ? state.LastResult : null;
        }
    }

    // A poll that is still reloading when the timer fires again makes the later poll a no-op
    // instead of running alongside it.
    internal void Poll()
    {
        if (!Monitor.TryEnter(_pollLock))
        {
            return;
        }

        try
        {
            foreach (var path in TakeDuePaths())
            {
                Reload(path);
            }
        }
        finally
        {
            Monitor.Exit(_pollLock);
        }
    }

    private List<string> TakeDuePaths()
    {
        List<string> due = [];
        lock (_lock)
        {
            foreach (var entry in _watched)
            {
                var state = entry.Value;
                var stamp = _readStamp(entry.Key);
                if (
                    stamp is null
                    || stamp == _loadedStamp(entry.Key)
                    || stamp == state.LastAttempted
                )
                {
                    state.Pending = null;
                    state.StablePolls = 0;
                    continue;
                }

                if (stamp != state.Pending)
                {
                    state.Pending = stamp;
                    state.StablePolls = 0;
                    continue;
                }

                if (++state.StablePolls < StablePollsRequired)
                {
                    continue;
                }

                state.Pending = null;
                state.StablePolls = 0;
                state.LastAttempted = stamp;
                due.Add(entry.Key);
            }
        }
        return due;
    }

    // Runs on the timer's thread pool thread, the same kind of thread the web server's load
    // endpoint runs its Harmony calls on. Every exception is caught, since one escaping a timer
    // callback would take the whole process down.
    private void Reload(string path)
    {
        var sequence = Interlocked.Increment(ref _sequence);
        AutoReloadResult result;
        try
        {
            var (loaded, sync) = _reload(path);
            result = new AutoReloadResult(sequence, path, loaded, sync, null);
        }
        catch (Exception ex)
        {
            if (ex is not (IOException or BadImageFormatException or UnauthorizedAccessException))
            {
                DebugAssistanceMod.Instance.LogError(
                    $"Automatically reloading {path} failed: {ex}"
                );
            }
            result = new AutoReloadResult(sequence, path, null, null, ex.Message);
        }

        lock (_lock)
        {
            if (_watched.TryGetValue(path, out var state))
            {
                state.LastResult = result;
            }
        }
        _onReloaded(result);
    }

    public void Dispose() => _timer?.Dispose();
}
