using DebugAssistance.Capture;
using DevTools.Testing;

namespace DebugAssistance.Tests.Capture;

[TestFixture(TestType.MainMenu)]
internal sealed class LogTraceParserTests
{
    [Test]
    public static void ParseExtractsErrorTypeAndMessageFromAContextuallyWrappedHeader()
    {
        var logText =
            "Exception ticking Pawn Bob: System.NullReferenceException: "
            + "Object reference not set to an instance of an object\n"
            + "  at Foo.Bar () [0x00000] in <b4d967f0d45a413fbb0223eefee4f2ae>:0";

        var parsed = LogTraceParser.Parse(logText);

        Expect.AreEqual("System.NullReferenceException", parsed.ErrorTypeName);
        Expect.AreEqual("Object reference not set to an instance of an object", parsed.Message);
    }

    // A shipped-PDB file:line, still just display metadata.
    [Test]
    public static void ParseExtractsFileAndLineWhenAShippedPdbLocationIsPresent()
    {
        var logText =
            "System.Exception: boom\n"
            + "  at foo.Patch_PawnGenerator_GenerateNewPawnInternal.Postfix "
            + "(RimWorld.Pawn pawn) [0x00000] in /foo/Harmony/Patch_PawnGenerator.cs:33";

        var parsed = LogTraceParser.Parse(logText);

        Expect.AreEqual(1, parsed.Frames.Count);
        var frame = parsed.Frames[0];
        Expect.AreEqual("foo.Patch_PawnGenerator_GenerateNewPawnInternal", frame.DeclaringTypeName);
        Expect.AreEqual("Postfix", frame.MethodName);
        Expect.AreEqual("/foo/Harmony/Patch_PawnGenerator.cs", frame.FileName);
        Expect.AreEqual(33, frame.LineNumber!.Value);
    }

    // Method + IL offset only, no usable file:line — the module-GUID form must not be mistaken
    // for a real path.
    [Test]
    public static void ParseLeavesFileAndLineNullWhenOnlyAModuleGuidLocationIsPresent()
    {
        var logText =
            "System.Exception: boom\n"
            + "  at RimWorld.PawnGroupKindWorker_Normal.GeneratePawns "
            + "(RimWorld.PawnGroupMakerParms parms) [0x002d1] in <b4d967f0d45a413fbb0223eefee4f2ae>:0";

        var parsed = LogTraceParser.Parse(logText);

        Expect.AreEqual(1, parsed.Frames.Count);
        var frame = parsed.Frames[0];
        Expect.AreEqual("RimWorld.PawnGroupKindWorker_Normal", frame.DeclaringTypeName);
        Expect.AreEqual("GeneratePawns", frame.MethodName);
        Expect.IsTrue(frame.FileName is null);
        Expect.IsTrue(frame.LineNumber is null);
    }

    // Plain .NET-style location text ("in file:line 45"), as seen when HarmonyMod's
    // noStacktraceEnhancing setting is on.
    [Test]
    public static void ParseHandlesPlainClrStyleLocationsWithALineKeyword()
    {
        var logText =
            "System.InvalidOperationException: Collection was modified\n"
            + "   at Verse.TickList.Tick() in C:\\Verse\\TickList.cs:line 45";

        var parsed = LogTraceParser.Parse(logText);

        Expect.AreEqual(1, parsed.Frames.Count);
        var frame = parsed.Frames[0];
        Expect.AreEqual("Verse.TickList", frame.DeclaringTypeName);
        Expect.AreEqual("Tick", frame.MethodName);
        Expect.AreEqual("C:\\Verse\\TickList.cs", frame.FileName);
        Expect.AreEqual(45, frame.LineNumber!.Value);
    }

    // The inspector falls back to displaying this when a frame has no file:line info at all.
    [Test]
    public static void ParseExtractsTheIlOffsetFromTheBracketedHexValue()
    {
        var logText =
            "System.Exception: boom\n"
            + "  at RimWorld.PawnGroupKindWorker_Normal.GeneratePawns "
            + "(RimWorld.PawnGroupMakerParms parms) [0x002d1] in <b4d967f0d45a413fbb0223eefee4f2ae>:0";

        var parsed = LogTraceParser.Parse(logText);

        Expect.AreEqual(1, parsed.Frames.Count);
        Expect.AreEqual(0x2d1, parsed.Frames[0].IlOffset!.Value);
    }

    [Test]
    public static void ParseHandlesMultipleFrameLinesInOrder()
    {
        var logText =
            "System.Exception: boom\n"
            + "  at Foo.Inner () [0x00000] in <guid>:0\n"
            + "  at Foo.Outer () [0x00010] in <guid>:0";

        var parsed = LogTraceParser.Parse(logText);

        Expect.AreEqual(2, parsed.Frames.Count);
        Expect.AreEqual("Inner", parsed.Frames[0].MethodName);
        Expect.AreEqual("Outer", parsed.Frames[1].MethodName);
    }

    [Test]
    public static void ParseDegradesGracefullyWhenNoRecognizableHeaderOrFramesArePresent()
    {
        var logText = "[Ref 1A2B3C4D] Duplicate stacktrace, see ref for original";

        var parsed = LogTraceParser.Parse(logText);

        Expect.AreEqual("", parsed.ErrorTypeName);
        Expect.IsEmpty(parsed.Frames);
    }

    [Test]
    public static void ParseHarmonyRefHashExtractsTheHexHashFromAnEnhancedFirstSighting()
    {
        var logText =
            "[Ref 1A2B3C4D]\nSystem.NullReferenceException: boom\n"
            + "  at Foo.Bar () [0x00000] in <guid>:0";

        var hash = LogTraceParser.ParseHarmonyRefHash(logText);

        Expect.AreEqual(0x1A2B3C4D, hash!.Value);
    }

    [Test]
    public static void ParseHarmonyRefHashExtractsTheHexHashFromACollapsedDuplicate()
    {
        var hash = LogTraceParser.ParseHarmonyRefHash(
            "[Ref 1A2B3C4D] Duplicate stacktrace, see ref for original"
        );

        Expect.AreEqual(0x1A2B3C4D, hash!.Value);
    }

    [Test]
    public static void ParseHarmonyRefHashReturnsNullWhenNoRefPrefixIsPresent()
    {
        var hash = LogTraceParser.ParseHarmonyRefHash("System.Exception: boom");

        Expect.IsTrue(hash is null);
    }

    [Test]
    public static void ParseHarmonyRefHashDoesNotThrowWhenTheHexRunExceedsIntWidth()
    {
        var hash = LogTraceParser.ParseHarmonyRefHash("[Ref 1A2B3C4D5E] boom");

        Expect.IsTrue(hash is null);
    }

    [Test]
    public static void IsCollapsedDuplicateDetectsHarmonyModsPlaceholderText() =>
        Expect.IsTrue(
            LogTraceParser.IsCollapsedDuplicate(
                "[Ref 1A2B3C4D] Duplicate stacktrace, see ref for original"
            )
        );

    [Test]
    public static void IsCollapsedDuplicateIsFalseForARegularStackTrace() =>
        Expect.IsFalse(
            LogTraceParser.IsCollapsedDuplicate(
                "System.Exception: boom\n  at Foo.Bar () [0x00000] in <guid>:0"
            )
        );
}
