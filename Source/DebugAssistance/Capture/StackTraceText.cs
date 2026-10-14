using System.Diagnostics;
#if v1_7_OR_GREATER
using System.Text;
#endif

namespace DebugAssistance.Capture;

// Renders a StackTrace as the runtime's own one-line-per-frame text, the format
// LiveStackFrameBuilder pairs against its frames by index.
internal static class StackTraceText
{
#if v1_7_OR_GREATER
    private static readonly Type? TraceFormatType = AccessTools.Inner(
        typeof(StackTrace),
        "TraceFormat"
    );

    // HarmonyMod postfixes StackTrace.ToString(TraceFormat) to add a "[Ref ...]" line and the
    // patches on each frame's method; the internal overload it delegates to renders without them.
    private static readonly MethodInfo? RenderMethod = TraceFormatType is null
        ? null
        : AccessTools.Method(
            typeof(StackTrace),
            "ToString",
            [TraceFormatType, typeof(StringBuilder)]
        );

    private static readonly object? TrailingNewLine = TraceFormatType is null
        ? null
        : Enum.Parse(TraceFormatType, "TrailingNewLine");

    internal static string Render(StackTrace stackTrace)
    {
        if (RenderMethod is null || TrailingNewLine is null)
        {
            return stackTrace.ToString();
        }

        var sb = new StringBuilder(256);
        _ = RenderMethod.Invoke(stackTrace, [TrailingNewLine, sb]);
        return sb.ToString();
    }
#else
    internal static string Render(StackTrace stackTrace) => stackTrace.ToString();
#endif
}
