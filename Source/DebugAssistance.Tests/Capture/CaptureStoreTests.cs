using DebugAssistance.Capture;
using DevTools.Testing;

namespace DebugAssistance.Tests.Capture;

[TestFixture(TestType.MainMenu)]
internal sealed class CaptureStoreTests
{
    private static CapturedError MakeError(
        string message = "message",
        DateTime? timestamp = null
    ) => new("System.Exception", message, "trace", [], timestamp ?? DateTime.UtcNow);

    [Test]
    public static void AddingANewEntryReturnsItInTheSnapshot()
    {
        var store = new CaptureStore();
        var error = MakeError();

        _ = store.Add(error);

        Expect.IsTrue(store.Snapshot().Contains(error));
    }

    [Test]
    public static void AddingTheSameDedupeKeyTwiceKeepsOneEntryAndIncrementsCount()
    {
        var store = new CaptureStore();
        var first = MakeError(timestamp: new DateTime(2026, 1, 1));
        var second = MakeError(timestamp: new DateTime(2026, 1, 2));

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
        var store = new CaptureStore();
        _ = store.Add(MakeError(message: "first"));
        _ = store.Add(MakeError(message: "second"));

        Expect.AreEqual(2, store.Snapshot().Count);
    }

    [Test]
    public static void FifoEvictionRemovesOldestEntryOnceOverTheCap()
    {
        var store = new CaptureStore(() => 2);
        var oldest = MakeError(message: "oldest");
        var middle = MakeError(message: "middle");
        var newest = MakeError(message: "newest");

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
    public static void SnapshotReturnsAnIndependentCopy()
    {
        var store = new CaptureStore();
        _ = store.Add(MakeError());
        var snapshot = store.Snapshot();

        _ = store.Add(MakeError(message: "second"));

        Expect.AreEqual(1, snapshot.Count);
    }

    [Test]
    public static void ConcurrentAddsForTheSameKeyAllRecordAsOccurrencesOfOneEntry()
    {
        var store = new CaptureStore();
        const int concurrentAdds = 50;

        var tasks = Enumerable
            .Range(0, concurrentAdds)
            .Select(_ => Task.Run(() => store.Add(MakeError())))
            .ToArray();
        Task.WaitAll(tasks);

        var snapshot = store.Snapshot();
        Expect.AreEqual(1, snapshot.Count);
        Expect.AreEqual(concurrentAdds, snapshot[0].OccurrenceCount);
    }

    [Test]
    public static void ConcurrentAddsForDifferentKeysAllSurvive()
    {
        var store = new CaptureStore();
        const int concurrentAdds = 50;

        var tasks = Enumerable
            .Range(0, concurrentAdds)
            .Select(i => Task.Run(() => store.Add(MakeError(message: $"message-{i}"))))
            .ToArray();
        Task.WaitAll(tasks);

        Expect.AreEqual(concurrentAdds, store.Snapshot().Count);
    }

    [Test]
    public static void MergeOfANonMatchingKeyInsertsItAsANewEntry()
    {
        var store = new CaptureStore();
        _ = store.Add(MakeError(message: "already present"));

        store.Merge([MakeError(message: "loaded")]);

        Expect.AreEqual(2, store.Snapshot().Count);
    }

    [Test]
    public static void MergeOfAMatchingKeySumsOccurrenceCountsRatherThanJustRecordingOneMore()
    {
        var store = new CaptureStore();
        var existing = MakeError(timestamp: new DateTime(2026, 1, 5));
        existing.RecordOccurrence(new DateTime(2026, 1, 6));
        _ = store.Add(existing);

        var loaded = MakeError(timestamp: new DateTime(2026, 1, 1));
        loaded.RecordOccurrence(new DateTime(2026, 1, 10));

        store.Merge([loaded]);

        var snapshot = store.Snapshot();
        Expect.AreEqual(1, snapshot.Count);
        Expect.AreEqual(4, snapshot[0].OccurrenceCount);
        Expect.AreEqual(new DateTime(2026, 1, 1), snapshot[0].FirstSeen);
        Expect.AreEqual(new DateTime(2026, 1, 10), snapshot[0].LastSeen);
    }

    [Test]
    public static void MergeStillEnforcesTheCapAcrossTheWholeBatch()
    {
        var store = new CaptureStore(() => 2);
        _ = store.Add(MakeError(message: "pre-existing"));

        store.Merge([MakeError(message: "loaded-1"), MakeError(message: "loaded-2")]);

        Expect.AreEqual(2, store.Snapshot().Count);
    }

    [Test]
    public static void ReplaceClearsExistingEntriesBeforeMerging()
    {
        var store = new CaptureStore();
        _ = store.Add(MakeError(message: "old"));

        store.Replace([MakeError(message: "new")]);

        var snapshot = store.Snapshot();
        Expect.AreEqual(1, snapshot.Count);
        Expect.AreEqual("new", snapshot[0].Message);
    }

    [Test]
    public static void RemoveDeletesTheMatchingEntryAndReturnsTrue()
    {
        var store = new CaptureStore();
        var toRemove = MakeError(message: "remove me");
        _ = store.Add(toRemove);
        _ = store.Add(MakeError(message: "keep me"));

        var removed = store.Remove(toRemove.DedupeKey);

        Expect.IsTrue(removed);
        var snapshot = store.Snapshot();
        Expect.AreEqual(1, snapshot.Count);
        Expect.IsFalse(snapshot.Contains(toRemove));
    }

    [Test]
    public static void RemoveReturnsFalseForAnUnknownDedupeKey()
    {
        var store = new CaptureStore();
        _ = store.Add(MakeError());

        var removed = store.Remove("no-such-key");

        Expect.IsFalse(removed);
        Expect.AreEqual(1, store.Snapshot().Count);
    }

    [Test]
    public static void ClearRemovesEveryEntryAndReturnsHowManyWereRemoved()
    {
        var store = new CaptureStore();
        _ = store.Add(MakeError(message: "first"));
        _ = store.Add(MakeError(message: "second"));

        var clearedCount = store.Clear();

        Expect.AreEqual(2, clearedCount);
        Expect.AreEqual(0, store.Snapshot().Count);
    }

    [Test]
    public static void ClearOnAnEmptyStoreReturnsZero()
    {
        var store = new CaptureStore();

        var clearedCount = store.Clear();

        Expect.AreEqual(0, clearedCount);
    }

    [Test]
    public static void AddingAnEntryWhoseCodeClashesGivesItANewCode()
    {
        var store = new CaptureStore();
        var first = MakeError(message: "first");
        var second = MakeError(message: "second");
        AccessTools.Field(typeof(CapturedError), "_code").SetValue(second, first.Code);

        _ = store.Add(first);
        _ = store.Add(second);

        Expect.IsFalse(second.Code == first.Code);
    }

    [Test]
    public static void MergingAnEntryWhoseCodeClashesGivesItANewCode()
    {
        var store = new CaptureStore();
        var first = MakeError(message: "first");
        var second = MakeError(message: "second");
        AccessTools.Field(typeof(CapturedError), "_code").SetValue(second, first.Code);

        _ = store.Add(first);
        store.Merge([second]);

        Expect.IsFalse(second.Code == first.Code);
    }

    [Test]
    public static void ARepeatOccurrenceKeepsTheExistingEntrysCode()
    {
        var store = new CaptureStore();
        var first = MakeError();
        var code = first.Code;

        _ = store.Add(first);
        var result = store.Add(MakeError());

        Expect.AreEqual(code, result.Code);
    }
}
