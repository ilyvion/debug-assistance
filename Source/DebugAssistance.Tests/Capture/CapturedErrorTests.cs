using DebugAssistance.Capture;
using DevTools.Testing;

namespace DebugAssistance.Tests.Capture;

[TestFixture(TestType.MainMenu)]
internal sealed class CapturedErrorTests
{
    [Test]
    public static void ComputeDedupeKeyIsDeterministicForIdenticalInputs() =>
        Expect.AreEqual(
            CapturedError.ComputeDedupeKey(
                "System.NullReferenceException",
                "Object reference not set",
                "at Foo.Bar()"
            ),
            CapturedError.ComputeDedupeKey(
                "System.NullReferenceException",
                "Object reference not set",
                "at Foo.Bar()"
            )
        );

    [Test]
    public static void ComputeDedupeKeyDiffersOnErrorTypeName() =>
        Expect.AreNotEqual(
            CapturedError.ComputeDedupeKey("System.InvalidOperationException", "m", "t"),
            CapturedError.ComputeDedupeKey("System.NullReferenceException", "m", "t")
        );

    [Test]
    public static void ComputeDedupeKeyDiffersOnMessage() =>
        Expect.AreNotEqual(
            CapturedError.ComputeDedupeKey("System.Exception", "message two", "t"),
            CapturedError.ComputeDedupeKey("System.Exception", "message one", "t")
        );

    [Test]
    public static void ComputeDedupeKeyDiffersOnRawStackTrace() =>
        Expect.AreNotEqual(
            CapturedError.ComputeDedupeKey("System.Exception", "m", "trace two"),
            CapturedError.ComputeDedupeKey("System.Exception", "m", "trace one")
        );

    [Test]
    public static void ComputeDedupeKeyDiffersOnInnerCauses()
    {
        var causeOne = new CapturedExceptionCause(
            "System.NullReferenceException",
            "cause one",
            "at Foo.Bar()",
            []
        );
        var causeTwo = new CapturedExceptionCause(
            "System.InvalidOperationException",
            "cause two",
            "at Baz.Qux()",
            []
        );

        Expect.AreNotEqual(
            CapturedError.ComputeDedupeKey("System.Exception", "m", "t", [causeTwo]),
            CapturedError.ComputeDedupeKey("System.Exception", "m", "t", [causeOne])
        );
        Expect.AreNotEqual(
            CapturedError.ComputeDedupeKey("System.Exception", "m", "t", [causeOne]),
            CapturedError.ComputeDedupeKey("System.Exception", "m", "t")
        );
    }

    [Test]
    public static void ComputeDedupeKeyTreatsNullAndEmptyInnerCausesTheSame() =>
        Expect.AreEqual(
            CapturedError.ComputeDedupeKey("System.Exception", "m", "t", []),
            CapturedError.ComputeDedupeKey("System.Exception", "m", "t", null)
        );

    [Test]
    public static void NewCapturedErrorHasNoInnerCausesByDefault()
    {
        var exception = new CapturedError(
            "System.Exception",
            "message",
            "trace",
            [],
            DateTime.UtcNow
        );

        Expect.IsEmpty(exception.InnerCauses);
    }

    [Test]
    public static void NewCapturedErrorStartsAtOccurrenceCountOneWithMatchingFirstAndLastSeen()
    {
        var timestamp = new DateTime(2026, 1, 1);
        var exception = new CapturedError("System.Exception", "message", "trace", [], timestamp);

        Expect.AreEqual(1, exception.OccurrenceCount);
        Expect.AreEqual(timestamp, exception.FirstSeen);
        Expect.AreEqual(timestamp, exception.LastSeen);
    }

    [Test]
    public static void RecordOccurrenceIncrementsCountAndAdvancesLastSeen()
    {
        var first = new DateTime(2026, 1, 1);
        var second = new DateTime(2026, 1, 2);
        var exception = new CapturedError("System.Exception", "message", "trace", [], first);

        exception.RecordOccurrence(second);

        Expect.AreEqual(2, exception.OccurrenceCount);
        Expect.AreEqual(first, exception.FirstSeen);
        Expect.AreEqual(second, exception.LastSeen);
    }

    [Test]
    public static void RecordOccurrenceNeverMovesLastSeenBackwards()
    {
        var later = new DateTime(2026, 1, 5);
        var earlier = new DateTime(2026, 1, 1);
        var exception = new CapturedError("System.Exception", "message", "trace", [], later);

        exception.RecordOccurrence(earlier);

        Expect.AreEqual(2, exception.OccurrenceCount);
        Expect.AreEqual(later, exception.LastSeen);
    }

    [Test]
    public static void MergeFromSumsOccurrenceCountsAndWidensTheFirstLastSeenRange()
    {
        var exception = new CapturedError(
            "System.Exception",
            "message",
            "trace",
            [],
            new DateTime(2026, 1, 5)
        );
        exception.RecordOccurrence(new DateTime(2026, 1, 6));
        // exception: count 2, first 2026-01-05, last 2026-01-06

        var loaded = new CapturedError(
            "System.Exception",
            "message",
            "trace",
            [],
            new DateTime(2026, 1, 1)
        );
        loaded.RecordOccurrence(new DateTime(2026, 1, 10));
        // loaded: count 2, first 2026-01-01, last 2026-01-10

        exception.MergeFrom(loaded);

        Expect.AreEqual(4, exception.OccurrenceCount);
        Expect.AreEqual(new DateTime(2026, 1, 1), exception.FirstSeen);
        Expect.AreEqual(new DateTime(2026, 1, 10), exception.LastSeen);
    }

    [Test]
    public static void MergeFromFillsInAMissingHarmonyRefHashButNeverOverwritesAnExistingOne()
    {
        var withoutHash = new CapturedError(
            "System.Exception",
            "message",
            "trace",
            [],
            DateTime.UtcNow
        );
        var withHash = new CapturedError(
            "System.Exception",
            "message",
            "trace",
            [],
            DateTime.UtcNow
        )
        {
            HarmonyRefHash = 0x1234,
        };

        withoutHash.MergeFrom(withHash);
        Expect.AreEqual(0x1234, withoutHash.HarmonyRefHash);

        var otherHash = new CapturedError(
            "System.Exception",
            "message",
            "trace",
            [],
            DateTime.UtcNow
        )
        {
            HarmonyRefHash = 0x5678,
        };
        withHash.MergeFrom(otherHash);
        Expect.AreEqual(0x1234, withHash.HarmonyRefHash);
    }
}
