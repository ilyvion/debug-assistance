using DebugAssistance.Capture;
using DebugAssistance.Web;
using static DebugAssistance.Mcp.McpSchema;

namespace DebugAssistance.Mcp;

// Tools for reading the game's log -- what probing patches print with Log.Message and friends,
// which the error list alone doesn't show.
internal static class McpLogTools
{
    internal static IEnumerable<McpTool> Tools() =>
        [
            new(
                "get_recent_log",
                "Reads the game's recent log messages (Log.Message/Log.Warning/Log.Error, up to the "
                    + $"latest {RecentLogBuffer.DefaultCapacity}), oldest first. Each has a sequence "
                    + "number; pass the latestSequence from an earlier call (or load_assembly's "
                    + "logSequenceBeforeLoad) as afterSequence to only get what was logged since.",
                Object(
                    P(
                        "afterSequence",
                        Integer("Only return messages with a higher sequence number (default 0).")
                    ),
                    P(
                        "minimumType",
                        Enum(
                            "The least severe type to include (default Message, i.e. all).",
                            nameof(LogMessageType.Message),
                            nameof(LogMessageType.Warning),
                            nameof(LogMessageType.Error)
                        )
                    ),
                    P("limit", Integer("How many to return at most, newest kept (default 100).")),
                    P(
                        "includeStackTraces",
                        Boolean("true to include the stack trace logged with each message.")
                    )
                ),
                GetRecentLog
            ),
        ];

    private static McpToolResult GetRecentLog(McpArgs args)
    {
        var minimumType = args.OptionalString("minimumType") switch
        {
            null or nameof(LogMessageType.Message) => LogMessageType.Message,
            nameof(LogMessageType.Warning) => LogMessageType.Warning,
            nameof(LogMessageType.Error) => LogMessageType.Error,
            _ => throw new McpToolException("minimumType must be one of Message, Warning, Error"),
        };
        var includeStackTraces = args.OptionalBool("includeStackTraces", false);

        var log = DebugAssistanceMod.RecentLog;
        var latestSequence = log.LastSequence;
        var entries = log.After(
            args.OptionalLong("afterSequence") ?? 0,
            minimumType,
            McpTools.Limit(args, 100, RecentLogBuffer.DefaultCapacity)
        );
        return McpToolResult.Json(
            new RecentLogDto
            {
                LatestSequence = latestSequence,
                Entries =
                [
                    .. entries.Select(entry => new RecentLogEntryDto
                    {
                        Sequence = entry.Sequence,
                        Timestamp = entry.Timestamp.ToIsoString(),
                        Type = entry.Type.ToString(),
                        Text = entry.Text,
                        StackTrace = includeStackTraces ? entry.StackTrace : null,
                    }),
                ],
            }
        );
    }
}
