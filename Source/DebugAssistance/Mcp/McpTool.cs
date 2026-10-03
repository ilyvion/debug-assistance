using DebugAssistance.Web.Dtos;
using Newtonsoft.Json.Linq;

namespace DebugAssistance.Mcp;

// One MCP tool: its name, the description and JSON Schema an agent sees in tools/list, and the
// handler tools/call runs.
internal sealed record McpTool(
    string Name,
    string Description,
    JObject InputSchema,
    Func<McpArgs, McpToolResult> Handler
);

// A tools/call result's text content. IsError marks a failure the agent should see and react to,
// as opposed to a JSON-RPC protocol error.
internal sealed record McpToolResult(string Text, bool IsError = false)
{
    // Null-valued properties are left out.
    internal static McpToolResult Json<T>(T value) =>
        new(Web.DebugAssistanceServerExtensions.SerializeJsonOmittingNulls(value));
}

/// <summary>
/// Thrown by an MCP tool handler (or McpArgs) to report a failure as a tool result with isError
/// set.
/// </summary>
public sealed class McpToolException : Exception
{
    /// <summary>Creates the exception with no message.</summary>
    public McpToolException() { }

    /// <summary>Creates the exception with the message the agent is shown.</summary>
    public McpToolException(string message)
        : base(message) { }

    /// <summary>Creates the exception with the message the agent is shown and its cause.</summary>
    public McpToolException(string message, Exception innerException)
        : base(message, innerException) { }
}

// A tools/call's `arguments` object, with accessors that throw McpToolException for missing or
// mistyped values.
internal sealed class McpArgs(JObject? arguments)
{
    private readonly JObject _arguments = arguments ?? [];

    internal string RequiredString(string name) =>
        OptionalString(name) is { Length: > 0 } value
            ? value
            : throw new McpToolException($"'{name}' is required");

    internal string? OptionalString(string name) =>
        Get(name) switch
        {
            null => null,
            { Type: JTokenType.String } token => (string?)token,
            _ => throw new McpToolException($"'{name}' must be a string"),
        };

    internal int RequiredInt(string name) =>
        OptionalInt(name) ?? throw new McpToolException($"'{name}' is required");

    internal int? OptionalInt(string name) =>
        Get(name) switch
        {
            null => null,
            { Type: JTokenType.Integer } token => (int)token,
            _ => throw new McpToolException($"'{name}' must be an integer"),
        };

    internal long? OptionalLong(string name) =>
        Get(name) switch
        {
            null => null,
            { Type: JTokenType.Integer } token => (long)token,
            _ => throw new McpToolException($"'{name}' must be an integer"),
        };

    internal bool OptionalBool(string name, bool defaultValue) =>
        Get(name) switch
        {
            null => defaultValue,
            { Type: JTokenType.Boolean } token => (bool)token,
            _ => throw new McpToolException($"'{name}' must be a boolean"),
        };

    internal bool RequiredBool(string name) =>
        Get(name) is { Type: JTokenType.Boolean } token
            ? (bool)token
            : throw new McpToolException($"'{name}' is required and must be a boolean");

    internal IReadOnlyList<string> RequiredStringList(string name) =>
        Get(name) is JArray array && array.All(item => item.Type == JTokenType.String)
            ? [.. array.Select(item => (string)item!)]
            : throw new McpToolException($"'{name}' is required and must be an array of strings");

    internal MethodRefDto RequiredMethod(string name) =>
        OptionalMethod(name) ?? throw new McpToolException($"'{name}' is required");

    internal MethodRefDto? OptionalMethod(string name) =>
        Get(name) switch
        {
            null => null,
            JObject method
                when method["assemblyFullName"] is { Type: JTokenType.String } assemblyFullName
                    && method["metadataToken"] is { Type: JTokenType.Integer } metadataToken =>
                new MethodRefDto
                {
                    AssemblyFullName = (string)assemblyFullName!,
                    MetadataToken = (int)metadataToken,
                },
            _ => throw new McpToolException(
                $"'{name}' must be an object with a string 'assemblyFullName' and an integer 'metadataToken'"
            ),
        };

    // A JSON null counts as absent.
    private JToken? Get(string name) =>
        _arguments[name] is { Type: not JTokenType.Null } token ? token : null;
}

// Builders for the JSON Schema fragments tools declare their inputs with.
internal static class McpSchema
{
    internal sealed record Property(string Name, JObject Schema, bool Required = false);

    internal static Property P(string name, JObject schema, bool required = false) =>
        new(name, schema, required);

    internal static JObject Object(params Property[] properties)
    {
        var props = new JObject();
        foreach (var property in properties)
        {
            props[property.Name] = property.Schema;
        }

        var schema = new JObject { ["type"] = "object", ["properties"] = props };
        var required = properties.Where(p => p.Required).Select(p => p.Name).ToList();
        if (required.Count > 0)
        {
            schema["required"] = new JArray(required);
        }
        return schema;
    }

    internal static JObject String(string description) =>
        new() { ["type"] = "string", ["description"] = description };

    internal static JObject Enum(string description, params string[] values) =>
        new()
        {
            ["type"] = "string",
            ["description"] = description,
            ["enum"] = new JArray(values),
        };

    internal static JObject Integer(string description) =>
        new() { ["type"] = "integer", ["description"] = description };

    internal static JObject Boolean(string description) =>
        new() { ["type"] = "boolean", ["description"] = description };

    internal static JObject StringArray(string description) =>
        new()
        {
            ["type"] = "array",
            ["description"] = description,
            ["items"] = new JObject { ["type"] = "string" },
        };

    internal static JObject Method(string description) =>
        new()
        {
            ["type"] = "object",
            ["description"] =
                description
                + " Given as { assemblyFullName, metadataToken }. A method from search_methods, or a"
                + " stack frame's patchTarget, names its assembly by an index into its result's"
                + " assemblies list; pass that entry as assemblyFullName.",
            ["properties"] = new JObject
            {
                ["assemblyFullName"] = new JObject { ["type"] = "string" },
                ["metadataToken"] = new JObject { ["type"] = "integer" },
            },
            ["required"] = new JArray("assemblyFullName", "metadataToken"),
        };
}
