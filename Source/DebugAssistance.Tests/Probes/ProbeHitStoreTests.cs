using DebugAssistance.Probes;
using DevTools.Testing;

namespace DebugAssistance.Tests.Probes;

[TestFixture(TestType.MainMenu)]
internal sealed class ProbeHitStoreTests
{
    private static CapturedProbeHit MakeHit(string trace = "trace", DateTime? timestamp = null) =>
        new("Some.Type", "Method", "Some.Type.Method()", trace, [], timestamp ?? DateTime.UtcNow);

    [Test]
    public static void AddingANewEntryReturnsItInTheSnapshot()
    {
        var store = new ProbeHitStore();
        var hit = MakeHit();

        _ = store.Add(hit);

        Expect.IsTrue(store.Snapshot().Contains(hit));
    }

    [Test]
    public static void AddingTheSameDedupeKeyTwiceKeepsOneEntryAndIncrementsCount()
    {
        var store = new ProbeHitStore();
        var first = MakeHit(timestamp: new DateTime(2026, 1, 1));
        var second = MakeHit(timestamp: new DateTime(2026, 1, 2));

        var firstResult = store.Add(first);
        var secondResult = store.Add(second);

        Expect.AreEqual(1, store.Snapshot().Count);
        Expect.IsTrue(ReferenceEquals(firstResult, secondResult));
        Expect.AreEqual(2, firstResult.OccurrenceCount);
        Expect.AreEqual(new DateTime(2026, 1, 2), firstResult.LastSeen);
    }

    [Test]
    public static void DifferentDedupeKeysProduceSeparateEntries()
    {
        var store = new ProbeHitStore();
        _ = store.Add(MakeHit(trace: "trace one"));
        _ = store.Add(MakeHit(trace: "trace two"));

        Expect.AreEqual(2, store.Snapshot().Count);
    }

    [Test]
    public static void RecordOccurrenceBumpsAnExistingEntryWithoutRebuildingIt()
    {
        var store = new ProbeHitStore();
        var hit = MakeHit(timestamp: new DateTime(2026, 1, 1));
        _ = store.Add(hit);

        var recorded = store.RecordOccurrence(hit.DedupeKey, new DateTime(2026, 1, 2));

        Expect.IsTrue(recorded);
        Expect.AreEqual(2, hit.OccurrenceCount);
        Expect.AreEqual(new DateTime(2026, 1, 2), hit.LastSeen);
    }

    [Test]
    public static void RecordOccurrenceReturnsFalseForAnUnknownDedupeKey()
    {
        var store = new ProbeHitStore();

        var recorded = store.RecordOccurrence("no-such-key", DateTime.UtcNow);

        Expect.IsFalse(recorded);
    }

    [Test]
    public static void FifoEvictionRemovesOldestEntryOnceOverTheCap()
    {
        var store = new ProbeHitStore(() => 2);
        var oldest = MakeHit(trace: "oldest");
        var middle = MakeHit(trace: "middle");
        var newest = MakeHit(trace: "newest");

        _ = store.Add(oldest);
        _ = store.Add(middle);
        _ = store.Add(newest);

        var snapshot = store.Snapshot();
        Expect.AreEqual(2, snapshot.Count);
        Expect.IsFalse(snapshot.Contains(oldest));
        Expect.IsTrue(snapshot.Contains(middle));
        Expect.IsTrue(snapshot.Contains(newest));
    }

    [Test]
    public static void MergeOfAMatchingKeySumsOccurrenceCountsRatherThanJustRecordingOneMore()
    {
        var store = new ProbeHitStore();
        var existing = MakeHit(timestamp: new DateTime(2026, 1, 5));
        existing.RecordOccurrence(new DateTime(2026, 1, 6));
        _ = store.Add(existing);

        var loaded = MakeHit(timestamp: new DateTime(2026, 1, 1));
        loaded.RecordOccurrence(new DateTime(2026, 1, 10));

        store.Merge([loaded]);

        var snapshot = store.Snapshot();
        Expect.AreEqual(1, snapshot.Count);
        Expect.AreEqual(4, snapshot[0].OccurrenceCount);
    }

    [Test]
    public static void ReplaceClearsExistingEntriesBeforeMerging()
    {
        var store = new ProbeHitStore();
        _ = store.Add(MakeHit(trace: "old"));

        store.Replace([MakeHit(trace: "new")]);

        var snapshot = store.Snapshot();
        Expect.AreEqual(1, snapshot.Count);
        Expect.AreEqual("new", snapshot[0].RawStackTrace);
    }

    [Test]
    public static void RemoveDeletesTheMatchingEntryAndReturnsTrue()
    {
        var store = new ProbeHitStore();
        var toRemove = MakeHit(trace: "remove me");
        _ = store.Add(toRemove);
        _ = store.Add(MakeHit(trace: "keep me"));

        var removed = store.Remove(toRemove.DedupeKey);

        Expect.IsTrue(removed);
        Expect.AreEqual(1, store.Snapshot().Count);
    }

    [Test]
    public static void ClearRemovesEveryEntryAndReturnsHowManyWereRemoved()
    {
        var store = new ProbeHitStore();
        _ = store.Add(MakeHit(trace: "first"));
        _ = store.Add(MakeHit(trace: "second"));

        var clearedCount = store.Clear();

        Expect.AreEqual(2, clearedCount);
        Expect.AreEqual(0, store.Snapshot().Count);
    }

    [Test]
    public static void AddingAHitWhoseCodeClashesGivesItANewCode()
    {
        var store = new ProbeHitStore();
        var first = MakeHit(trace: "first");
        var second = MakeHit(trace: "second");
        AccessTools.Field(typeof(CapturedProbeHit), "_code").SetValue(second, first.Code);

        _ = store.Add(first);
        _ = store.Add(second);

        Expect.IsFalse(second.Code == first.Code);
    }
}
