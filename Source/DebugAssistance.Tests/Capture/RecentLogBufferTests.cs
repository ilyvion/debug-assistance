using DebugAssistance.Capture;
using RimTestRedux;

namespace DebugAssistance.Tests.Capture;

[TestSuite]
internal static class RecentLogBufferTests
{
    private static readonly DateTime Timestamp = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    [Test]
    public static void EntriesAreNumberedInTheOrderTheyWereAdded()
    {
        var buffer = new RecentLogBuffer();
        buffer.Add(LogMessageType.Message, "first", null, Timestamp);
        buffer.Add(LogMessageType.Warning, "second", "trace", Timestamp);

        var entries = buffer.After(0, LogMessageType.Message, 10);

        Assert.That(string.Join(",", entries.Select(e => e.Sequence))).Is.EqualTo("1,2");
        Assert.That(entries[1].Text).Is.EqualTo("second");
        Assert.That(entries[1].StackTrace).Is.EqualTo("trace");
        Assert.That(buffer.LastSequence).Is.EqualTo(2L);
    }

    [Test]
    public static void AfterOnlyReturnsEntriesPastTheGivenSequence()
    {
        var buffer = new RecentLogBuffer();
        buffer.Add(LogMessageType.Message, "first", null, Timestamp);
        buffer.Add(LogMessageType.Message, "second", null, Timestamp);
        buffer.Add(LogMessageType.Message, "third", null, Timestamp);

        var entries = buffer.After(1, LogMessageType.Message, 10);

        Assert.That(string.Join(",", entries.Select(e => e.Text))).Is.EqualTo("second,third");
    }

    [Test]
    public static void AfterLeavesOutLessSevereTypes()
    {
        var buffer = new RecentLogBuffer();
        buffer.Add(LogMessageType.Message, "message", null, Timestamp);
        buffer.Add(LogMessageType.Warning, "warning", null, Timestamp);
        buffer.Add(LogMessageType.Error, "error", null, Timestamp);

        var entries = buffer.After(0, LogMessageType.Warning, 10);

        Assert.That(string.Join(",", entries.Select(e => e.Text))).Is.EqualTo("warning,error");
    }

    [Test]
    public static void AfterKeepsTheNewestEntriesWhenMoreThanTheLimitMatch()
    {
        var buffer = new RecentLogBuffer();
        buffer.Add(LogMessageType.Message, "first", null, Timestamp);
        buffer.Add(LogMessageType.Message, "second", null, Timestamp);
        buffer.Add(LogMessageType.Message, "third", null, Timestamp);

        var entries = buffer.After(0, LogMessageType.Message, 2);

        Assert.That(string.Join(",", entries.Select(e => e.Text))).Is.EqualTo("second,third");
    }

    [Test]
    public static void TheOldestEntriesAreDroppedOverCapacityWithoutReusingSequenceNumbers()
    {
        var buffer = new RecentLogBuffer(capacity: 2);
        buffer.Add(LogMessageType.Message, "first", null, Timestamp);
        buffer.Add(LogMessageType.Message, "second", null, Timestamp);
        buffer.Add(LogMessageType.Message, "third", null, Timestamp);

        var entries = buffer.After(0, LogMessageType.Message, 10);

        Assert.That(string.Join(",", entries.Select(e => e.Sequence))).Is.EqualTo("2,3");
        Assert.That(buffer.LastSequence).Is.EqualTo(3L);
    }
}
