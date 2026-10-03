using System.Text.RegularExpressions;
using DebugAssistance.Decompilation;
using DebugAssistance.Mcp;
using DebugAssistance.PromptGeneration;
using DevTools.Testing;

namespace DebugAssistance.Tests.Mcp;

[TestFixture(TestType.MainMenu)]
internal sealed class McpToolsTests
{
    [Test]
    public static void ToolNamesAreUnique() =>
        Expect.AreEqual(
            McpTools.All.Count,
            McpTools.All.Select(tool => tool.Name).Distinct().Count()
        );

    [Test]
    public static void EveryToolTakesAnObject() =>
        Expect.IsTrue(McpTools.All.All(tool => (string?)tool.InputSchema["type"] == "object"));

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
            flatpakSandboxed: true,
            flatpakHostTmpPath: "/run/user/1000/.flatpak/com.valvesoftware.Steam/tmp"
        );
        var toolNames = McpTools.All.Select(tool => tool.Name).ToHashSet();

        var mentioned = Regex
            .Matches(instructions, "`([a-z]+(?:_[a-z]+)+)`")
            .Cast<Match>()
            .Select(match => match.Groups[1].Value)
            .ToList();

        Expect.IsNotEmpty(mentioned);
        foreach (var name in mentioned)
        {
            Expect.IsTrue(toolNames.Contains(name));
        }
    }

    [Test]
    public static void DecompiledMarksTheHighlightedLine()
    {
        var result = McpTools.Decompiled(
            DecompiledMethod.Ok("void M()\n{\n    Boom();\n}", 3, "/mods/Some.dll")
        );

        var lines = result.Text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        Expect.AreEqual("// Assembly: /mods/Some.dll", lines[0]);
        Expect.AreEqual("{", lines[2]);
        Expect.AreEqual("    Boom();" + McpTools.HighlightMarker, lines[3]);
    }

    [Test]
    public static void DecompiledThrowsTheDecompilationError() =>
        Expect.Throws<Exception>(() =>
            McpTools.Decompiled(DecompiledMethod.Failed("could not decompile"))
        );

    [Test]
    public static void WithNoteAppendsTheNoteToTheResult() =>
        Expect.AreEqual(
            "{}\n\nThe note",
            McpTools.WithNote(() => new McpToolResult("{}"), "The note").Text
        );

    [Test]
    public static void WithNoteAppendsTheNoteToTheError()
    {
        var error = Expect.Throws<McpToolException>(() =>
            McpTools.WithNote(() => throw new McpToolException("Not found"), "The note")
        );

        Expect.AreEqual("Not found\n\nThe note", error.Message);
    }
}
