using DebugAssistance.PromptGeneration;
using DevTools.Testing;

namespace DebugAssistance.Tests.PromptGeneration;

[TestFixture(TestType.MainMenu)]
internal sealed class AgentInstructionsTemplateTests
{
    private static string Build(bool flatpakSandboxed, string? flatpakHostTmpPath = null) =>
        AgentInstructionsTemplate.Build(
            "Project",
            "/tmp/Project/bin/Debug/net481/Project.dll",
            3294,
            hasDebugTask: false,
            flatpakSandboxed,
            flatpakHostTmpPath
        );

    [Test]
    public static void SandboxedInstructionsExplainHowToReachTheGamesPaths()
    {
        var instructions = Build(flatpakSandboxed: true);

        Expect.IsTrue(instructions.Contains("## File paths", StringComparison.Ordinal));
        Expect.IsTrue(
            instructions.Contains("`ss -Hltnp 'sport = :3294'`", StringComparison.Ordinal)
        );
        Expect.IsTrue(instructions.Contains("/proc/<pid>/root", StringComparison.Ordinal));
    }

    [Test]
    public static void TheLoopAsksTheUserToRunTheGame()
    {
        var instructions = Build(flatpakSandboxed: false);

        Expect.IsTrue(
            instructions.Contains(
                "4. Ask the user to make the game run the code you want to observe",
                StringComparison.Ordinal
            )
        );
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
            flatpakSandboxed: true,
            flatpakHostTmpPath: null
        );

        Expect.IsFalse(
            withoutTask.Contains(
                AgentInstructionsTemplate.DebugTaskFileName,
                StringComparison.Ordinal
            )
        );
        Expect.IsTrue(
            withTask.Contains(
                $"in `{AgentInstructionsTemplate.DebugTaskFileName}` and in the MCP tools'",
                StringComparison.Ordinal
            )
        );
    }

    [Test]
    public static void UnsandboxedInstructionsLeaveOutTheFilePathsSection()
    {
        var instructions = Build(flatpakSandboxed: false);

        Expect.IsFalse(instructions.Contains("## File paths", StringComparison.Ordinal));
        Expect.IsFalse(instructions.Contains("/proc/<pid>/root", StringComparison.Ordinal));
    }

    [Test]
    public static void SandboxedInstructionsNameTheHostTmpPathWhenKnown()
    {
        var instructions = Build(
            flatpakSandboxed: true,
            "/run/user/1000/.flatpak/com.valvesoftware.Steam/tmp"
        );

        Expect.IsTrue(
            instructions.Contains(
                "`/run/user/1000/.flatpak/com.valvesoftware.Steam/tmp/Some.dll`",
                StringComparison.Ordinal
            )
        );
    }

    [Test]
    public static void SandboxedInstructionsLeaveOutTheHostTmpPathWhenUnknown() =>
        Expect.IsFalse(
            Build(flatpakSandboxed: true).Contains("is also at", StringComparison.Ordinal)
        );
}
