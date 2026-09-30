using DebugAssistance.Mcp;
using DevTools.Testing;
using Newtonsoft.Json.Linq;

namespace DebugAssistance.Tests.Mcp;

[TestFixture(TestType.MainMenu)]
internal sealed class McpServerTests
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

        Expect.AreEqual("2025-03-26", (string?)response["result"]!["protocolVersion"]);
        Expect.AreEqual(McpServer.ServerName, (string?)response["result"]!["serverInfo"]!["name"]);
        Expect.IsTrue(response["result"]!["capabilities"]!["tools"] is JObject);
        Expect.AreEqual(1, (int)response["id"]!);
    }

    [Test]
    public static void InitializeAnswersWithTheNewestVersionWhenTheRequestedOneIsUnknown()
    {
        var response = Handle(
            Request("initialize", new JObject { ["protocolVersion"] = "1999-01-01" })
        );

        Expect.AreEqual(
            McpServer.SupportedProtocolVersions[0],
            (string?)response["result"]!["protocolVersion"]
        );
    }

    [Test]
    public static void NotificationsAreNotAnswered() =>
        Expect.IsTrue(
            MakeServer().HandleBody("""{"jsonrpc":"2.0","method":"notifications/initialized"}""")
                is null
        );

    [Test]
    public static void ResponsesFromTheClientAreNotAnswered() =>
        Expect.IsTrue(MakeServer().HandleBody("""{"jsonrpc":"2.0","id":7,"result":{}}""") is null);

    [Test]
    public static void PingIsAnsweredWithAnEmptyResult() =>
        Expect.IsTrue(Handle(Request("ping"))["result"] is JObject { Count: 0 });

    [Test]
    public static void AnUnknownMethodIsAMethodNotFoundError() =>
        Expect.AreEqual(
            McpServer.MethodNotFound,
            (int)Handle(Request("resources/list"))["error"]!["code"]!
        );

    [Test]
    public static void ToolsListDescribesEveryTool()
    {
        var tools = (JArray)Handle(Request("tools/list"))["result"]!["tools"]!;

        Expect.AreEqual(2, tools.Count);
        Expect.AreEqual("echo", (string?)tools[0]["name"]);
        Expect.AreEqual("object", (string?)tools[0]["inputSchema"]!["type"]);
    }

    [Test]
    public static void ToolsCallRunsTheToolAndReturnsItsText()
    {
        var result = CallTool("echo", new JObject { ["text"] = "hello" });

        Expect.AreEqual("hello", (string?)result["content"]![0]!["text"]);
        Expect.AreEqual("text", (string?)result["content"]![0]!["type"]);
        Expect.IsFalse((bool)result["isError"]!);
    }

    [Test]
    public static void AToolExceptionBecomesAnErrorResult()
    {
        var result = CallTool("fail", []);

        Expect.IsTrue((bool)result["isError"]!);
        Expect.AreEqual("it failed", (string?)result["content"]![0]!["text"]);
    }

    [Test]
    public static void AMissingRequiredArgumentBecomesAnErrorResult()
    {
        var result = CallTool("echo", []);

        Expect.IsTrue((bool)result["isError"]!);
    }

    [Test]
    public static void CallingAnUnknownToolIsAnInvalidParamsError() =>
        Expect.AreEqual(
            McpServer.InvalidParams,
            (int)Handle(Request("tools/call", new JObject { ["name"] = "nope" }))["error"]!["code"]!
        );

    [Test]
    public static void UnparseableJsonIsAParseError()
    {
        var response = JObject.Parse(MakeServer().HandleBody("{not json")!);

        Expect.AreEqual(McpServer.ParseError, (int)response["error"]!["code"]!);
        Expect.AreEqual(JTokenType.Null, response["id"]!.Type);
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

        Expect.AreEqual(2, responses.Count);
        Expect.AreEqual(2, (int)responses[1]["id"]!);
    }
}
