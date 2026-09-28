using System.Text;
using DebugAssistance.Decompilation;
using DebugAssistance.Web;
using DebugAssistance.Web.Dtos;

namespace DebugAssistance.Mcp;

// Every tool McpEndpoint's server offers, gathered from the per-area tool classes.
internal static class McpTools
{
    internal static IReadOnlyList<McpTool> All { get; } =
    [.. McpCaptureTools.Tools(), .. McpHotPatchTools.Tools(), .. McpLogTools.Tools()];

    internal const string HighlightMarker = "  // <<< executing here";

    // A decompiled method as tool text: its source assembly as a leading comment, and the line the
    // frame was executing (when known) marked with HighlightMarker.
    internal static McpToolResult Decompiled(DecompiledMethod result)
    {
        if (!result.Succeeded)
        {
            throw new McpToolException(result.Error!);
        }

        var sb = new StringBuilder();
        if (result.AssemblyPath is { } assemblyPath)
        {
            _ = sb.AppendLine($"// Assembly: {assemblyPath}");
        }

        var lines = result.Code!.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            _ = sb.Append(lines[i]);
            if (result.HighlightLine == i + 1)
            {
                _ = sb.Append(HighlightMarker);
            }
            _ = sb.AppendLine();
        }
        return new McpToolResult(sb.ToString());
    }

    internal static MethodBase ResolveMethod(MethodRefDto method, string what) =>
        HotPatchEndpoints.ResolveMethod(
            HotPatchEndpoints.ResolveAssemblyByFullName(method.AssemblyFullName),
            method.MetadataToken
        ) ?? throw new McpToolException($"The {what} could not be resolved");

    internal static int Limit(McpArgs args, int defaultLimit, int maxLimit) =>
        args.OptionalInt("limit") is { } limit
            ? Math.Max(1, Math.Min(limit, maxLimit))
            : defaultLimit;
}
