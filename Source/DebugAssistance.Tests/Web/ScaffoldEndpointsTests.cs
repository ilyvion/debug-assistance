using DebugAssistance.Capture;
using DebugAssistance.PromptGeneration;
using DebugAssistance.Web;
using DevTools.Testing;

namespace DebugAssistance.Tests.Web;

[TestFixture(TestType.MainMenu)]
internal sealed class ScaffoldEndpointsTests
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

        Expect.IsTrue(result.Success);
        Expect.IsEmpty(result.AgentFiles);
        Expect.IsFalse(File.Exists(Path.Combine(dir, "MyPatch", "CLAUDE.md")));
    }

    [Test]
    public static void WritesOnlyTheAgentInstructionsWithoutASource()
    {
        var dir = UniqueFixtureDirectory();

        var result = WithAiPromptGenerator(
            true,
            () => ScaffoldEndpoints.ScaffoldProject(dir, "MyPatch", null, sourceId: null)
        );

        Expect.AreEqual(1, result.AgentFiles.Count);
        var instructions = File.ReadAllText(
            Path.Combine(dir, "MyPatch", AgentInstructionsTemplate.FileName)
        );
        Expect.IsTrue(
            instructions.Contains(result.ExpectedAssemblyPath.OrThrow(), StringComparison.Ordinal)
        );
        Expect.IsFalse(
            instructions.Contains(
                AgentInstructionsTemplate.DebugTaskFileName,
                StringComparison.Ordinal
            )
        );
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

            Expect.IsTrue(result.AgentFiles.Contains(AgentInstructionsTemplate.DebugTaskFileName));
            var debugTask = File.ReadAllText(
                Path.Combine(dir, "MyPatch", AgentInstructionsTemplate.DebugTaskFileName)
            );
            Expect.IsTrue(debugTask.Contains(error.Code, StringComparison.Ordinal));
            Expect.IsTrue(debugTask.Contains(error.Message, StringComparison.Ordinal));
            Expect.IsTrue(
                File.ReadAllText(Path.Combine(dir, "MyPatch", AgentInstructionsTemplate.FileName))
                    .Contains(AgentInstructionsTemplate.DebugTaskFileName, StringComparison.Ordinal)
            );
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

        Expect.AreEqual(1, result.AgentFiles.Count);
        Expect.IsFalse(
            File.Exists(Path.Combine(dir, "MyPatch", AgentInstructionsTemplate.DebugTaskFileName))
        );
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

        Expect.IsFalse(result.Success);
        Expect.IsEmpty(result.AgentFiles);
    }
}
