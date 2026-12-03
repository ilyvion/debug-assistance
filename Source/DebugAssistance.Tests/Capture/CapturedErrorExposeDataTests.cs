using DebugAssistance.Capture;
using DevTools.Testing;

namespace DebugAssistance.Tests.Capture;

// Round-trips CapturedError/CapturedStackFrame's IExposable implementation through a real
// Scribe save/load cycle, using ilyvion.Laboratory's CustomStream Scribe helpers so no on-disk
// save file is needed (see CustomStreamScribeSaver/CustomStreamReaderScribeLoader) — actual file
// I/O (CaptureFileIO, GetSavedFilesList, the mod-mismatch confirmation dialog) stays a manual
// verification item.
[TestFixture(TestType.MainMenu)]
internal sealed class CapturedErrorExposeDataTests
{
    // Scribe's save/load lifecycle closes whatever stream it was handed; wrapping it makes the
    // underlying MemoryStream survive so it can still be read back afterwards.
    private sealed class NonClosingStream(Stream inner) : Stream
    {
        public override bool CanRead => inner.CanRead;
        public override bool CanSeek => inner.CanSeek;
        public override bool CanWrite => inner.CanWrite;
        public override long Length => inner.Length;

        public override long Position
        {
            get => inner.Position;
            set => inner.Position = value;
        }

        public override void Flush() => inner.Flush();

        public override int Read(byte[] buffer, int offset, int count) =>
            inner.Read(buffer, offset, count);

        public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);

        public override void SetLength(long value) => inner.SetLength(value);

