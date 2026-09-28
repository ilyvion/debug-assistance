using System.Text.RegularExpressions;
using DebugAssistance.Decompilation;
using DebugAssistance.Mcp;
using DebugAssistance.PromptGeneration;
using RimTestRedux;

namespace DebugAssistance.Tests.Mcp;

[TestSuite]
internal static class McpToolsTests
{
    [Test]
    public static void ToolNamesAreUnique() =>
        Assert
            .That(McpTools.All.Select(tool => tool.Name).Distinct().Count())
            .Is.EqualTo(McpTools.All.Count);

    [Test]
    public static void EveryToolTakesAnObject() =>
        Assert
            .That(McpTools.All.All(tool => (string?)tool.InputSchema["type"] == "object"))
            .Is.True();

    // The generated CLAUDE.md names tools in backticks; a renamed or removed tool must not leave it
    // pointing agents at a tool that doesn't exist.
    [Test]
    public static void EveryToolTheAgentInstructionsMentionExists()
    {
        var instructions = AgentInstructionsTemplate.Build(
            "Project",
            "/tmp/Project/bin/Debug/net481/Project.dll",
            3294,
            hasDebugTask: true,
            flatpakSandboxed: true
        );
        var toolNames = McpTools.All.Select(tool => tool.Name).ToHashSet();

        var mentioned = Regex
            .Matches(instructions, "`([a-z]+(?:_[a-z]+)+)`")
            .Cast<Match>()
            .Select(match => match.Groups[1].Value)
            .ToList();

        Assert.ThatCollection(mentioned).Is.Not.Empty();
        foreach (var name in mentioned)
        {
            Assert.ThatCollection(toolNames).Does.Contain(name);
        }
    }

    [Test]
    public static void DecompiledMarksTheHighlightedLine()
    {
        var result = McpTools.Decompiled(
            DecompiledMethod.Ok("void M()\n{\n    Boom();\n}", 3, "/mods/Some.dll")
        );

        var lines = result.Text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        Assert.That(lines[0]).Is.EqualTo("// Assembly: /mods/Some.dll");
        Assert.That(lines[2]).Is.EqualTo("{");
        Assert.That(lines[3]).Is.EqualTo("    Boom();" + McpTools.HighlightMarker);
    }

    [Test]
    public static void DecompiledThrowsTheDecompilationError() =>
        Assert
            .ThatFunc(() => McpTools.Decompiled(DecompiledMethod.Failed("could not decompile")))
            .Does.Throw();
}
