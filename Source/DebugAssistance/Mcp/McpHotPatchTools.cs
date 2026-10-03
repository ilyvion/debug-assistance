using DebugAssistance.HotPatch;
using DebugAssistance.Web;
using DebugAssistance.Web.Dtos;
using static DebugAssistance.Mcp.McpSchema;

namespace DebugAssistance.Mcp;

// Tools for finding methods, loading patch assemblies, applying and removing patches, and
// generating patch projects -- the MCP counterparts of the Hot Patch page.
internal static class McpHotPatchTools
{
    private const string AssemblyPathDescription =
        "The full path of the patch assembly (.dll) on disk.";
    private const string PatchTypeDescription =
        "Prefix, Postfix, Transpiler and Finalizer are ordinary Harmony patches; Replace runs the "
        + "patch method (with the same signature as the target) in place of the target's body.";

    private static readonly string[] PatchTypes =
    [
        nameof(OnTheFlyPatchType.Prefix),
        nameof(OnTheFlyPatchType.Postfix),
        nameof(OnTheFlyPatchType.Transpiler),
        nameof(OnTheFlyPatchType.Finalizer),
        nameof(OnTheFlyPatchType.Replace),
    ];

    internal static IEnumerable<McpTool> Tools() =>
        [
            new(
                "search_methods",
                "Searches methods and constructors by name, best matches first. 'Type.Method' narrows to "
                    + "methods named like Method on types named like Type; a bare name matches either. "
                    + "Searches every assembly in the game by default, or only a loaded patch assembly "
                    + "with assemblyPath. With compatibleWithTarget and patchType, only returns methods "
                    + "usable as that kind of patch for that target. Each method's assembly is an index "
                    + "into the result's assemblies list; isStatic is only present for static methods.",
                Object(
                    P("query", String("The name to search for."), required: true),
                    P(
                        "assemblyPath",
                        String("Only search the patch assembly loaded from this path.")
                    ),
                    P(
                        "compatibleWithTarget",
                        Method("Only return methods usable as a patch of this target method.")
                    ),
                    P("patchType", Enum(PatchTypeDescription, PatchTypes)),
                    P("offset", Integer("How many results to skip, for paging (default 0).")),
                    P("limit", Integer("How many to return at most (default 20, at most 100)."))
                ),
                McpTools.NotingSandboxTmp(SearchMethods, "assemblyPath")
            ),
            new(
                "list_loaded_assemblies",
                "Lists the patch assemblies loaded this session: path, name, current generation (how "
                    + "many times it has been loaded), whether it reloads automatically when rebuilt, "
                    + "and the result of its latest automatic reload (its syncSummary shaped as "
                    + "load_assembly's).",
                Object(),
                _ => McpToolResult.Json(McpResults.LoadedAssemblies())
            ),
            new(
                "load_assembly",
                "Loads (or reloads) a patch assembly from disk and syncs its patches: patches applied "
                    + "from an earlier build of the same file are removed, every patch the new build "
                    + "declares with [HarmonyPatch] attributes or TargetMethod/TargetMethods is applied, "
                    + "and patches applied by hand "
                    + "with apply_patch are re-applied to the new build's method of the same name and "
                    + "parameters. The result lists what was replaced, added, removed, and couldn't be "
                    + "carried over, plus logSequenceBeforeLoad for use with get_recent_log. Lists with "
                    + "nothing in them are left out, as are a listed patch's sourceAssemblyPath, "
                    + "sourceAssemblyName and sourceAssemblyGeneration when they match the load's.",
                Object(P("path", String(AssemblyPathDescription), required: true)),
                McpTools.NotingSandboxTmp(LoadAssembly, "path")
            ),
            new(
                "set_assembly_watch",
                "Turns automatic reloading on or off for a loaded patch assembly. While on, rebuilding "
                    + "it reloads and syncs it (as load_assembly does) a few seconds after the build "
                    + "finishes writing it; list_loaded_assemblies shows the result.",
                Object(
                    P("path", String(AssemblyPathDescription), required: true),
                    P(
                        "watching",
                        Boolean("true to reload automatically, false to stop."),
                        required: true
                    )
                ),
                McpTools.NotingSandboxTmp(SetWatch, "path")
            ),
            new(
                "list_active_patches",
                "Lists the patches DebugAssistance has applied, grouped by the assembly their patch "
                    + "methods came from: id, patch type, target method, patch method, and the "
                    + "generation of the assembly the patch method came from.",
                Object(),
                _ =>
                    McpToolResult.Json(
                        McpResults.ActivePatches(DebugAssistanceMod.HotPatchManager.ActivePatches)
                    )
            ),
            new(
                "apply_patch",
                "Applies a method from a loaded patch assembly as a patch of a target method. Patches "
                    + "declared with [HarmonyPatch] attributes or TargetMethod/TargetMethods are applied "
                    + "by load_assembly already; "
                    + "use this for methods without them.",
                Object(
                    P("target", Method("The method to patch."), required: true),
                    P(
                        "patchMethod",
                        Method("The patch method, from the assembly loaded from assemblyPath."),
                        required: true
                    ),
                    P("patchType", Enum(PatchTypeDescription, PatchTypes), required: true),
                    P(
                        "assemblyPath",
                        String("The path the patch method's assembly was loaded from."),
                        required: true
                    )
                ),
                McpTools.NotingSandboxTmp(
                    args =>
                        Apply(
                            new ApplyPatchRequestDto
                            {
                                Target = args.RequiredMethod("target"),
                                PatchMethod = args.RequiredMethod("patchMethod"),
                                PatchType = args.RequiredString("patchType"),
                                SourceAssemblyPath = args.RequiredString("assemblyPath"),
                            }
                        ),
                    "assemblyPath"
                )
            ),
            new(
                "list_convenience_patches",
                "Lists the ready-made convenience patches (e.g. log a method's arguments or return "
                    + "value, log every call, catch and log its exceptions, skip it), from DebugAssistance "
                    + "and any mod or patch assembly that offers its own, grouped by the assembly their "
                    + "patch methods live in.",
                Object(
                    P("target", Method("Only list convenience patches usable on this method.")),
                    P(
                        "rescan",
                        Boolean(
                            "true to first look for convenience patches in mods and patch assemblies "
                                + "loaded since the last scan."
                        )
                    )
                ),
                ListConveniencePatches
            ),
            new(
                "apply_convenience_patch",
                "Applies a convenience patch (see list_convenience_patches) to a target method.",
                Object(
                    P("target", Method("The method to patch."), required: true),
                    P(
                        "patchMethod",
                        Method(
                            "The convenience patch's method: its group's assemblyFullName and its "
                                + "metadataToken, from list_convenience_patches."
                        ),
                        required: true
                    )
                ),
                ApplyConveniencePatch
            ),
            new(
                "remove_patches",
                "Removes applied patches. A removed patch that its assembly declares with [HarmonyPatch] "
                    + "attributes or TargetMethod/TargetMethods is also left out when that assembly is "
                    + "reloaded later.",
                Object(
                    P(
                        "patchIds",
                        StringArray("The ids of the patches to remove, from list_active_patches."),
                        required: true
                    )
                ),
                RemovePatches
            ),
            new(
                "scaffold_patch_project",
                "Generates a ready-to-build Harmony patch project (a .csproj referencing the game, "
                    + "Harmony, and any mod the target needs, plus a Patches.cs with [HarmonyPatch] "
                    + "stubs for the target). Returns the project directory and the path the built "
                    + "assembly will be at, for load_assembly. While the 'Enable AI prompt buttons' mod "
                    + "setting is on, it also gets a CLAUDE.md, and a DEBUG-TASK.md describing sourceId.",
                Object(
                    P(
                        "directoryPath",
                        String("The existing directory to create the project's own directory in."),
                        required: true
                    ),
                    P(
                        "projectName",
                        String("The project's name. Defaults to one derived from the target.")
                    ),
                    P("target", Method("The method the stubs should patch.")),
                    P(
                        "sourceId",
                        String("The code of the captured error or probe hit the project is for.")
                    )
                ),
                McpTools.NotingSandboxTmp(ScaffoldProject, "directoryPath")
            ),
        ];

