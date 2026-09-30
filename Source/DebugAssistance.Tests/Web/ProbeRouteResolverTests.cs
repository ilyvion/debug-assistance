using DebugAssistance.Capture;
using DebugAssistance.Probes;
using DebugAssistance.Web;
using DevTools.Testing;

namespace DebugAssistance.Tests.Web;

[TestFixture(TestType.MainMenu)]
internal sealed class ProbeRouteResolverTests
{
    private static CapturedProbeHit MakeHit(
        string dedupeKeySeed = "a",
        IReadOnlyList<CapturedStackFrame>? frames = null
    ) =>
        new(
            "Some.Type",
            $"Method{dedupeKeySeed}",
            "Some.Type.Method()",
            "trace",
            frames ?? [],
            DateTime.UtcNow
        );

    private static CapturedStackFrame MakeFrame() =>
        new("raw", declaringTypeName: null, methodName: null, fileName: null, lineNumber: null);

    [Test]
    public static void FindHitReturnsNullWhenNoEntryHasTheGivenDedupeKey()
    {
        var result = ProbeRouteResolver.FindHit([MakeHit()], "no-such-key");

        Expect.IsTrue(result is null);
    }

    [Test]
    public static void FindHitReturnsTheMatchingEntry()
    {
        var hit = MakeHit();

        var result = ProbeRouteResolver.FindHit([hit], hit.DedupeKey);

        Expect.IsTrue(ReferenceEquals(result, hit));
    }

    [Test]
    public static void ResolveFrameFailsWithNotFoundForAnUnknownDedupeKey()
    {
        var success = ProbeRouteResolver.ResolveFrame(
            [MakeHit()],
            "no-such-key",
            "0",
            out var hit,
            out var frame,
            out var error
        );

        Expect.IsFalse(success);
        Expect.IsTrue(hit is null);
        Expect.IsTrue(frame is null);
        Expect.AreEqual("Probe hit not found", error);
    }

    [Test]
    public static void ResolveFrameFailsWithFrameNotFoundForAnOutOfRangeIndex()
    {
        var capturedHit = MakeHit(frames: [MakeFrame()]);

        var success = ProbeRouteResolver.ResolveFrame(
            [capturedHit],
            capturedHit.DedupeKey,
            "1",
            out _,
            out var frame,
            out var error
        );

        Expect.IsFalse(success);
        Expect.IsTrue(frame is null);
        Expect.AreEqual("Frame not found", error);
    }

    [Test]
    public static void ResolveFrameReturnsTheFrameAtTheGivenIndex()
    {
        var first = MakeFrame();
        var second = MakeFrame();
        var capturedHit = MakeHit(frames: [first, second]);

        var success = ProbeRouteResolver.ResolveFrame(
            [capturedHit],
            capturedHit.DedupeKey,
            "1",
            out var hit,
            out var frame,
            out var error
        );

        Expect.IsTrue(success);
        Expect.IsTrue(error is null);
        Expect.IsTrue(ReferenceEquals(hit, capturedHit));
        Expect.IsTrue(ReferenceEquals(frame, second));
    }

    [Test]
    public static void FindHitAlsoFindsAnEntryByItsCodeIgnoringCase()
    {
        var hit = MakeHit();

        var result = ProbeRouteResolver.FindHit(
            [MakeHit("b"), hit],
            string.Concat(hit.Code.Select(char.ToLowerInvariant))
        );

        Expect.IsTrue(ReferenceEquals(result, hit));
    }
}
