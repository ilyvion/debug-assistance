using DebugAssistance.Capture;
using DebugAssistance.Decompilation;
using DebugAssistance.Probes;
using DebugAssistance.Web;
using DebugAssistance.Web.Dtos;
using static DebugAssistance.Mcp.McpSchema;

namespace DebugAssistance.Mcp;

// Tools for captured errors, probes and the probe hits they capture, and decompiling their stack
// frames -- the MCP counterparts of the Errors and Probes pages.
internal static class McpCaptureTools
{
    private const string ErrorIdDescription =
        "The error's code (e.g. K7Q2XM), as shown in the web UI or returned by list_errors.";
    private const string ProbeHitIdDescription =
        "The probe hit's code (e.g. K7Q2XM), as shown in the web UI or returned by list_probe_hits.";
    private const string FrameIndexDescription = "The stack frame's index, 0 being the innermost.";
    private const string CauseIndexDescription =
        "Which of the error's innerCauses the frame belongs to (0 being the outermost inner "
        + "exception). Omit for a frame of the error itself.";
    private const string PatchedDescription =
        "true to decompile the method as currently patched by Harmony (every applied prefix, "
        + "postfix, transpiler and finalizer merged in); false or omitted for its original source.";
    private const string PatchIndexDescription =
        "The index of the Harmony patch within the frame's patches list.";

    internal static IEnumerable<McpTool> Tools() =>
        [
            new(
                "list_errors",
                "Lists the errors captured from the game's log, most recently seen first: code, type, "
                    + "message, occurrence count, first/last seen, and the mod of the innermost frame.",
                Object(P("limit", Integer("How many to return at most (default 50)."))),
                ListErrors
            ),
            new(
                "get_error",
                "Gets one captured error in full: message, raw stack trace, each stack frame (its "
                    + "resolved mod and assembly, the Harmony patches applied to its method, and a "
                    + "patchTarget method reference usable with add_probe, apply_patch, etc.), and its "
                    + "inner exceptions (innerCauses) with their own frames. A patchTarget's assembly "
                    + "is an index into the error's assemblies list; a frame's frameIndex and a "
                    + "patch's patchIndex are their positions in their lists.",
                Object(P("errorId", String(ErrorIdDescription), required: true)),
                args => McpToolResult.Json(McpResults.ErrorDetail(FindError(args)))
            ),
            new(
                "decompile_error_frame",
                "Decompiles the method of one of a captured error's stack frames to C#, marking the "
                    + "line the frame was executing.",
                Object(
                    P("errorId", String(ErrorIdDescription), required: true),
                    P("frameIndex", Integer(FrameIndexDescription), required: true),
                    P("causeIndex", Integer(CauseIndexDescription)),
                    P("patched", Boolean(PatchedDescription))
                ),
                args =>
                {
                    var frame = FindErrorFrame(args);
                    return McpTools.Decompiled(
                        args.OptionalBool("patched", false)
                            ? FrameDecompiler.DecompilePatched(frame)
                            : FrameDecompiler.Decompile(frame)
                    );
                }
            ),
            new(
                "decompile_error_patch",
                "Decompiles one of the Harmony patch methods applied to a captured error's stack frame.",
                Object(
                    P("errorId", String(ErrorIdDescription), required: true),
                    P("frameIndex", Integer(FrameIndexDescription), required: true),
                    P("patchIndex", Integer(PatchIndexDescription), required: true),
                    P("causeIndex", Integer(CauseIndexDescription))
                ),
                args =>
                    McpTools.Decompiled(
                        FrameDecompiler.Decompile(FindPatch(FindErrorFrame(args), args))
                    )
            ),
            new(
                "delete_error",
                "Removes one captured error from the list.",
                Object(P("errorId", String(ErrorIdDescription), required: true)),
                args =>
                {
                    _ = DebugAssistanceMod.CaptureStore.Remove(FindError(args).DedupeKey);
                    return new McpToolResult("Deleted.");
                }
            ),
            new(
                "clear_errors",
                "Removes every captured error from the list.",
                Object(),
                _ =>
                    McpToolResult.Json(
                        new ClearErrorsResultDto
                        {
                            ClearedCount = DebugAssistanceMod.CaptureStore.Clear(),
                        }
                    )
            ),
            new(
                "list_active_probes",
                "Lists the probes currently attached to methods, with how often each method has been "
                    + "called and how many distinct call stacks were captured.",
                Object(),
                _ =>
                    McpToolResult.Json(
                        DebugAssistanceMod
                            .ProbeManager.ActiveProbes.Select(ProbesEndpoints.ToDto)
                            .ToList()
                    )
            ),
            new(
                "add_probe",
                "Attaches a probe to a method: every distinct call stack that calls it is captured as a "
                    + "probe hit (see list_probe_hits), without changing what the method does. A probe "
                    + "stops by itself after a very large number of calls.",
                Object(P("method", Method("The method to probe."), required: true)),
                AddProbe
            ),
            new(
                "remove_probe",
                "Detaches a probe. Probe hits it already captured are kept.",
                Object(
                    P("probeId", String("The probe's id, from list_active_probes."), required: true)
                ),
                args =>
                    DebugAssistanceMod.ProbeManager.RemoveProbe(args.RequiredString("probeId"))
                        ? new McpToolResult("Removed.")
                        : throw new McpToolException("No active probe has that id")
            ),
            new(
                "list_probe_hits",
                "Lists the call stacks probes have captured, most recently seen first: code, probed "
                    + "method, occurrence count, first/last seen, and the mod of the innermost frame.",
                Object(P("limit", Integer("How many to return at most (default 50)."))),
                ListProbeHits
            ),
            new(
                "get_probe_hit",
                "Gets one captured probe hit in full: the probed method, raw stack trace, and each "
                    + "stack frame with its resolved mod and assembly, applied Harmony patches, and "
                    + "patchTarget method reference. A patchTarget's assembly is an index into the "
                    + "probe hit's assemblies list; a frame's frameIndex and a patch's patchIndex are "
                    + "their positions in their lists.",
                Object(P("probeHitId", String(ProbeHitIdDescription), required: true)),
                args => McpToolResult.Json(McpResults.ProbeHitDetail(FindProbeHit(args)))
            ),
            new(
                "decompile_probe_hit_frame",
                "Decompiles the method of one of a probe hit's stack frames to C#, marking the line the "
                    + "frame was executing.",
                Object(
                    P("probeHitId", String(ProbeHitIdDescription), required: true),
                    P("frameIndex", Integer(FrameIndexDescription), required: true),
                    P("patched", Boolean(PatchedDescription))
                ),
                args =>
                {
                    var frame = FindProbeHitFrame(args);
                    return McpTools.Decompiled(
                        args.OptionalBool("patched", false)
                            ? FrameDecompiler.DecompilePatched(frame)
                            : FrameDecompiler.Decompile(frame)
                    );
                }
            ),
            new(
                "decompile_probe_hit_patch",
                "Decompiles one of the Harmony patch methods applied to a probe hit's stack frame.",
                Object(
                    P("probeHitId", String(ProbeHitIdDescription), required: true),
                    P("frameIndex", Integer(FrameIndexDescription), required: true),
                    P("patchIndex", Integer(PatchIndexDescription), required: true)
                ),
                args =>
                    McpTools.Decompiled(
                        FrameDecompiler.Decompile(FindPatch(FindProbeHitFrame(args), args))
                    )
            ),
            new(
                "delete_probe_hit",
                "Removes one captured probe hit from the list.",
                Object(P("probeHitId", String(ProbeHitIdDescription), required: true)),
                args =>
                {
                    _ = DebugAssistanceMod.ProbeHitStore.Remove(FindProbeHit(args).DedupeKey);
                    return new McpToolResult("Deleted.");
                }
            ),
            new(
                "clear_probe_hits",
                "Removes every captured probe hit from the list. Active probes keep running.",
                Object(),
                _ =>
                    McpToolResult.Json(
                        new ClearProbesResultDto
                        {
                            ClearedCount = DebugAssistanceMod.ProbeHitStore.Clear(),
                        }
                    )
            ),
        ];

