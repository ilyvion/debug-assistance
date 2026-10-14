#if v1_7_OR_GREATER
using System.Diagnostics;

namespace DebugAssistance.Capture;

// On 1.7, Verse.Log.Error/Warning/Message hand their text to the engine's Brutal.Logging.LogCategory,
// whose pipeline raises Application.logMessageReceivedThreaded on the logging thread; Verse.Log's
// own Notify_LogMessageReceived handler for it is the earliest point that sees the message while the
// caller's stack is still live, so this is the error capture point for these calls.
[HarmonyPatch]
[HarmonyPriority(Priority.First)]
internal static class LogNotifyCapturePatch
{
    private const string LogCategoryTypeName = "Brutal.Logging.LogCategory";

#pragma warning disable IDE0051 // Used by reflection
    private static MethodInfo TargetMethod() =>
        AccessTools.Method(typeof(Log), "Notify_LogMessageReceived");

    private static void Prefix(string text, LogType type)
    {
        if (type is LogType.Log or LogType.Warning)
        {
            return;
        }

        LogMessageEnqueueCapturePatch.CaptureError(text, CaptureCallSite());
    }
#pragma warning restore IDE0051

    private static (StackFrame[] Frames, string RawText)? CaptureCallSite()
    {
        var frames = new StackTrace(2, fNeedFileInfo: true).GetFrames();
        return SkipLoggingPipelineFrames(frames) is { } liveFrames
            ? (liveFrames, StackTraceText.Render(new StackTrace(liveFrames)))
            : null;
    }

    // Everything up to and including the outermost LogCategory frame is the engine's logging
    // pipeline; Verse.Log's own methods sit directly beneath it. Null when no LogCategory frame is
    // found, since the call site then can't be told apart from the pipeline.
    internal static StackFrame[]? SkipLoggingPipelineFrames(StackFrame[] frames)
    {
        var lastPipelineFrame = Array.FindLastIndex(
            frames,
            frame => frame.GetMethod()?.DeclaringType?.FullName == LogCategoryTypeName
        );
        return lastPipelineFrame < 0
            ? null
            : ExtractStackTraceCapturePatch.SkipLoggingChainFrames(
                frames[(lastPipelineFrame + 1)..]
            );
    }
}
#endif