        public override void Write(byte[] buffer, int offset, int count) =>
            inner.Write(buffer, offset, count);
    }

    // Exercises the same ExposeData wiring real save/load uses
    // (Scribe_Collections.Look(ref list, "exceptions", LookMode.Deep)), just against an
    // in-memory stream instead of a file path.
    private sealed class CaptureListHarness : IExposable
    {
        public List<CapturedError> Errors = [];

        public void ExposeData() =>
            Scribe_Collections.Look(ref Errors, "exceptions", LookMode.Deep);
    }

    private static void RoundTrip<T>(T saveTarget, T loadTarget)
        where T : IExposable
    {
        using var memory = new MemoryStream();
        using (var nonClosing = new NonClosingStream(memory))
        {
            CustomStreamScribeSaver.InitSaving(nonClosing, "root");
            try
            {
                saveTarget.ExposeData();
                Scribe.saver.FinalizeSaving();
            }
            finally
            {
                if (Scribe.mode != LoadSaveMode.Inactive)
                {
                    Scribe.ForceStop();
                }
            }
        }

        memory.Position = 0;
        using (var reader = new StreamReader(memory))
        {
            CustomStreamReaderScribeLoader.InitLoading(reader);
        }
        try
        {
            Scribe.loader.curParent = loadTarget;
            loadTarget.ExposeData();
            Scribe.loader.FinalizeLoading();
        }
        finally
        {
            if (Scribe.mode != LoadSaveMode.Inactive)
            {
                Scribe.ForceStop();
            }
        }
    }

    [Test]
    public static void SaveThenLoadRoundTripsAllExposedFields()
    {
        var frame = new CapturedStackFrame(
            "at Foo.Bar() in Foo.cs:12",
            "Foo",
            "Bar",
            "Foo.cs",
            12,
            columnNumber: 5,
            ilOffset: 0x1F
        )
        {
            ResolvedModName = "Some Mod",
            ResolvedAssemblyShortName = "SomeMod.dll",
        };
        frame.SetPatches([
            new CapturedPatchFrame(
                "some.mod.id",
                "prefix",
                typeof(object).GetMethod("ToString").OrThrow()
            ),
        ]);
        var original = new CapturedError(
            "System.NullReferenceException",
            "Object reference not set",
            "at Foo.Bar() in Foo.cs:12",
            [frame],
            new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc)
        )
        {
            HarmonyRefHash = 0xABCD,
        };
        original.RecordOccurrence(new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc));

        var saveHarness = new CaptureListHarness { Errors = [original] };
        var loadHarness = new CaptureListHarness();

        RoundTrip(saveHarness, loadHarness);

        Expect.AreEqual(1, loadHarness.Errors.Count);
        var roundTripped = loadHarness.Errors[0];
        Expect.AreEqual(original.ErrorTypeName, roundTripped.ErrorTypeName);
        Expect.AreEqual(original.Message, roundTripped.Message);
        Expect.AreEqual(original.RawStackTrace, roundTripped.RawStackTrace);
        Expect.AreEqual(original.DedupeKey, roundTripped.DedupeKey);
        Expect.AreEqual(original.Code, roundTripped.Code);
        Expect.AreEqual(original.FirstSeen, roundTripped.FirstSeen);
        Expect.AreEqual(original.LastSeen, roundTripped.LastSeen);
        Expect.AreEqual(original.OccurrenceCount, roundTripped.OccurrenceCount);
        Expect.AreEqual(original.HarmonyRefHash, roundTripped.HarmonyRefHash);
        Expect.IsEmpty(roundTripped.InnerCauses);

        Expect.AreEqual(1, roundTripped.Frames.Count);
        var roundTrippedFrame = roundTripped.Frames[0];
        Expect.AreEqual(frame.RawText, roundTrippedFrame.RawText);
        Expect.AreEqual(frame.DeclaringTypeName, roundTrippedFrame.DeclaringTypeName);
        Expect.AreEqual(frame.MethodName, roundTrippedFrame.MethodName);
        Expect.AreEqual(frame.FileName, roundTrippedFrame.FileName);
        Expect.AreEqual(frame.LineNumber, roundTrippedFrame.LineNumber);
        Expect.AreEqual(frame.ColumnNumber, roundTrippedFrame.ColumnNumber);
        Expect.AreEqual(frame.IlOffset, roundTrippedFrame.IlOffset);
        Expect.AreEqual(frame.ResolvedModName, roundTrippedFrame.ResolvedModName);
        Expect.AreEqual(
            frame.ResolvedAssemblyShortName,
            roundTrippedFrame.ResolvedAssemblyShortName
        );
        // Never Scribed — Type/MethodBase/Assembly must not be persisted directly. Must stay
        // absent after a load.
        Expect.IsTrue(roundTrippedFrame.Method is null);
        Expect.IsTrue(roundTrippedFrame.Assembly is null);

        Expect.AreEqual(1, roundTrippedFrame.Patches.Count);
        var roundTrippedPatch = roundTrippedFrame.Patches[0];
        var originalPatch = frame.Patches[0];
        Expect.AreEqual(originalPatch.OwnerModId, roundTrippedPatch.OwnerModId);
        Expect.AreEqual(originalPatch.PatchKind, roundTrippedPatch.PatchKind);
        Expect.AreEqual(originalPatch.DeclaringTypeName, roundTrippedPatch.DeclaringTypeName);
        Expect.AreEqual(originalPatch.MethodName, roundTrippedPatch.MethodName);
        // Never Scribed, same rule as the frame's own Method/Assembly.
        Expect.IsTrue(roundTrippedPatch.Method is null);
    }

    [Test]
    public static void SaveThenLoadRoundTripsAnEmptyErrorList()
    {
        var saveHarness = new CaptureListHarness();
        var loadHarness = new CaptureListHarness();

        RoundTrip(saveHarness, loadHarness);

        Expect.IsEmpty(loadHarness.Errors);
    }

    [Test]
    public static void SaveThenLoadRoundTripsInnerCauses()
    {
        var causeFrame = new CapturedStackFrame(
            "at Inner.Method() in Inner.cs:7",
            "Inner",
            "Method",
            "Inner.cs",
            7
        );
        var cause = new CapturedExceptionCause(
            "System.Exception",
            "the real error",
            "at Inner.Method() in Inner.cs:7",
            [causeFrame]
        );
        var original = new CapturedError(
            "System.Reflection.TargetInvocationException",
            "Exception has been thrown by the target of an invocation.",
            "at Outer.Method()",
            [],
            new DateTime(2026, 1, 1),
            [cause]
        );

        var saveHarness = new CaptureListHarness { Errors = [original] };
        var loadHarness = new CaptureListHarness();

        RoundTrip(saveHarness, loadHarness);

        Expect.AreEqual(1, loadHarness.Errors.Count);
        var roundTripped = loadHarness.Errors[0];
        Expect.AreEqual(original.DedupeKey, roundTripped.DedupeKey);
        Expect.AreEqual(1, roundTripped.InnerCauses.Count);
        var roundTrippedCause = roundTripped.InnerCauses[0];
        Expect.AreEqual(cause.ErrorTypeName, roundTrippedCause.ErrorTypeName);
        Expect.AreEqual(cause.Message, roundTrippedCause.Message);
        Expect.AreEqual(cause.RawStackTrace, roundTrippedCause.RawStackTrace);
        Expect.AreEqual(1, roundTrippedCause.Frames.Count);
        Expect.AreEqual(causeFrame.RawText, roundTrippedCause.Frames[0].RawText);
        Expect.AreEqual(
            causeFrame.DeclaringTypeName,
            roundTrippedCause.Frames[0].DeclaringTypeName
        );
    }

    [Test]
    public static void SaveThenLoadRoundTripsAnErrorWithNoFrames()
    {
        var original = new CapturedError(
            "System.Exception",
            "message",
            "trace",
            [],
            new DateTime(2026, 1, 1)
        );
        var saveHarness = new CaptureListHarness { Errors = [original] };
        var loadHarness = new CaptureListHarness();

        RoundTrip(saveHarness, loadHarness);

        Expect.AreEqual(1, loadHarness.Errors.Count);
        Expect.IsEmpty(loadHarness.Errors[0].Frames);
    }
}
