#if v1_7_OR_GREATER
using DevTools.Testing;

namespace DebugAssistance.Tests.Capture;

[TestFixture(TestType.MainMenu)]
internal sealed class StackTraceCapturePatchTests
{
    private const string ExceptionText = "StackTraceCapturePatchTests exception";

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ThrowTestException() => throw new InvalidOperationException(ExceptionText);

    [Test]
    [ErrorsAllowed(ExceptionText)]
    public static void ALoggedExceptionIsCapturedFromItsLiveFrames()
    {
        try
        {
            ThrowTestException();
        }
        catch (InvalidOperationException ex)
        {
            Log.Error($"Caught: {ex}");
        }

        var captured = DebugAssistanceMod
            .CaptureStore.Snapshot()
            .First(error => error.Message == ExceptionText);
        Expect.AreEqual(nameof(ThrowTestException), captured.Frames[0].MethodName);
        Expect.IsTrue(captured.Frames[0].IlOffset is not null);
    }
}
#endif
