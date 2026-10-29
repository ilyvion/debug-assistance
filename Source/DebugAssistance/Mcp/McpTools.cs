using System.Text;
using DebugAssistance.Decompilation;
using DebugAssistance.PromptGeneration;
using DebugAssistance.Web;
using DebugAssistance.Web.Dtos;

namespace DebugAssistance.Mcp;

// Every tool McpEndpoint's server offers, gathered from the per-area tool classes.
internal static class McpTools
{
    internal static IReadOnlyList<McpTool> All { get; } =
    [
        .. McpCaptureTools.Tools(),
        .. McpHotPatchTools.Tools(),
        .. McpLogTools.Tools(),
        .. McpGameSettingTools.Tools(),
    ];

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
            _ = sb.AppendLine("// Assembly: " + assemblyPath);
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

    // Under a Flatpak sandbox, a handler whose result (or error) also gets FlatpakSandbox.TmpNote
    // when any of the named path arguments is under /tmp.
    internal static Func<McpArgs, McpToolResult> NotingSandboxTmp(
        Func<McpArgs, McpToolResult> handler,
        params string[] pathArguments
    ) =>
        args =>
            FlatpakSandbox.IsCurrent
            && pathArguments.Any(name =>
                args.OptionalString(name) is { } path && FlatpakSandbox.IsUnderTmp(path)
            )
                ? WithNote(
                    () => handler(args),
                    FlatpakSandbox.TmpNote(
                        FlatpakSandbox.HostTmpPath,
                        DebugAssistanceMod.Settings.Port.Value
                    )
                )
                : handler(args);

    internal static McpToolResult WithNote(Func<McpToolResult> call, string note)
    {
        McpToolResult result;
        try
        {
            result = call();
        }
        catch (McpToolException e)
        {
            throw new McpToolException($"{e.Message}\n\n{note}", e);
        }
        return result with { Text = $"{result.Text}\n\n{note}" };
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
