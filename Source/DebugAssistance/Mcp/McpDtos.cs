using DebugAssistance.Web.Dtos;

namespace DebugAssistance.Mcp;

// Result shapes of the MCP tools, compacted for an agent's context window: fields derivable from
// other fields are left out, an assembly full name shared by several entries is listed once, and
// null fields and lists that are null when empty are omitted (see McpToolResult.Json). Named rather
// than anonymous types: ILRepack warns when an anonymous type's compiler-generated name collides
// with one in a merged dependency.

// Assembly is an index into the Assemblies list of the result the reference is in.
internal sealed record McpMethodRefDto
{
    public required int Assembly { get; init; }
    public required int MetadataToken { get; init; }
}

internal sealed record MethodSearchResultDto
{
    public required int TotalCount { get; init; }
    public required IReadOnlyList<string> Assemblies { get; init; }
    public required IReadOnlyList<McpMethodDto> Methods { get; init; }
}

// IsStatic is null rather than false for an instance method.
internal sealed record McpMethodDto
{
    public required int Assembly { get; init; }
    public required int MetadataToken { get; init; }
    public required string DeclaringTypeName { get; init; }
    public required string Signature { get; init; }
    public bool? IsStatic { get; init; }
}

internal sealed record LoadAssemblyResultDto
{
    public required string AssemblyFullName { get; init; }
    public required int Generation { get; init; }
    public required McpSyncSummaryDto SyncSummary { get; init; }
    public required long LogSequenceBeforeLoad { get; init; }
}

// Each list is null when empty.
internal sealed record McpSyncSummaryDto
{
    public IReadOnlyList<McpSyncedPatchDto>? Replaced { get; init; }
    public IReadOnlyList<McpSyncedPatchDto>? Added { get; init; }
    public IReadOnlyList<McpSyncedPatchDto>? Removed { get; init; }
    public IReadOnlyList<SyncFailureDto>? Failed { get; init; }
    public IReadOnlyList<McpSkippedPatchDto>? Skipped { get; init; }
}

// The source fields are null when equal to those of the load the summary belongs to.
internal sealed record McpSyncedPatchDto
{
    public required string Id { get; init; }
    public required string TargetDescription { get; init; }
    public required string PatchMethodDescription { get; init; }
    public required string PatchType { get; init; }
    public string? SourceAssemblyPath { get; init; }
    public string? SourceAssemblyName { get; init; }
    public int? SourceAssemblyGeneration { get; init; }
}

internal sealed record McpSkippedPatchDto
{
    public required MethodRefDto Target { get; init; }
    public required string TargetDescription { get; init; }
    public required MethodRefDto PatchMethod { get; init; }
    public required string PatchMethodDescription { get; init; }
    public required string PatchType { get; init; }
}

internal sealed record McpLoadedAssemblyDto
{
    public required string Path { get; init; }
    public required string AssemblyName { get; init; }
    public required int Generation { get; init; }
    public required bool Watching { get; init; }
    public McpAutoReloadDto? LastAutoReload { get; init; }
}

internal sealed record McpAutoReloadDto
{
    public required int Sequence { get; init; }
    public int? Generation { get; init; }
    public McpSyncSummaryDto? SyncSummary { get; init; }
    public string? Error { get; init; }
}

internal sealed record WatchStateDto
{
    public required bool Watching { get; init; }
}

// Pending is null rather than false once the setting is in effect.
internal sealed record RunInBackgroundDto
{
    public required bool Enabled { get; init; }
    public bool? Pending { get; init; }
}

// Active patches grouped by the assembly their patch methods came from.
internal sealed record McpPatchSourceDto
{
    public required string SourceAssemblyPath { get; init; }
    public required string SourceAssemblyName { get; init; }
    public required IReadOnlyList<McpActivePatchDto> Patches { get; init; }
}

internal sealed record McpActivePatchDto
{
    public required string Id { get; init; }
    public required string TargetDescription { get; init; }
    public required string PatchMethodDescription { get; init; }
    public required string PatchType { get; init; }
    public required int SourceAssemblyGeneration { get; init; }
}

// Convenience patches grouped by the assembly their patch methods live in.
internal sealed record McpConveniencePatchGroupDto
{
    public required string AssemblyFullName { get; init; }
    public required IReadOnlyList<McpConveniencePatchDto> Patches { get; init; }
}

