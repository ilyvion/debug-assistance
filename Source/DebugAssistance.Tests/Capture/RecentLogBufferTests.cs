using DebugAssistance.Capture;
using DevTools.Testing;

namespace DebugAssistance.Tests.Capture;

[TestFixture(TestType.MainMenu)]
internal sealed class RecentLogBufferTests
{
    private static readonly DateTime Timestamp = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    [Test]
    public static void EntriesAreNumberedInTheOrderTheyWereAdded()
    {
        var buffer = new RecentLogBuffer();
        buffer.Add(LogMessageType.Message, "first", null, Timestamp);
        buffer.Add(LogMessageType.Warning, "second", "trace", Timestamp);

        var entries = buffer.After(0, LogMessageType.Message, 10);

        Expect.AreEqual("1,2", string.Join(",", entries.Select(e => e.Sequence)));
        Expect.AreEqual("second", entries[1].Text);
        Expect.AreEqual("trace", entries[1].StackTrace);
        Expect.AreEqual(2L, buffer.LastSequence);
    }

    [Test]
    public static void AfterOnlyReturnsEntriesPastTheGivenSequence()
    {
        var buffer = new RecentLogBuffer();
        buffer.Add(LogMessageType.Message, "first", null, Timestamp);
        buffer.Add(LogMessageType.Message, "second", null, Timestamp);
        buffer.Add(LogMessageType.Message, "third", null, Timestamp);

        var entries = buffer.After(1, LogMessageType.Message, 10);

        Expect.AreEqual("second,third", string.Join(",", entries.Select(e => e.Text)));
    }

    [Test]
    public static void AfterLeavesOutLessSevereTypes()
    {
        var buffer = new RecentLogBuffer();
        buffer.Add(LogMessageType.Message, "message", null, Timestamp);
        buffer.Add(LogMessageType.Warning, "warning", null, Timestamp);
        buffer.Add(LogMessageType.Error, "error", null, Timestamp);

        var entries = buffer.After(0, LogMessageType.Warning, 10);

        Expect.AreEqual("warning,error", string.Join(",", entries.Select(e => e.Text)));
    }

    [Test]
    public static void AfterKeepsTheNewestEntriesWhenMoreThanTheLimitMatch()
    {
        var buffer = new RecentLogBuffer();
        buffer.Add(LogMessageType.Message, "first", null, Timestamp);
        buffer.Add(LogMessageType.Message, "second", null, Timestamp);
        buffer.Add(LogMessageType.Message, "third", null, Timestamp);

        var entries = buffer.After(0, LogMessageType.Message, 2);

        Expect.AreEqual("second,third", string.Join(",", entries.Select(e => e.Text)));
    }

    [Test]
    public static void TheOldestEntriesAreDroppedOverCapacityWithoutReusingSequenceNumbers()
    {
        var buffer = new RecentLogBuffer(capacity: 2);
        buffer.Add(LogMessageType.Message, "first", null, Timestamp);
        buffer.Add(LogMessageType.Message, "second", null, Timestamp);
        buffer.Add(LogMessageType.Message, "third", null, Timestamp);

        var entries = buffer.After(0, LogMessageType.Message, 10);

        Expect.AreEqual("2,3", string.Join(",", entries.Select(e => e.Sequence)));
        Expect.AreEqual(3L, buffer.LastSequence);
    }
}
