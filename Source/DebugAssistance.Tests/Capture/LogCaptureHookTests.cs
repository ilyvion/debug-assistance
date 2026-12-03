using System.Diagnostics;
using DebugAssistance.Capture;
using DevTools.Testing;

namespace DebugAssistance.Tests.Capture;

[TestFixture(TestType.MainMenu)]
internal sealed class LogCaptureHookTests
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ThrowProbeException() =>
        throw new InvalidOperationException("LogCaptureHookTests probe exception");

    // Mirrors StackTraceCapturePatch.Prefix: builds a RawCapture from a real, live exception's
    // StackTrace, plus a log condition string RawCaptureCorrelator will match it against (it
    // matches by substring, mirroring how RimWorld wraps ex.ToString() in a contextual prefix
    // before it reaches the log).
    private static (RawCapture Capture, string ConditionText) MakeCorrelatedCapture()
    {
        Exception exception;
        StackTrace stackTrace;
        try
        {
            ThrowProbeException();
            throw new InvalidOperationException("unreachable");
        }
        catch (InvalidOperationException ex)
        {
            exception = ex;
            stackTrace = new StackTrace(ex, fNeedFileInfo: true);
        }

        var rawText = stackTrace.ToString();
        var capture = new RawCapture(
            exception.GetType().FullName.OrThrow(),
            exception.Message,
            stackTrace.GetFrames() ?? [],
            rawText,
            DateTime.UtcNow
        );
        var conditionText =
            $"Exception ticking thing: {capture.ErrorTypeName}: {capture.Message}\n{rawText}";
        return (capture, conditionText);
    }

    [Test]
    public static void UsesTheLiveStackTraceTextRatherThanPerFrameToStringForACorrelatedCapture()
    {
        var (capture, conditionText) = MakeCorrelatedCapture();
        var ringBuffer = new RawCaptureRingBuffer();
        ringBuffer.Store(capture);
        var store = new CaptureStore();

        LogCaptureHook.Handle(store, ringBuffer, conditionText, "", LogType.Exception);

        var snapshot = store.Snapshot();
        Expect.AreEqual(1, snapshot.Count);
        var result = snapshot[0];

        // capture.RawText is StackTrace.ToString() — what Environment.GetStackTrace(Exception,
        // bool) itself returns, matching the game's own log text — so the whole captured
        // exception's raw trace, and each frame's own raw text, must come from splitting that
        // string rather than reformatting via StackFrame.ToString(), which renders the
        // differently-styled "<method> at offset <n> in file:line:column <file>:<line>:<col>".
        Expect.AreEqual(capture.RawText, result.RawStackTrace);

        var expectedLines = capture
            .RawText.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Split('\n')
            .Where(line => line.Length > 0)
            .ToArray();
        Expect.AreEqual(expectedLines.Length, result.Frames.Count);
        Expect.AreEqual(expectedLines[0], result.Frames[0].RawText);
        Expect.IsFalse(result.Frames[0].RawText.Contains(" at offset ", StringComparison.Ordinal));
    }

    // Mirrors StackTraceCapturePatch.Prefix's InnerException walk: builds a RawCapture for a
    // TargetInvocationException wrapping a real InvalidOperationException, the same shape as
    // Harmony's HarmonyException wrapping a failed TargetMethod() (see the reported real-world
    // case this fixes).
    private static (RawCapture Capture, string ConditionText) MakeCorrelatedCaptureWithInnerCause()
    {
        Exception outer;
        StackTrace outerTrace;
        Exception inner = null!;
        StackTrace innerTrace = null!;
        try
        {
            try
            {
                ThrowProbeException();
                throw new InvalidOperationException("unreachable");
            }
            catch (InvalidOperationException innerEx)
            {
                inner = innerEx;
                innerTrace = new StackTrace(innerEx, fNeedFileInfo: true);
                throw new TargetInvocationException(innerEx);
            }
        }
        catch (TargetInvocationException outerEx)
        {
            outer = outerEx;
            outerTrace = new StackTrace(outerEx, fNeedFileInfo: true);
        }

        var rawText = outerTrace.ToString();
        var capture = new RawCapture(
            outer.GetType().FullName!,
            outer.Message,
            outerTrace.GetFrames() ?? [],
            rawText,
            DateTime.UtcNow,
            [
                new RawExceptionCause(
                    inner.GetType().FullName ?? inner.GetType().Name,
                    inner.Message,
                    innerTrace.GetFrames() ?? [],
                    innerTrace.ToString()
                ),
            ]
        );
        var conditionText =
            $"Exception ticking thing: {capture.ErrorTypeName}: {capture.Message}\n{rawText}";
        return (capture, conditionText);
    }

    [Test]
    public static void CarriesInnerCausesThroughFromARingBufferCorrelatedLiveCapture()
    {
        var (capture, conditionText) = MakeCorrelatedCaptureWithInnerCause();
        var ringBuffer = new RawCaptureRingBuffer();
        ringBuffer.Store(capture);
        var store = new CaptureStore();

        LogCaptureHook.Handle(store, ringBuffer, conditionText, "", LogType.Exception);

        var snapshot = store.Snapshot();
        Expect.AreEqual(1, snapshot.Count);
        var result = snapshot[0];

        Expect.AreEqual(1, result.InnerCauses.Count);
        var cause = result.InnerCauses[0];
        Expect.AreEqual(capture.InnerCauses[0].ErrorTypeName, cause.ErrorTypeName);
        Expect.AreEqual(capture.InnerCauses[0].Message, cause.Message);
        Expect.AreEqual(capture.InnerCauses[0].Frames.Length, cause.Frames.Count);
    }

    [Test]
    public static void DoesNotCaptureWhenCaptureEnabledReturnsFalse()
    {
        var (capture, conditionText) = MakeCorrelatedCapture();
        var ringBuffer = new RawCaptureRingBuffer();
        ringBuffer.Store(capture);
        var store = new CaptureStore();

        LogCaptureHook.Handle(store, ringBuffer, conditionText, "", LogType.Exception, () => false);

        Expect.AreEqual(0, store.Snapshot().Count);
    }

    [Test]
    public static void FallsBackToPerFrameToStringWhenFrameCountDoesNotMatchTheRawTextLineCount()
    {
        var (capture, conditionText) = MakeCorrelatedCapture();
        var mismatched = new RawCapture(
            capture.ErrorTypeName,
            capture.Message,
            capture.Frames,
            "a single unrelated line",
            DateTime.UtcNow
        );
        var ringBuffer = new RawCaptureRingBuffer();
        ringBuffer.Store(mismatched);
        var store = new CaptureStore();

        LogCaptureHook.Handle(store, ringBuffer, conditionText, "", LogType.Exception);

        var snapshot = store.Snapshot();
        Expect.AreEqual(1, snapshot.Count);
        var result = snapshot[0];

        Expect.AreEqual(capture.Frames.Length, result.Frames.Count);
        Expect.AreEqual(capture.Frames[0].ToString(), result.Frames[0].RawText);
    }

    [Test]
    public static void FallsBackToParsingTheConditionWhenNoRawCaptureCorrelatesForAnError()
    {
        var (capture, conditionText) = MakeCorrelatedCapture();
        var ringBuffer = new RawCaptureRingBuffer();
        var store = new CaptureStore();

        LogCaptureHook.Handle(store, ringBuffer, conditionText, "", LogType.Exception);

        var snapshot = store.Snapshot();
        Expect.AreEqual(1, snapshot.Count);
        var result = snapshot[0];

        Expect.AreEqual(capture.ErrorTypeName, result.ErrorTypeName);
        Expect.AreEqual(capture.Frames.Length, result.Frames.Count);
    }

    // Mirrors the real Verse.Log.Error(string) flow: ExtractStackTraceCapturePatch hands its live
    // frame capture to LogCaptureHook.SetPendingFrameCapture just before LogMessageEnqueueCapturePatch
    // calls CaptureFromLogMessage for the same call — no correlation against any log text is
    // involved.
    private static (StackFrame[] Frames, string RawText) MakePendingFrameCapture()
    {
        StackTrace stackTrace;
        try
        {
            ThrowProbeException();
            throw new InvalidOperationException("unreachable");
        }
        catch (InvalidOperationException)
        {
            stackTrace = new StackTrace(0, fNeedFileInfo: true);
        }

        return (stackTrace.GetFrames() ?? [], stackTrace.ToString());
    }

    [Test]
    public static void CapturesAPlainLogErrorUsingThePendingLiveFrameCapture()
    {
        var (frames, rawText) = MakePendingFrameCapture();
        var store = new CaptureStore();
        var ringBuffer = new RawCaptureRingBuffer();

        LogCaptureHook.SetPendingFrameCapture(frames, rawText);
        LogCaptureHook.CaptureFromLogMessage(
            store,
            ringBuffer,
            "XML patch failed to apply (plain capture)"
        );

        var snapshot = store.Snapshot();
        Expect.AreEqual(1, snapshot.Count);
        var result = snapshot[0];

        Expect.AreEqual("", result.ErrorTypeName);
        Expect.AreEqual("XML patch failed to apply (plain capture)", result.Message);
        Expect.AreEqual(rawText, result.RawStackTrace);
        Expect.AreEqual(frames.Length, result.Frames.Count);
    }

    [Test]
    public static void CapturesAPlainLogErrorUsingAnExplicitlyPassedLiveFrameCapture()
    {
        var (frames, rawText) = MakePendingFrameCapture();
        var store = new CaptureStore();
        var ringBuffer = new RawCaptureRingBuffer();

        LogCaptureHook.CaptureFromLogMessage(
            store,
            ringBuffer,
            "XML patch failed to apply (explicit capture)",
            (frames, rawText)
        );

        var snapshot = store.Snapshot();
        Expect.AreEqual(1, snapshot.Count);
        var result = snapshot[0];

        Expect.AreEqual("XML patch failed to apply (explicit capture)", result.Message);
        Expect.AreEqual(rawText, result.RawStackTrace);
        Expect.AreEqual(frames.Length, result.Frames.Count);
    }

    [Test]
    public static void PrefersFramesParsedFromAnEmbeddedErrorOverThePendingLiveCaptureWhenNothingCorrelates()
    {
        var (capture, _) = MakeCorrelatedCapture();
        var (frames, rawText) = MakePendingFrameCapture();
        var store = new CaptureStore();
        var ringBuffer = new RawCaptureRingBuffer();
        var text =
            $"Error doing thing: {capture.ErrorTypeName}: {capture.Message}\n{capture.RawText}";

        LogCaptureHook.SetPendingFrameCapture(frames, rawText);
        LogCaptureHook.CaptureFromLogMessage(store, ringBuffer, text);

        var snapshot = store.Snapshot();
        Expect.AreEqual(1, snapshot.Count);
        var result = snapshot[0];

        Expect.AreEqual(capture.ErrorTypeName, result.ErrorTypeName);
        Expect.AreEqual(capture.Message, result.Message);
        Expect.AreEqual(capture.Frames.Length, result.Frames.Count);
    }

    // Regression test: StackTraceCapturePatch captures a caught exception's pristine type/message/
    // live frames into the ring buffer the moment Log.Error($"...: {ex}") calls ex.ToString() to
    // build its text — this must be preferred over re-parsing that same text, since only the live
    // frames carry Harmony patch info (FrameModResolver.ResolveLiveFrame needs a real StackFrame)
    // and only the pristine message excludes whatever HarmonyMod annotates onto the rendered trace
    // (e.g. a "[Ref ...]" cache-reference tag).
    [Test]
    public static void PrefersARingBufferCorrelatedLiveCaptureOverParsingAnEmbeddedError()
    {
        var (capture, _) = MakeCorrelatedCapture();
        var store = new CaptureStore();
        var ringBuffer = new RawCaptureRingBuffer();
        ringBuffer.Store(capture);
        var text =
            $"Error doing thing: {capture.ErrorTypeName}: {capture.Message} [Ref 1A2B3C]\n{capture.RawText}";

        LogCaptureHook.CaptureFromLogMessage(store, ringBuffer, text);

        var snapshot = store.Snapshot();
        Expect.AreEqual(1, snapshot.Count);
        var result = snapshot[0];

        Expect.AreEqual(capture.ErrorTypeName, result.ErrorTypeName);
        Expect.AreEqual(capture.Message, result.Message);
        Expect.AreEqual(capture.RawText, result.RawStackTrace);
        Expect.AreEqual(capture.Frames.Length, result.Frames.Count);
    }

    // Regression test: two occurrences of the same exception must dedupe into one entry even when
    // HarmonyMod collapses the second occurrence's rendered trace into a frame-free "[Ref ...]
    // Duplicate stacktrace, see ref for original" placeholder — StackTraceCapturePatch's own ring
    // buffer capture (taken ahead of HarmonyMod's patch on the same method) still has the real
    // trace for both, so the dedupe key still matches.
    [Test]
    public static void DedupesACollapsedDuplicateAgainstItsRingBufferCorrelatedOriginal()
    {
        var (capture, _) = MakeCorrelatedCapture();
        var store = new CaptureStore();
        var ringBuffer = new RawCaptureRingBuffer();
        ringBuffer.Store(capture);
        var firstText =
            $"Error doing thing: {capture.ErrorTypeName}: {capture.Message} [Ref 1A2B3C]\n{capture.RawText}";
        var secondText =
            $"Error doing thing: {capture.ErrorTypeName}: {capture.Message} [Ref 1A2B3C] Duplicate stacktrace, see ref for original";

        LogCaptureHook.CaptureFromLogMessage(store, ringBuffer, firstText);
        LogCaptureHook.CaptureFromLogMessage(store, ringBuffer, secondText);

        var snapshot = store.Snapshot();
        Expect.AreEqual(1, snapshot.Count);
        Expect.AreEqual(2, snapshot[0].OccurrenceCount);
    }

    [Test]
    public static void CapturesAPlainLogErrorWithNoFramesWhenNothingIsPending()
    {
        var store = new CaptureStore();
        var ringBuffer = new RawCaptureRingBuffer();

        LogCaptureHook.CaptureFromLogMessage(
            store,
            ringBuffer,
            "XML patch failed to apply (no pending)"
        );

        var snapshot = store.Snapshot();
        Expect.AreEqual(1, snapshot.Count);
        var result = snapshot[0];

        Expect.AreEqual("XML patch failed to apply (no pending)", result.Message);
        Expect.AreEqual(0, result.Frames.Count);
    }

    [Test]
    public static void DoesNotCaptureAnEnqueuedMessageWhenCaptureEnabledReturnsFalse()
    {
        var store = new CaptureStore();
        var ringBuffer = new RawCaptureRingBuffer();

        LogCaptureHook.CaptureFromLogMessage(
            store,
            ringBuffer,
            "XML patch failed to apply (disabled)",
            () => false
        );

        Expect.AreEqual(0, store.Snapshot().Count);
    }

    [Test]
    public static void HandleSkipsAnErrorAlreadyCapturedViaCaptureFromLogMessage()
    {
        var store = new CaptureStore();
        var ringBuffer = new RawCaptureRingBuffer();
        const string text = "XML patch failed to apply (enqueue then handle)";

        LogCaptureHook.CaptureFromLogMessage(store, ringBuffer, text);
        LogCaptureHook.Handle(store, ringBuffer, text, "", LogType.Error);

        // Debug.LogError(text) fires unconditionally right after LogMessageQueue.Enqueue for this
        // same call, which is what Handle observes here — it must not turn into a second entry.
        Expect.AreEqual(1, store.Snapshot().Count);
    }

    [Test]
    public static void HandleStillCapturesAnUnenqueuedErrorWhenIgnoringUnityOnlyErrorsIsDisabled()
    {
        var store = new CaptureStore();
        var ringBuffer = new RawCaptureRingBuffer();

        LogCaptureHook.Handle(
            store,
            ringBuffer,
            "some other mod's raw Debug.LogError",
            "",
            LogType.Error,
            ignoreUnityOnlyErrors: () => false
        );

        Expect.AreEqual(1, store.Snapshot().Count);
    }

    // An Error that never went through Verse.LogMessageQueue.Enqueue (so never got marked handled
    // above) never came from Verse.Log - either Unity itself logged it directly (e.g. its texture
    // compression warning) or a mod called UnityEngine.Debug.LogError instead of Verse.Log. Both
    // are filtered by default, since there's no legitimate reason for the latter.
    [Test]
    public static void IgnoresAnUnenqueuedErrorByDefault()
    {
        var store = new CaptureStore();
        var ringBuffer = new RawCaptureRingBuffer();

        LogCaptureHook.Handle(
            store,
            ringBuffer,
            "Texture '' has dimensions (58 x 58) which are not multiples of 4. Compress will not work.",
            "",
            LogType.Error
        );

        Expect.AreEqual(0, store.Snapshot().Count);
    }
}
