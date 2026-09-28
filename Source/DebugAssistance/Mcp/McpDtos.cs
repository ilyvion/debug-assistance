using DebugAssistance.Web.Dtos;

namespace DebugAssistance.Mcp;

// Result shapes of the MCP tools that have no web API counterpart. Named rather than anonymous
// types: ILRepack warns when an anonymous type's compiler-generated name collides with one in a
// merged dependency.
internal sealed record MethodSearchResultDto
{
    public required int TotalCount { get; init; }
    public required IReadOnlyList<BrowsedMethodDto> Methods { get; init; }
}

internal sealed record LoadAssemblyResultDto
{
    public required string AssemblyName { get; init; }
    public required string AssemblyFullName { get; init; }
    public required int Generation { get; init; }
    public required SyncSummaryDto SyncSummary { get; init; }
    public required long LogSequenceBeforeLoad { get; init; }
}

internal sealed record ErrorPageDto
{
    public required int TotalCount { get; init; }
    public required IReadOnlyList<ErrorListEntryDto> Errors { get; init; }
}

internal sealed record ProbeHitPageDto
{
    public required int TotalCount { get; init; }
    public required IReadOnlyList<ProbeListEntryDto> ProbeHits { get; init; }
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
