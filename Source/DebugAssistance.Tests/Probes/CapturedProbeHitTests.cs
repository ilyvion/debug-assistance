using DebugAssistance.Probes;
using DevTools.Testing;

namespace DebugAssistance.Tests.Probes;

[TestFixture(TestType.MainMenu)]
internal sealed class CapturedProbeHitTests
{
    [Test]
    public static void ComputeDedupeKeyIsDeterministicForIdenticalInputs() =>
        Expect.AreEqual(
            CapturedProbeHit.ComputeDedupeKey("Some.Type", "Method", "at Foo.Bar()"),
            CapturedProbeHit.ComputeDedupeKey("Some.Type", "Method", "at Foo.Bar()")
        );

    [Test]
    public static void ComputeDedupeKeyDiffersOnTargetDeclaringTypeName() =>
        Expect.AreNotEqual(
            CapturedProbeHit.ComputeDedupeKey("Type.Two", "Method", "t"),
            CapturedProbeHit.ComputeDedupeKey("Type.One", "Method", "t")
        );

    [Test]
    public static void ComputeDedupeKeyDiffersOnTargetMethodName() =>
        Expect.AreNotEqual(
            CapturedProbeHit.ComputeDedupeKey("Type", "MethodTwo", "t"),
            CapturedProbeHit.ComputeDedupeKey("Type", "MethodOne", "t")
        );

    [Test]
    public static void ComputeDedupeKeyDiffersOnRawStackTrace() =>
        Expect.AreNotEqual(
            CapturedProbeHit.ComputeDedupeKey("Type", "Method", "trace two"),
            CapturedProbeHit.ComputeDedupeKey("Type", "Method", "trace one")
        );

    [Test]
    public static void NewCapturedProbeHitStartsAtOccurrenceCountOneWithMatchingFirstAndLastSeen()
    {
        var timestamp = new DateTime(2026, 1, 1);
        var hit = new CapturedProbeHit("Type", "Method", "Type.Method()", "trace", [], timestamp);

        Expect.AreEqual(1, hit.OccurrenceCount);
        Expect.AreEqual(timestamp, hit.FirstSeen);
        Expect.AreEqual(timestamp, hit.LastSeen);
    }

    [Test]
    public static void RecordOccurrenceIncrementsCountAndAdvancesLastSeen()
    {
        var first = new DateTime(2026, 1, 1);
        var second = new DateTime(2026, 1, 2);
        var hit = new CapturedProbeHit("Type", "Method", "Type.Method()", "trace", [], first);

        hit.RecordOccurrence(second);

        Expect.AreEqual(2, hit.OccurrenceCount);
        Expect.AreEqual(first, hit.FirstSeen);
        Expect.AreEqual(second, hit.LastSeen);
    }

    [Test]
    public static void MergeFromSumsOccurrenceCountsAndWidensTheFirstLastSeenRange()
    {
        var hit = new CapturedProbeHit(
            "Type",
            "Method",
            "Type.Method()",
            "trace",
            [],
            new DateTime(2026, 1, 5)
        );
        hit.RecordOccurrence(new DateTime(2026, 1, 6));

        var loaded = new CapturedProbeHit(
            "Type",
            "Method",
            "Type.Method()",
            "trace",
            [],
            new DateTime(2026, 1, 1)
        );
        loaded.RecordOccurrence(new DateTime(2026, 1, 10));

        hit.MergeFrom(loaded);

        Expect.AreEqual(4, hit.OccurrenceCount);
        Expect.AreEqual(new DateTime(2026, 1, 1), hit.FirstSeen);
        Expect.AreEqual(new DateTime(2026, 1, 10), hit.LastSeen);
    }
}