    private static McpToolResult ListErrors(McpArgs args)
    {
        var entries = DebugAssistanceServer.Entries();
        return McpToolResult.Json(
            new ErrorPageDto
            {
                TotalCount = entries.Count,
                Errors =
                [
                    .. entries
                        .OrderByDescending(e => e.LastSeen)
                        .Take(McpTools.Limit(args, 50, int.MaxValue))
                        .Select(McpResults.ErrorListEntry),
                ],
            }
        );
    }

    private static McpToolResult ListProbeHits(McpArgs args)
    {
        var entries = ProbesEndpoints.Entries();
        return McpToolResult.Json(
            new ProbeHitPageDto
            {
                TotalCount = entries.Count,
                ProbeHits =
                [
                    .. entries
                        .OrderByDescending(h => h.LastSeen)
                        .Take(McpTools.Limit(args, 50, int.MaxValue))
                        .Select(McpResults.ProbeHitListEntry),
                ],
            }
        );
    }

    private static McpToolResult AddProbe(McpArgs args)
    {
        var target = McpTools.ResolveMethod(args.RequiredMethod("method"), "method");
        var (probe, error) = DebugAssistanceMod.ProbeManager.AddProbe(target);
        return probe is null
            ? throw new McpToolException(error ?? "The probe could not be added")
            : McpToolResult.Json(ProbesEndpoints.ToDto(probe));
    }

    private static CapturedError FindError(McpArgs args) =>
        ErrorRouteResolver.FindError(
            DebugAssistanceServer.Entries(),
            args.RequiredString("errorId")
        ) ?? throw new McpToolException("No captured error has that code");

    private static CapturedProbeHit FindProbeHit(McpArgs args) =>
        ProbeRouteResolver.FindHit(ProbesEndpoints.Entries(), args.RequiredString("probeHitId"))
        ?? throw new McpToolException("No captured probe hit has that code");

    private static CapturedStackFrame FindErrorFrame(McpArgs args)
    {
        var error = FindError(args);
        var frames = args.OptionalInt("causeIndex") is { } causeIndex
            ? causeIndex >= 0 && causeIndex < error.InnerCauses.Count
                ? error.InnerCauses[causeIndex].Frames
                : throw new McpToolException("The error has no inner cause at that index")
            : error.Frames;
        return FindFrame(frames, args);
    }

    private static CapturedStackFrame FindProbeHitFrame(McpArgs args) =>
        FindFrame(FindProbeHit(args).Frames, args);

    private static CapturedStackFrame FindFrame(
        IReadOnlyList<CapturedStackFrame> frames,
        McpArgs args
    )
    {
        var frameIndex = args.RequiredInt("frameIndex");
        return frameIndex >= 0 && frameIndex < frames.Count
            ? frames[frameIndex]
            : throw new McpToolException("There is no stack frame at that index");
    }

    private static CapturedPatchFrame FindPatch(CapturedStackFrame frame, McpArgs args)
    {
        var patchIndex = args.RequiredInt("patchIndex");
        return patchIndex >= 0 && patchIndex < frame.Patches.Count
            ? frame.Patches[patchIndex]
            : throw new McpToolException("The frame has no Harmony patch at that index");
    }
}
