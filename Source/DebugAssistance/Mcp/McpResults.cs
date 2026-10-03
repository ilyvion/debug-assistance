using DebugAssistance.Capture;
using DebugAssistance.HotPatch;
using DebugAssistance.Probes;
using DebugAssistance.Web;
using DebugAssistance.Web.Dtos;

namespace DebugAssistance.Mcp;

// Shapes the tools' results into the compact forms in McpDtos.
internal static class McpResults
{
    // Hands out each distinct assembly full name's index in FullNames, in order of first use.
    internal sealed class AssemblyTable
    {
        private readonly List<string> _fullNames = [];
        private readonly Dictionary<string, int> _indices = [];

        internal IReadOnlyList<string> FullNames => _fullNames;

        internal int IndexOf(string fullName)
        {
            if (!_indices.TryGetValue(fullName, out var index))
            {
                index = _fullNames.Count;
                _indices[fullName] = index;
                _fullNames.Add(fullName);
            }
            return index;
        }
    }

    internal static MethodSearchResultDto MethodSearch(
        int totalCount,
        IEnumerable<BrowsedMethod> methods
    )
    {
        var assemblies = new AssemblyTable();
        List<McpMethodDto> dtos =
        [
            .. methods.Select(method => new McpMethodDto
            {
                Assembly = assemblies.IndexOf(method.Assembly.FullName ?? "?"),
                MetadataToken = method.Method.MetadataToken,
                DeclaringTypeName = method.DeclaringType.FullName ?? method.DeclaringType.Name,
                Signature = MethodBrowser.FormatSignature(method.Method),
                IsStatic = method.Method.IsStatic ? true : null,
            }),
        ];
        return new MethodSearchResultDto
        {
            TotalCount = totalCount,
            Assemblies = assemblies.FullNames,
            Methods = dtos,
        };
    }

    // `path`/`loaded` are the load the sync belongs to.
    internal static McpSyncSummaryDto SyncSummary(
        SyncResult sync,
        string path,
        LoadedAssembly loaded
    )
    {
        var assemblyName = AssemblyName(loaded.Assembly);
        McpSyncedPatchDto Synced(OnTheFlyPatch patch)
        {
            var patchAssemblyName = AssemblyName(patch.PatchMethod.Module.Assembly);
            return new McpSyncedPatchDto
            {
                Id = patch.Id.ToString(),
                TargetDescription = HotPatchEndpoints.DescribeMethod(patch.Target),
                PatchMethodDescription = HotPatchEndpoints.DescribeMethod(patch.PatchMethod),
                PatchType = patch.PatchType.ToString(),
                SourceAssemblyPath =
                    patch.SourceAssemblyPath == path ? null : patch.SourceAssemblyPath,
                SourceAssemblyName = patchAssemblyName == assemblyName ? null : patchAssemblyName,
                SourceAssemblyGeneration =
                    patch.SourceAssemblyGeneration == loaded.Generation
                        ? null
                        : patch.SourceAssemblyGeneration,
            };
        }

        return new McpSyncSummaryDto
        {
            Replaced = NullIfEmpty(sync.Replaced.Select(Synced)),
            Added = NullIfEmpty(sync.Added.Select(Synced)),
            Removed = NullIfEmpty(sync.Removed.Select(Synced)),
            Failed = NullIfEmpty(sync.Failed.Select(HotPatchEndpoints.ToDto)),
            Skipped = NullIfEmpty(
                sync.Skipped.Select(discovered =>
                {
                    var dto = HotPatchEndpoints.ToDto(discovered, path);
                    return new McpSkippedPatchDto
                    {
                        Target = dto.Target,
                        TargetDescription = dto.TargetDescription,
                        PatchMethod = dto.PatchMethod,
                        PatchMethodDescription = dto.PatchMethodDescription,
                        PatchType = dto.PatchType,
                    };
                })
            ),
        };
    }

    internal static List<McpLoadedAssemblyDto> LoadedAssemblies()
    {
        var watcher = DebugAssistanceMod.AssemblyWatcher;
        return
        [
            .. DebugAssistanceMod
                .LiveAssemblyLoader.GetAllLoaded()
                .Select(entry => new McpLoadedAssemblyDto
                {
                    Path = entry.Path,
                    AssemblyName = AssemblyName(entry.Loaded.Assembly),
                    Generation = entry.Loaded.Generation,
                    Watching = watcher.IsWatching(entry.Path),
                    LastAutoReload = watcher.LastResult(entry.Path) is { } result
                        ? AutoReload(result)
                        : null,
                })
                .OrderBy(entry => entry.AssemblyName, StringComparer.OrdinalIgnoreCase),
        ];
    }

    internal static McpAutoReloadDto AutoReload(AutoReloadResult result) =>
        new()
        {
            Sequence = result.Sequence,
            Generation = result.Loaded?.Generation,
            SyncSummary = result is { Loaded: { } loaded, Sync: { } sync }
                ? SyncSummary(sync, result.Path, loaded)
                : null,
            Error = result.Error,
        };

    internal static List<McpPatchSourceDto> ActivePatches(IEnumerable<OnTheFlyPatch> patches) =>
        [
            .. patches
                .Select(HotPatchEndpoints.ToDto)
                .GroupBy(patch => (patch.SourceAssemblyPath, patch.SourceAssemblyName))
                .Select(group => new McpPatchSourceDto
                {
                    SourceAssemblyPath = group.Key.SourceAssemblyPath,
                    SourceAssemblyName = group.Key.SourceAssemblyName,
                    Patches =
                    [
                        .. group.Select(patch => new McpActivePatchDto
                        {
                            Id = patch.Id,
                            TargetDescription = patch.TargetDescription,
                            PatchMethodDescription = patch.PatchMethodDescription,
                            PatchType = patch.PatchType,
                            SourceAssemblyGeneration = patch.SourceAssemblyGeneration,
                        }),
                    ],
                }),
        ];

