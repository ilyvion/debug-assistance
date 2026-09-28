using DebugAssistance.PromptGeneration;
using RimTestRedux;

namespace DebugAssistance.Tests.PromptGeneration;

[TestSuite]
internal static class AgentInstructionsTemplateTests
{
    private static string Build(bool flatpakSandboxed) =>
        AgentInstructionsTemplate.Build(
            "Project",
            "/tmp/Project/bin/Debug/net481/Project.dll",
            3294,
            hasDebugTask: false,
            flatpakSandboxed
        );

    [Test]
    public static void SandboxedInstructionsExplainHowToReachTheGamesPaths()
    {
        var instructions = Build(flatpakSandboxed: true);

        Assert.That(instructions.Contains("## File paths", StringComparison.Ordinal)).Is.True();
        Assert
            .That(instructions.Contains("`ss -Hltnp 'sport = :3294'`", StringComparison.Ordinal))
            .Is.True();
        Assert.That(instructions.Contains("/proc/<pid>/root", StringComparison.Ordinal)).Is.True();
    }

    [Test]
    public static void TheLoopAsksTheUserToRunTheGame()
    {
        var instructions = Build(flatpakSandboxed: false);

        Assert
            .That(
                instructions.Contains(
                    "4. Ask the user to make the game run the code you want to observe",
                    StringComparison.Ordinal
                )
            )
            .Is.True();
    }

    [Test]
    public static void SandboxedInstructionsMentionTheDebugTaskOnlyWhenThereIsOne()
    {
        var withoutTask = Build(flatpakSandboxed: true);
        var withTask = AgentInstructionsTemplate.Build(
            "Project",
            "/tmp/Project/bin/Debug/net481/Project.dll",
            3294,
            hasDebugTask: true,
            flatpakSandboxed: true
        );

        Assert
            .That(
                withoutTask.Contains(
                    AgentInstructionsTemplate.DebugTaskFileName,
                    StringComparison.Ordinal
                )
            )
            .Is.False();
        Assert
            .That(
                withTask.Contains(
                    $"in `{AgentInstructionsTemplate.DebugTaskFileName}` and in the MCP tools'",
                    StringComparison.Ordinal
                )
            )
            .Is.True();
    }

    [Test]
    public static void UnsandboxedInstructionsLeaveOutTheFilePathsSection()
    {
        var instructions = Build(flatpakSandboxed: false);

        Assert.That(instructions.Contains("## File paths", StringComparison.Ordinal)).Is.False();
        Assert.That(instructions.Contains("/proc/<pid>/root", StringComparison.Ordinal)).Is.False();
    }
}