    private static McpToolResult SearchMethods(McpArgs args)
    {
        var query = args.RequiredString("query");
        IEnumerable<Assembly> assemblies = args.OptionalString("assemblyPath") is { } path
            ? DebugAssistanceMod.LiveAssemblyLoader.GetLoaded(path) is { } loaded
                ? [loaded.Assembly]
                : throw new McpToolException("No patch assembly is loaded from that path")
            : AppDomain.CurrentDomain.GetAssemblies();

        var methods = MethodBrowser.Browse(assemblies, query);
        if (args.OptionalMethod("compatibleWithTarget") is { } targetRef)
        {
            var target = McpTools.ResolveMethod(targetRef, "compatibleWithTarget method");
            var patchType = ParsePatchType(
                args.OptionalString("patchType")
                    ?? throw new McpToolException("patchType is required with compatibleWithTarget")
            );
            methods =
            [
                .. methods.Where(m => HotPatchEndpoints.IsCompatible(m, (target, patchType))),
            ];
        }

        var offset = Math.Max(0, args.OptionalInt("offset") ?? 0);
        return McpToolResult.Json(
            McpResults.MethodSearch(
                methods.Count,
                methods.Skip(offset).Take(McpTools.Limit(args, 20, 100))
            )
        );
    }

    private static McpToolResult LoadAssembly(McpArgs args)
    {
        var path = args.RequiredString("path");
        var logSequenceBeforeLoad = DebugAssistanceMod.RecentLog.LastSequence;
        try
        {
            var (loaded, sync) = HotPatchEndpoints.SyncLoad(path);
            return McpToolResult.Json(
                new LoadAssemblyResultDto
                {
                    AssemblyFullName = loaded.Assembly.FullName ?? "?",
                    Generation = loaded.Generation,
                    SyncSummary = McpResults.SyncSummary(sync, path, loaded),
                    LogSequenceBeforeLoad = logSequenceBeforeLoad,
                }
            );
        }
        catch (Exception ex)
            when (ex is IOException or BadImageFormatException or UnauthorizedAccessException)
        {
            throw new McpToolException(ex.Message);
        }
    }