    internal static List<McpConveniencePatchGroupDto> ConveniencePatches(
        IEnumerable<ConveniencePatch> patches
    ) =>
        [
            .. patches
                .Select(HotPatchEndpoints.ToDto)
                .GroupBy(patch => patch.PatchMethod.AssemblyFullName)
                .Select(group => new McpConveniencePatchGroupDto
                {
                    AssemblyFullName = group.Key,
                    Patches =
                    [
                        .. group.Select(patch => new McpConveniencePatchDto
                        {
                            Name = patch.Name,
                            Description = patch.Description,
                            PatchType = patch.PatchType,
                            MetadataToken = patch.PatchMethod.MetadataToken,
                            PatchMethodDescription = patch.PatchMethodDescription,
                        }),
                    ],
                }),
        ];

    internal static McpErrorListEntryDto ErrorListEntry(CapturedError error)
    {
        var dto = ErrorsEndpoints.ToListEntryJson(error);
        return new McpErrorListEntryDto
        {
            Code = dto.Code,
            ErrorTypeName = dto.ErrorTypeName,
            Message = dto.Message,
            OccurrenceCount = dto.OccurrenceCount,
            FirstSeen = dto.FirstSeen,
            LastSeen = dto.LastSeen,
            TopFrameModName = dto.TopFrameModName,
        };
    }

    internal static McpErrorDetailDto ErrorDetail(CapturedError error)
    {
        var dto = ErrorsEndpoints.ToDetailJson(error);
        var assemblies = new AssemblyTable();
        var frames = Frames(dto.Frames, assemblies);
        var causes = NullIfEmpty(
            dto.InnerCauses.Select(cause => new McpErrorCauseDto
            {
                ErrorTypeName = cause.ErrorTypeName,
                Message = cause.Message,
                RawStackTrace = cause.RawStackTrace,
                Frames = Frames(cause.Frames, assemblies),
            })
        );
        return new McpErrorDetailDto
        {
            Code = dto.Code,
            ErrorTypeName = dto.ErrorTypeName,
            Message = dto.Message,
            RawStackTrace = dto.RawStackTrace,
            OccurrenceCount = dto.OccurrenceCount,
            FirstSeen = dto.FirstSeen,
            LastSeen = dto.LastSeen,
            Assemblies = NullIfEmpty(assemblies.FullNames),
            Frames = frames,
            InnerCauses = causes,
        };
    }

    internal static McpProbeHitListEntryDto ProbeHitListEntry(CapturedProbeHit hit)
    {
        var dto = ProbesEndpoints.ToListEntryJson(hit);
        return new McpProbeHitListEntryDto
        {
            Code = dto.Code,
            TargetDeclaringTypeName = dto.TargetDeclaringTypeName,
            TargetMethodName = dto.TargetMethodName,
            TargetDisplayName = dto.TargetDisplayName,
            OccurrenceCount = dto.OccurrenceCount,
            FirstSeen = dto.FirstSeen,
            LastSeen = dto.LastSeen,
            TopFrameModName = dto.TopFrameModName,
        };
    }

    internal static McpProbeHitDetailDto ProbeHitDetail(CapturedProbeHit hit)
    {
        var dto = ProbesEndpoints.ToDetailJson(hit);
        var assemblies = new AssemblyTable();
        var frames = Frames(dto.Frames, assemblies);
        return new McpProbeHitDetailDto
        {
            Code = dto.Code,
            TargetDeclaringTypeName = dto.TargetDeclaringTypeName,
            TargetMethodName = dto.TargetMethodName,
            TargetDisplayName = dto.TargetDisplayName,
            RawStackTrace = dto.RawStackTrace,
            OccurrenceCount = dto.OccurrenceCount,
            FirstSeen = dto.FirstSeen,
            LastSeen = dto.LastSeen,
            Assemblies = NullIfEmpty(assemblies.FullNames),
            Frames = frames,
        };
    }

    internal static List<McpFrameDto> Frames(
        IEnumerable<FrameDto> frames,
        AssemblyTable assemblies
    ) =>
        [
            .. frames.Select(frame => new McpFrameDto
            {
                RawText = frame.RawText,
                DeclaringTypeName = frame.DeclaringTypeName,
                MethodName = frame.MethodName,
                DisplayName = frame.DisplayName,
                FileName = frame.FileName,
                LineNumber = frame.LineNumber,
                ColumnNumber = frame.ColumnNumber,
                IlOffset = frame.IlOffset,
                ResolvedModName = frame.ResolvedModName,
                ResolvedAssemblyShortName = frame.ResolvedAssemblyShortName,
                Patches = NullIfEmpty(
                    frame.Patches.Select(patch => new McpFramePatchDto
                    {
                        OwnerModId = patch.OwnerModId,
                        PatchKind = patch.PatchKind,
                        DeclaringTypeName = patch.DeclaringTypeName,
                        MethodName = patch.MethodName,
                        DisplayName = patch.DisplayName,
                    })
                ),
                PatchTarget = frame.PatchTarget is { } target
                    ? new McpMethodRefDto
                    {
                        Assembly = assemblies.IndexOf(target.AssemblyFullName),
                        MetadataToken = target.MetadataToken,
                    }
                    : null,
            }),
        ];

    internal static string AssemblyName(Assembly assembly) =>
        assembly.GetName().Name ?? assembly.FullName ?? "?";

    private static List<T>? NullIfEmpty<T>(IEnumerable<T> items) =>
        items.ToList() is { Count: > 0 } list ? list : null;
}
