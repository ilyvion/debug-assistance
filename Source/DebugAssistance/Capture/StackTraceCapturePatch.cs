using System.Diagnostics;

namespace DebugAssistance.Capture;

// Captures pristine frames from the live Exception at the point its stack trace text is rendered,
// before HarmonyMod (a soft dependency, not referenced by type) has a chance to collapse a repeat
// occurrence into a frame-free "Duplicate stacktrace" placeholder.
#if v1_7_OR_GREATER
// On CoreCLR, Exception.ToString() renders through the virtual Exception.StackTrace getter, which
// calls StackTrace.ToString(TraceFormat) — the method HarmonyMod postfixes to enhance the text —
// so this prefix always runs ahead of it. The getter's private GetStackTrace() helper gets inlined
// into it, so a patch on that helper never runs.
[HarmonyPatch(typeof(Exception), nameof(Exception.StackTrace), MethodType.Getter)]
#else
// AppDomain.CurrentDomain.FirstChanceException does not fire in RimWorld's embedded Mono runtime
// (confirmed empirically), so this patches the same method HarmonyMod itself patches to render
// stack trace text: System.Environment.GetStackTrace(Exception, bool). HarmonyPriority.First plus
// HarmonyBefore guarantee this prefix runs ahead of HarmonyMod's own patch on that method.
[HarmonyPatch(typeof(Environment), "GetStackTrace")]
[HarmonyPriority(Priority.First)]
[HarmonyBefore("net.pardeike.rimworld.lib.harmony")]
#endif
internal static class StackTraceCapturePatch
{
    private static RawCaptureRingBuffer? _ringBuffer;

    internal static void Initialize(RawCaptureRingBuffer ringBuffer) => _ringBuffer = ringBuffer;

#pragma warning disable IDE0051 // Used by reflection
#if v1_7_OR_GREATER
    private static void Prefix(Exception __instance)
    {
        var e = __instance;
#else
    private static void Prefix(Exception e)
    {
#endif
        if (e is null || _ringBuffer is null)
        {
            return;
        }

        var stackTrace = new StackTrace(e, fNeedFileInfo: true);
        var frames = stackTrace.GetFrames();
        if (frames is null)
        {
            return;
        }

        var innerCauses = new List<RawExceptionCause>();
        for (var inner = e.InnerException; inner is not null; inner = inner.InnerException)
        {
            var innerTrace = new StackTrace(inner, fNeedFileInfo: true);
            innerCauses.Add(
                new RawExceptionCause(
                    inner.GetType().FullName ?? inner.GetType().Name,
                    inner.Message,
                    innerTrace.GetFrames() ?? [],
                    StackTraceText.Render(innerTrace)
                )
            );
        }

        _ringBuffer.Store(
            new RawCapture(
                e.GetType().FullName ?? e.GetType().Name,
                e.Message,
                frames,
                StackTraceText.Render(stackTrace),
                DateTime.UtcNow,
                innerCauses
            )
        );
    }
#pragma warning restore IDE0051
}