    private static McpToolResult SetWatch(McpArgs args)
    {
        var path = args.RequiredString("path");
        var watching = args.RequiredBool("watching");
        return HotPatchEndpoints.SetWatch(path, watching) is { } error
            ? throw new McpToolException(error)
            : McpToolResult.Json(
                new WatchStateDto { Watching = DebugAssistanceMod.AssemblyWatcher.IsWatching(path) }
            );
    }

    private static McpToolResult ListConveniencePatches(McpArgs args)
    {
        if (args.OptionalBool("rescan", false))
        {
            DebugAssistanceMod.ConveniencePatchRegistry.Rescan();
        }

        var patches = DebugAssistanceMod.ConveniencePatchRegistry.All;
        if (args.OptionalMethod("target") is { } targetRef)
        {
            var target = McpTools.ResolveMethod(targetRef, "target method");
            patches =
            [
                .. patches.Where(patch =>
                    PatchCompatibility.IsCompatible(target, patch.PatchMethod, patch.PatchType)
                ),
            ];
        }
        return McpToolResult.Json(McpResults.ConveniencePatches(patches));
    }

    private static McpToolResult ApplyConveniencePatch(McpArgs args)
    {
        var target = args.RequiredMethod("target");
        var patchMethod = args.RequiredMethod("patchMethod");
        var patch =
            DebugAssistanceMod.ConveniencePatchRegistry.All.FirstOrDefault(patch =>
                patch.PatchMethod.Module.Assembly.FullName == patchMethod.AssemblyFullName
                && patch.PatchMethod.MetadataToken == patchMethod.MetadataToken
            ) ?? throw new McpToolException("That is not a known convenience patch");

        return Apply(
            new ApplyPatchRequestDto
            {
                Target = target,
                PatchMethod = patchMethod,
                PatchType = patch.PatchType.ToString(),
            }
        );
    }

    private static McpToolResult Apply(ApplyPatchRequestDto request)
    {
        var outcome = HotPatchEndpoints.ApplyPatch(request);
        return outcome.RequestError is { } requestError ? throw new McpToolException(requestError)
            : outcome.Result!.Success ? McpToolResult.Json(outcome.Result.Patch)
            : throw new McpToolException(outcome.Result.Error ?? "The patch could not be applied");
    }

    private static McpToolResult RemovePatches(McpArgs args)
    {
        var ids = new HashSet<Guid>();
        foreach (var idText in args.RequiredStringList("patchIds"))
        {
            _ = Guid.TryParse(idText, out var id)
                ? ids.Add(id)
                : throw new McpToolException($"Invalid patch id: {idText}");
        }

        var removed = HotPatchEndpoints.RemovePatches(ids);
        return McpToolResult.Json(
            new RemoveManyPatchesResultDto
            {
                RemovedIds = [.. removed.Select(patch => patch.Id.ToString())],
            }
        );
    }

    private static McpToolResult ScaffoldProject(McpArgs args)
    {
        var target = args.OptionalMethod("target") is { } targetRef
            ? McpTools.ResolveMethod(targetRef, "target method")
            : null;
        var result = ScaffoldEndpoints.ScaffoldProject(
            args.RequiredString("directoryPath"),
            args.OptionalString("projectName")
                ?? ProjectScaffolder.SuggestProjectName(target, context: null),
            target,
            args.OptionalString("sourceId")
        );
        return result.Success
            ? McpToolResult.Json(
                new McpScaffoldResultDto
                {
                    ProjectDirectory = result.ProjectDirectory!,
                    ExpectedAssemblyPath = result.ExpectedAssemblyPath!,
                    AgentFiles = result.AgentFiles,
                }
            )
            : throw new McpToolException(result.Error ?? "The project could not be generated");
    }

    private static OnTheFlyPatchType ParsePatchType(string value) =>
        HotPatchEndpoints.TryParsePatchType(value, out var patchType)
            ? patchType
            : throw new McpToolException(
                "patchType must be one of Prefix, Postfix, Transpiler, Finalizer, Replace"
            );
}
