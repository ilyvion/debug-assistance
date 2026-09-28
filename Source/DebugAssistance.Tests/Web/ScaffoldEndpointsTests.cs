using DebugAssistance.Capture;
using DebugAssistance.PromptGeneration;
using DebugAssistance.Web;
using RimTestRedux;

namespace DebugAssistance.Tests.Web;

[TestSuite]
internal static class ScaffoldEndpointsTests
{
    private static string UniqueFixtureDirectory() =>
        Path.Combine(
            Path.GetTempPath(),
            "DebugAssistanceTests",
            $"ScaffoldEndpoints_{Guid.NewGuid():N}"
        );

    private static T WithAiPromptGenerator<T>(bool enabled, Func<T> action)
    {
        var settings = DebugAssistanceMod.Settings;
        var previous = settings.AiPromptGeneratorEnabled;
        settings.AiPromptGeneratorEnabled = enabled;
        try
        {
            return action();
        }
        finally
        {
            settings.AiPromptGeneratorEnabled = previous;
        }
    }

    [Test]
    public static void WritesNoAgentFilesWhileAiPromptButtonsAreDisabled()
    {
        var dir = UniqueFixtureDirectory();

        var result = WithAiPromptGenerator(
            false,
            () => ScaffoldEndpoints.ScaffoldProject(dir, "MyPatch", null, sourceId: null)
        );

        Assert.That(result.Success).Is.True();
        Assert.ThatCollection(result.AgentFiles).Is.Empty();
        Assert.That(File.Exists(Path.Combine(dir, "MyPatch", "CLAUDE.md"))).Is.False();
    }

    [Test]
    public static void WritesOnlyTheAgentInstructionsWithoutASource()
    {
        var dir = UniqueFixtureDirectory();

        var result = WithAiPromptGenerator(
            true,
            () => ScaffoldEndpoints.ScaffoldProject(dir, "MyPatch", null, sourceId: null)
        );

        Assert.ThatCollection(result.AgentFiles).Has.Count(1);
        var instructions = File.ReadAllText(
            Path.Combine(dir, "MyPatch", AgentInstructionsTemplate.FileName)
        );
        Assert
            .That(instructions.Contains(result.ExpectedAssemblyPath, StringComparison.Ordinal))
            .Is.True();
        Assert
            .That(
                instructions.Contains(
                    AgentInstructionsTemplate.DebugTaskFileName,
                    StringComparison.Ordinal
                )
            )
            .Is.False();
    }

    [Test]
    public static void WritesADebugTaskForTheCapturedErrorTheSourceIdNames()
    {
        var dir = UniqueFixtureDirectory();
        var error = DebugAssistanceMod.CaptureStore.Add(
            new CapturedError(
                "System.Exception",
                $"scaffold fixture {Guid.NewGuid():N}",
                "trace",
                [],
                DateTime.UtcNow
            )
        );
        try
        {
            var result = WithAiPromptGenerator(
                true,
                () => ScaffoldEndpoints.ScaffoldProject(dir, "MyPatch", null, error.Code)
            );

            Assert
                .ThatCollection(result.AgentFiles)
                .Does.Contain(AgentInstructionsTemplate.DebugTaskFileName);
            var debugTask = File.ReadAllText(
                Path.Combine(dir, "MyPatch", AgentInstructionsTemplate.DebugTaskFileName)
            );
            Assert.That(debugTask.Contains(error.Code, StringComparison.Ordinal)).Is.True();
            Assert.That(debugTask.Contains(error.Message, StringComparison.Ordinal)).Is.True();
            Assert
                .That(
                    File.ReadAllText(
                            Path.Combine(dir, "MyPatch", AgentInstructionsTemplate.FileName)
                        )
                        .Contains(
                            AgentInstructionsTemplate.DebugTaskFileName,
                            StringComparison.Ordinal
                        )
                )
                .Is.True();
        }
        finally
        {
            _ = DebugAssistanceMod.CaptureStore.Remove(error.DedupeKey);
        }
    }

    [Test]
    public static void WritesNoDebugTaskWhenTheSourceIdMatchesNothing()
    {
        var dir = UniqueFixtureDirectory();

        var result = WithAiPromptGenerator(
            true,
            () => ScaffoldEndpoints.ScaffoldProject(dir, "MyPatch", null, "no-such-entry")
        );

        Assert.ThatCollection(result.AgentFiles).Has.Count(1);
        Assert
            .That(
                File.Exists(
                    Path.Combine(dir, "MyPatch", AgentInstructionsTemplate.DebugTaskFileName)
                )
            )
            .Is.False();
    }

    [Test]
    public static void ReportsNoAgentFilesWhenScaffoldingFails()
    {
        var result = WithAiPromptGenerator(
            true,
            () =>
                ScaffoldEndpoints.ScaffoldProject(
                    UniqueFixtureDirectory(),
                    "Invalid/Name*",
                    null,
                    sourceId: null
                )
        );

        Assert.That(result.Success).Is.False();
        Assert.ThatCollection(result.AgentFiles).Is.Empty();
    }
}
