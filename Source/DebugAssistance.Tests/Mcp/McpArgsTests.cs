using DebugAssistance.Mcp;
using Newtonsoft.Json.Linq;
using RimTestRedux;

namespace DebugAssistance.Tests.Mcp;

[TestSuite]
internal static class McpArgsTests
{
    private static McpArgs Args(string json) => new(JObject.Parse(json));

    [Test]
    public static void RequiredStringThrowsWhenMissing() =>
        Assert.ThatFunc(() => Args("{}").RequiredString("name")).Does.Throw();

    [Test]
    public static void RequiredStringThrowsWhenEmpty() =>
        Assert.ThatFunc(() => Args("""{"name":""}""").RequiredString("name")).Does.Throw();

    [Test]
    public static void OptionalStringTreatsNullAsMissing() =>
        Assert.That(Args("""{"name":null}""").OptionalString("name") is null).Is.True();

    [Test]
    public static void OptionalIntThrowsForAString() =>
        Assert.ThatFunc(() => Args("""{"count":"3"}""").OptionalInt("count") ?? 0).Does.Throw();

    [Test]
    public static void OptionalBoolFallsBackToTheDefault() =>
        Assert.That(Args("{}").OptionalBool("flag", true)).Is.True();

    [Test]
    public static void RequiredMethodReadsAMethodReference()
    {
        var method = Args(
                """{"target":{"assemblyFullName":"Assembly-CSharp, Version=1.0","metadataToken":100663297}}"""
            )
            .RequiredMethod("target");

        Assert.That(method.AssemblyFullName).Is.EqualTo("Assembly-CSharp, Version=1.0");
        Assert.That(method.MetadataToken).Is.EqualTo(100663297);
    }

    [Test]
    public static void RequiredMethodThrowsWithoutAMetadataToken() =>
        Assert
            .ThatFunc(() =>
                Args("""{"target":{"assemblyFullName":"Assembly-CSharp"}}""")
                    .RequiredMethod("target")
            )
            .Does.Throw();

    [Test]
    public static void RequiredStringListReadsAnArrayOfStrings() =>
        Assert.ThatCollection(Args("""{"ids":["a","b"]}""").RequiredStringList("ids")).Has.Count(2);

    [Test]
    public static void RequiredStringListThrowsForMixedItems() =>
        Assert.ThatFunc(() => Args("""{"ids":["a",1]}""").RequiredStringList("ids")).Does.Throw();
}
