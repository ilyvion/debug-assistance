using DebugAssistance.Mcp;
using DevTools.Testing;
using Newtonsoft.Json.Linq;

namespace DebugAssistance.Tests.Mcp;

[TestFixture(TestType.MainMenu)]
internal sealed class McpArgsTests
{
    private static McpArgs Args(string json) => new(JObject.Parse(json));

    [Test]
    public static void RequiredStringThrowsWhenMissing() =>
        Expect.Throws<Exception>(() => Args("{}").RequiredString("name"));

    [Test]
    public static void RequiredStringThrowsWhenEmpty() =>
        Expect.Throws<Exception>(() => Args("""{"name":""}""").RequiredString("name"));

    [Test]
    public static void OptionalStringTreatsNullAsMissing() =>
        Expect.IsTrue(Args("""{"name":null}""").OptionalString("name") is null);

    [Test]
    public static void OptionalIntThrowsForAString() =>
        Expect.Throws<Exception>(() => Args("""{"count":"3"}""").OptionalInt("count"));

    [Test]
    public static void OptionalBoolFallsBackToTheDefault() =>
        Expect.IsTrue(Args("{}").OptionalBool("flag", true));

    [Test]
    public static void RequiredMethodReadsAMethodReference()
    {
        var method = Args(
                """{"target":{"assemblyFullName":"Assembly-CSharp, Version=1.0","metadataToken":100663297}}"""
            )
            .RequiredMethod("target");

        Expect.AreEqual("Assembly-CSharp, Version=1.0", method.AssemblyFullName);
        Expect.AreEqual(100663297, method.MetadataToken);
    }

    [Test]
    public static void RequiredMethodThrowsWithoutAMetadataToken() =>
        Expect.Throws<Exception>(() =>
            Args("""{"target":{"assemblyFullName":"Assembly-CSharp"}}""").RequiredMethod("target")
        );

    [Test]
    public static void RequiredStringListReadsAnArrayOfStrings() =>
        Expect.AreEqual(2, Args("""{"ids":["a","b"]}""").RequiredStringList("ids").Count);

    [Test]
    public static void RequiredStringListThrowsForMixedItems() =>
        Expect.Throws<Exception>(() => Args("""{"ids":["a",1]}""").RequiredStringList("ids"));
}
