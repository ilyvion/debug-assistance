#if v1_7_OR_GREATER
using System.Diagnostics;
using DebugAssistance.Capture;
using DevTools.Testing;

namespace DebugAssistance.Tests.Capture;

[TestFixture(TestType.MainMenu)]
internal sealed class LogNotifyCapturePatchTests
{
    [Test]
    public static void SkipLoggingPipelineFramesIsNullWithoutALogCategoryFrame()
    {
        var frames = new StackTrace(0, fNeedFileInfo: false).GetFrames();

        Expect.IsTrue(LogNotifyCapturePatch.SkipLoggingPipelineFrames(frames) is null);
    }

    private const string PlainErrorText = "LogNotifyCapturePatchTests plain error";

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void LogPlainError() => Log.Error(PlainErrorText);

    [Test]
    [ErrorsAllowed(PlainErrorText)]
    public static void APlainLogErrorIsCapturedWithItsCallerAsTheFirstFrame()
    {
        LogPlainError();

        var captured = DebugAssistanceMod
            .CaptureStore.Snapshot()
            .First(error => error.Message == PlainErrorText);
        Expect.AreEqual(nameof(LogPlainError), captured.Frames[0].MethodName);
    }
}
#endif
