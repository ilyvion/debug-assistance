using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace DebugAssistance.Mcp;

// The JSON-RPC side of the Model Context Protocol, independent of the HTTP transport (see
// McpEndpoint): initialize, ping, tools/list and tools/call. Tools are the only capability offered.
internal sealed class McpServer(IReadOnlyList<McpTool> tools, string serverVersion)
{
    internal const string ServerName = "debug-assistance";

    // Newest first; an initialize asking for any other version is answered with the newest.
    internal static readonly string[] SupportedProtocolVersions =
    [
        "2025-11-25",
        "2025-06-18",
        "2025-03-26",
        "2024-11-05",
    ];

    internal const int ParseError = -32700;
    internal const int InvalidRequest = -32600;
    internal const int MethodNotFound = -32601;
    internal const int InvalidParams = -32602;
    internal const int InternalError = -32603;

    private const string Instructions =
        "Tools for debugging the running RimWorld game this server lives in (via the DebugAssistance "
        + "mod). Captured errors and probe hits are identified by a short code (e.g. K7Q2XM) shown "
        + "in DebugAssistance's web UI; list_errors is ordered newest first. Methods are passed as "
        + "{ assemblyFullName, metadataToken } objects, found with search_methods or taken from a "
        + "stack frame's patchTarget (both of which name the assembly by an index into their "
        + "result's assemblies list). Results leave out null fields and most empty lists. To test a fix or investigate further, write Harmony patches "
        + "in a project made with scaffold_patch_project (or an existing one), build it with "
        + "`dotnet build`, load it with load_assembly and turn on set_assembly_watch so later builds "
        + "reload by themselves, then read what the patches logged with get_recent_log. Patches "
        + "change the live game immediately and are not sandboxed. If the game's 'Run in "
        + "background' option is off, the game stops updating while its window is unfocused, so "
        + "probes and patches don't run; see run_in_background.";

    private readonly Dictionary<string, McpTool> _toolsByName = tools.ToDictionary(t => t.Name);

    internal IReadOnlyList<McpTool> Tools => tools;

    // The JSON text to answer an HTTP POST body with, or null when nothing needs answering (the
    // body held only notifications and/or responses).
    internal string? HandleBody(string body)
    {
        JToken parsed;
        try
        {
            parsed = JToken.Parse(body);
        }
        catch (JsonReaderException e)
        {
            return Serialize(Error(null, ParseError, $"Parse error: {e.Message}"));
        }

        switch (parsed)
        {
            case JObject message:
                return HandleMessage(message) is { } response ? Serialize(response) : null;
            case JArray batch:
                var responses = batch
                    .Select(item =>
                        item is JObject message
                            ? HandleMessage(message)
                            : Error(null, InvalidRequest, "Invalid Request")
                    )
                    .OfType<JObject>()
                    .ToList();
                return responses.Count == 0 ? null : Serialize(new JArray(responses));
            default:
                return Serialize(Error(null, InvalidRequest, "Invalid Request"));
        }
    }

    // Null for a notification or a response, neither of which is answered.
    internal JObject? HandleMessage(JObject message)
    {
        var id = message["id"];
        if (message["method"] is not { Type: JTokenType.String } methodToken)
        {
            return message.ContainsKey("result") || message.ContainsKey("error")
                ? null
                : Error(id, InvalidRequest, "Invalid Request");
        }

        if (id is null)
        {
            return null;
        }

        var parameters = message["params"] as JObject;
        var method = (string)methodToken!;
        try
        {
            return method switch
            {
                "initialize" => Result(id, Initialize(parameters)),
                "ping" => Result(id, []),
                "tools/list" => Result(id, ListTools()),
                "tools/call" => CallTool(id, parameters),
                _ => Error(id, MethodNotFound, $"Method not found: {method}"),
            };
        }
        catch (Exception e)
        {
            return Error(id, InternalError, e.Message);
        }
    }

    private JObject Initialize(JObject? parameters)
    {
        var requested = (string?)parameters?["protocolVersion"];
        var version = SupportedProtocolVersions.Contains(requested)
            ? requested
            : SupportedProtocolVersions[0];
        return new JObject
        {
            ["protocolVersion"] = version,
            ["capabilities"] = new JObject { ["tools"] = new JObject { ["listChanged"] = false } },
            ["serverInfo"] = new JObject { ["name"] = ServerName, ["version"] = serverVersion },
            ["instructions"] = Instructions,
        };
    }

    private JObject ListTools() =>
        new()
        {
            ["tools"] = new JArray(
                tools.Select(tool => new JObject
                {
                    ["name"] = tool.Name,
                    ["description"] = tool.Description,
                    ["inputSchema"] = tool.InputSchema,
                })
            ),
        };

    private JObject CallTool(JToken id, JObject? parameters)
    {
        var name = (string?)parameters?["name"];
        if (name is null || !_toolsByName.TryGetValue(name, out var tool))
        {
            return Error(id, InvalidParams, $"Unknown tool: {name}");
        }

        McpToolResult result;
        try
        {
            result = tool.Handler(new McpArgs(parameters!["arguments"] as JObject));
        }
        catch (McpToolException e)
        {
            result = new McpToolResult(e.Message, IsError: true);
        }
        catch (Exception e)
        {
            result = new McpToolResult(e.ToString(), IsError: true);
        }

        return Result(
            id,
            new JObject
            {
                ["content"] = new JArray(new JObject { ["type"] = "text", ["text"] = result.Text }),
                ["isError"] = result.IsError,
            }
        );
    }

    private static JObject Result(JToken id, JObject result) =>
        new()
        {
            ["jsonrpc"] = "2.0",
            ["id"] = id,
            ["result"] = result,
        };

    internal static JObject Error(JToken? id, int code, string message) =>
        new()
        {
            ["jsonrpc"] = "2.0",
            ["id"] = id ?? JValue.CreateNull(),
            ["error"] = new JObject { ["code"] = code, ["message"] = message },
        };

    private static string Serialize(JToken token) => token.ToString(Formatting.None);
}
