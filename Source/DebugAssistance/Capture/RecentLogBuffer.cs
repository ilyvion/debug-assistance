namespace DebugAssistance.Capture;

internal sealed record RecentLogEntry(
    long Sequence,
    DateTime Timestamp,
    LogMessageType Type,
    string Text,
    string? StackTrace
);

// The most recent RimWorld log messages of every type (not just errors), so an AI agent can read
// what its probing patches logged. Sequence numbers count up across the whole session and are never
// reused, so a caller can remember the latest one and later ask for only what came after it.
internal sealed class RecentLogBuffer(int capacity = RecentLogBuffer.DefaultCapacity)
{
    internal const int DefaultCapacity = 1000;

    private readonly object _lock = new();
    private readonly Queue<RecentLogEntry> _entries = new();
    private long _lastSequence;

    internal long LastSequence
    {
        get
        {
            lock (_lock)
            {
                return _lastSequence;
            }
        }
    }

    internal void Add(LogMessageType type, string text, string? stackTrace, DateTime timestamp)
    {
        lock (_lock)
        {
            _entries.Enqueue(
                new RecentLogEntry(++_lastSequence, timestamp, type, text, stackTrace)
            );
            while (_entries.Count > capacity)
            {
                _ = _entries.Dequeue();
            }
        }
    }

    // Entries with a sequence number above afterSequence and a type at least as severe as
    // minimumType, oldest first; when more than `limit` match, only the newest `limit` are returned.
    internal IReadOnlyList<RecentLogEntry> After(
        long afterSequence,
        LogMessageType minimumType,
        int limit
    )
    {
        lock (_lock)
        {
            var matching = _entries
                .Where(entry =>
                    entry.Sequence > afterSequence && Severity(entry.Type) >= Severity(minimumType)
                )
                .ToList();
            return matching.Count <= limit
                ? matching
                : matching.GetRange(matching.Count - limit, limit);
        }
    }

    internal static int Severity(LogMessageType type) =>
        type switch
        {
            LogMessageType.Message => 0,
            LogMessageType.Warning => 1,
            LogMessageType.Error => 2,
            _ => 0,
        };
}
