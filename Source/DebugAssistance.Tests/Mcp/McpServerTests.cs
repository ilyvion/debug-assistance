using DebugAssistance.Mcp;
using Newtonsoft.Json.Linq;
using RimTestRedux;

namespace DebugAssistance.Tests.Mcp;

[TestSuite]
internal static class McpServerTests
{
    private static McpServer MakeServer() =>
        new(
            [
                new McpTool(
                    "echo",
                    "Echoes its text argument.",
                    McpSchema.Object(McpSchema.P("text", McpSchema.String("The text."))),
                    args => new McpToolResult(args.RequiredString("text"))
                ),
                new McpTool(
                    "fail",
                    "Always fails.",
                    McpSchema.Object(),
                    _ => throw new McpToolException("it failed")
                ),
            ],
            "1.2.3"
        );

    private static JObject Request(string method, JObject? parameters = null, int id = 1)
    {
        var request = new JObject
        {
            ["jsonrpc"] = "2.0",
            ["id"] = id,
            ["method"] = method,
        };
        if (parameters is not null)
        {
            request["params"] = parameters;
        }
        return request;
    }

    private static JObject Handle(JObject request) =>
        MakeServer().HandleMessage(request) ?? throw new InvalidOperationException("No response");

    private static JObject CallTool(string name, JObject arguments) =>
        (JObject)
            Handle(
                Request("tools/call", new JObject { ["name"] = name, ["arguments"] = arguments })
            )["result"]!;

    [Test]
    public static void InitializeAnswersWithTheRequestedVersionWhenSupported()
    {
        var response = Handle(
            Request("initialize", new JObject { ["protocolVersion"] = "2025-03-26" })
        );

        Assert.That((string?)response["result"]!["protocolVersion"]).Is.EqualTo("2025-03-26");
        Assert
            .That((string?)response["result"]!["serverInfo"]!["name"])
            .Is.EqualTo(McpServer.ServerName);
        Assert.That(response["result"]!["capabilities"]!["tools"] is JObject).Is.True();
        Assert.That((int)response["id"]!).Is.EqualTo(1);
    }

    [Test]
    public static void InitializeAnswersWithTheNewestVersionWhenTheRequestedOneIsUnknown()
    {
        var response = Handle(
            Request("initialize", new JObject { ["protocolVersion"] = "1999-01-01" })
        );

        Assert
            .That((string?)response["result"]!["protocolVersion"])
            .Is.EqualTo(McpServer.SupportedProtocolVersions[0]);
    }

    [Test]
    public static void NotificationsAreNotAnswered() =>
        Assert
            .That(
                MakeServer()
                    .HandleBody("""{"jsonrpc":"2.0","method":"notifications/initialized"}""")
                    is null
            )
            .Is.True();

    [Test]
    public static void ResponsesFromTheClientAreNotAnswered() =>
        Assert
            .That(MakeServer().HandleBody("""{"jsonrpc":"2.0","id":7,"result":{}}""") is null)
            .Is.True();

    [Test]
    public static void PingIsAnsweredWithAnEmptyResult() =>
        Assert.That(Handle(Request("ping"))["result"] is JObject { Count: 0 }).Is.True();

    [Test]
    public static void AnUnknownMethodIsAMethodNotFoundError() =>
        Assert
            .That((int)Handle(Request("resources/list"))["error"]!["code"]!)
            .Is.EqualTo(McpServer.MethodNotFound);

    [Test]
    public static void ToolsListDescribesEveryTool()
    {
        var tools = (JArray)Handle(Request("tools/list"))["result"]!["tools"]!;

        Assert.ThatCollection(tools).Has.Count(2);
        Assert.That((string?)tools[0]["name"]).Is.EqualTo("echo");
        Assert.That((string?)tools[0]["inputSchema"]!["type"]).Is.EqualTo("object");
    }

    [Test]
    public static void ToolsCallRunsTheToolAndReturnsItsText()
    {
        var result = CallTool("echo", new JObject { ["text"] = "hello" });

        Assert.That((string?)result["content"]![0]!["text"]).Is.EqualTo("hello");
        Assert.That((string?)result["content"]![0]!["type"]).Is.EqualTo("text");
        Assert.That((bool)result["isError"]!).Is.False();
    }

    [Test]
    public static void AToolExceptionBecomesAnErrorResult()
    {
        var result = CallTool("fail", []);

        Assert.That((bool)result["isError"]!).Is.True();
        Assert.That((string?)result["content"]![0]!["text"]).Is.EqualTo("it failed");
    }

    [Test]
    public static void AMissingRequiredArgumentBecomesAnErrorResult()
    {
        var result = CallTool("echo", []);

        Assert.That((bool)result["isError"]!).Is.True();
    }

    [Test]
    public static void CallingAnUnknownToolIsAnInvalidParamsError() =>
        Assert
            .That(
                (int)
                    Handle(Request("tools/call", new JObject { ["name"] = "nope" }))["error"]![
                        "code"
                    ]!
            )
            .Is.EqualTo(McpServer.InvalidParams);

    [Test]
    public static void UnparseableJsonIsAParseError()
    {
        var response = JObject.Parse(MakeServer().HandleBody("{not json")!);

        Assert.That((int)response["error"]!["code"]!).Is.EqualTo(McpServer.ParseError);
        Assert.That(response["id"]!.Type).Is.EqualTo(JTokenType.Null);
    }

    [Test]
    public static void ABatchIsAnsweredWithOneResponsePerRequest()
    {
        var body = new JArray(
            Request("ping", id: 1),
            new JObject { ["jsonrpc"] = "2.0", ["method"] = "notifications/initialized" },
            Request("ping", id: 2)
        ).ToString();

        var responses = JArray.Parse(MakeServer().HandleBody(body)!);

        Assert.ThatCollection(responses).Has.Count(2);
        Assert.That((int)responses[1]["id"]!).Is.EqualTo(2);
    }
}