internal sealed record McpConveniencePatchDto
{
    public required string Name { get; init; }
    public required string Description { get; init; }
    public required string PatchType { get; init; }
    public required int MetadataToken { get; init; }
    public required string PatchMethodDescription { get; init; }
}

internal sealed record McpScaffoldResultDto
{
    public required string ProjectDirectory { get; init; }
    public required string ExpectedAssemblyPath { get; init; }
    public required IReadOnlyList<string> AgentFiles { get; init; }
}

internal sealed record ErrorPageDto
{
    public required int TotalCount { get; init; }
    public required IReadOnlyList<McpErrorListEntryDto> Errors { get; init; }
}

internal sealed record McpErrorListEntryDto
{
    public required string Code { get; init; }
    public required string ErrorTypeName { get; init; }
    public required string Message { get; init; }
    public required int OccurrenceCount { get; init; }
    public required string FirstSeen { get; init; }
    public required string LastSeen { get; init; }
    public string? TopFrameModName { get; init; }
}

// Assemblies is what the frames' (and inner causes' frames') patchTarget indices refer to.
internal sealed record McpErrorDetailDto
{
    public required string Code { get; init; }
    public required string ErrorTypeName { get; init; }
    public required string Message { get; init; }
    public required string RawStackTrace { get; init; }
    public required int OccurrenceCount { get; init; }
    public required string FirstSeen { get; init; }
    public required string LastSeen { get; init; }
    public IReadOnlyList<string>? Assemblies { get; init; }
    public required IReadOnlyList<McpFrameDto> Frames { get; init; }
    public IReadOnlyList<McpErrorCauseDto>? InnerCauses { get; init; }
}

internal sealed record McpErrorCauseDto
{
    public required string ErrorTypeName { get; init; }
    public required string Message { get; init; }
    public required string RawStackTrace { get; init; }
    public required IReadOnlyList<McpFrameDto> Frames { get; init; }
}

// A frame's and a patch's index is its position in its list.
internal sealed record McpFrameDto
{
    public required string RawText { get; init; }
    public string? DeclaringTypeName { get; init; }
    public string? MethodName { get; init; }
    public string? DisplayName { get; init; }
    public string? FileName { get; init; }
    public int? LineNumber { get; init; }
    public int? ColumnNumber { get; init; }
    public int? IlOffset { get; init; }
    public string? ResolvedModName { get; init; }
    public string? ResolvedAssemblyShortName { get; init; }
    public IReadOnlyList<McpFramePatchDto>? Patches { get; init; }
    public McpMethodRefDto? PatchTarget { get; init; }
}

internal sealed record McpFramePatchDto
{
    public required string OwnerModId { get; init; }
    public required string PatchKind { get; init; }
    public string? DeclaringTypeName { get; init; }
    public string? MethodName { get; init; }
    public string? DisplayName { get; init; }
}

internal sealed record ProbeHitPageDto
{
    public required int TotalCount { get; init; }
    public required IReadOnlyList<McpProbeHitListEntryDto> ProbeHits { get; init; }
}

internal sealed record McpProbeHitListEntryDto
{
    public required string Code { get; init; }
    public required string TargetDeclaringTypeName { get; init; }
    public required string TargetMethodName { get; init; }
    public required string TargetDisplayName { get; init; }
    public required int OccurrenceCount { get; init; }
    public required string FirstSeen { get; init; }
    public required string LastSeen { get; init; }
    public string? TopFrameModName { get; init; }
}

internal sealed record McpProbeHitDetailDto
{
    public required string Code { get; init; }
    public required string TargetDeclaringTypeName { get; init; }
    public required string TargetMethodName { get; init; }
    public required string TargetDisplayName { get; init; }
    public required string RawStackTrace { get; init; }
    public required int OccurrenceCount { get; init; }
    public required string FirstSeen { get; init; }
    public required string LastSeen { get; init; }
    public IReadOnlyList<string>? Assemblies { get; init; }
    public required IReadOnlyList<McpFrameDto> Frames { get; init; }
}

internal sealed record RecentLogDto
{
    public required long LatestSequence { get; init; }
    public required IReadOnlyList<RecentLogEntryDto> Entries { get; init; }
}

internal sealed record RecentLogEntryDto
{
    public required long Sequence { get; init; }
    public required string Timestamp { get; init; }
    public required string Type { get; init; }
    public required string Text { get; init; }

    // Null unless the caller asked for stack traces.
    public required string? StackTrace { get; init; }
}
