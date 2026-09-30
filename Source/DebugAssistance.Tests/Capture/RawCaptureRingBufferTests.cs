using DebugAssistance.Capture;
using DevTools.Testing;

namespace DebugAssistance.Tests.Capture;

[TestFixture(TestType.MainMenu)]
internal sealed class RawCaptureRingBufferTests
{
    private static RawCapture MakeCapture(
        string errorTypeName = "System.Exception",
        string message = "message",
        DateTime? timestamp = null
    ) => new(errorTypeName, message, [], "", timestamp ?? DateTime.UtcNow);

    [Test]
    public static void StoringACaptureMakesItAppearInTheSnapshot()
    {
        var buffer = new RawCaptureRingBuffer();
        var capture = MakeCapture();

        buffer.Store(capture);

        Expect.IsTrue(buffer.Snapshot().Contains(capture));
    }

    [Test]
    public static void StoringTheSameKeyTwiceOverwritesInPlaceWithoutGrowingTheBuffer()
    {
        var buffer = new RawCaptureRingBuffer();
        var first = MakeCapture(timestamp: new DateTime(2026, 1, 1));
        var second = MakeCapture(timestamp: new DateTime(2026, 1, 2));

        buffer.Store(first);
        buffer.Store(second);

        var snapshot = buffer.Snapshot();
        Expect.AreEqual(1, snapshot.Count);
        Expect.AreEqual(new DateTime(2026, 1, 2), snapshot[0].Timestamp);
    }

    [Test]
    public static void DifferentKeysProduceSeparateEntries()
    {
        var buffer = new RawCaptureRingBuffer();
        buffer.Store(MakeCapture(message: "first"));
        buffer.Store(MakeCapture(message: "second"));

        Expect.AreEqual(2, buffer.Snapshot().Count);
    }

    [Test]
    public static void FifoEvictionRemovesOldestEntryOnceOverCapacity()
    {
        var buffer = new RawCaptureRingBuffer(capacity: 2);
        var oldest = MakeCapture(message: "oldest");
        var middle = MakeCapture(message: "middle");
        var newest = MakeCapture(message: "newest");

        buffer.Store(oldest);
        buffer.Store(middle);
        buffer.Store(newest);

        var snapshot = buffer.Snapshot();
        Expect.AreEqual(2, snapshot.Count);
        Expect.IsFalse(snapshot.Contains(oldest));
        Expect.IsTrue(snapshot.Contains(middle));
        Expect.IsTrue(snapshot.Contains(newest));
    }

    [Test]
    public static void OverwritingAnEntryDoesNotResetItsEvictionOrder()
    {
        var buffer = new RawCaptureRingBuffer(capacity: 2);
        var first = MakeCapture(message: "first", timestamp: new DateTime(2026, 1, 1));
        buffer.Store(first);
        buffer.Store(MakeCapture(message: "second"));

        // Re-storing "first" should not move it to the back of the FIFO order.
        buffer.Store(MakeCapture(message: "first", timestamp: new DateTime(2026, 1, 2)));
        buffer.Store(MakeCapture(message: "third"));

        var snapshot = buffer.Snapshot();
        Expect.AreEqual(2, snapshot.Count);
        Expect.IsFalse(snapshot.Select(c => c.Message).Contains("first"));
    }

    [Test]
    public static void SnapshotReturnsAnIndependentCopy()
    {
        var buffer = new RawCaptureRingBuffer();
        buffer.Store(MakeCapture());
        var snapshot = buffer.Snapshot();

        buffer.Store(MakeCapture(message: "second"));

        Expect.AreEqual(1, snapshot.Count);
    }
}
