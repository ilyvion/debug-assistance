using DebugAssistance.Mcp;
using DevTools.Testing;
using Newtonsoft.Json.Linq;

namespace DebugAssistance.Tests.Mcp;

// On 1.6 and earlier a change reaches Application.runInBackground on the game's next frame, after
// these tests have finished; MainThreadQueue isn't drained here, as it also holds other tests'
// actions.
[TestFixture(TestType.MainMenu)]
internal sealed class McpGameSettingToolsTests
{
    private static JObject RunInBackground(JObject arguments) =>
        JObject.Parse(
            McpTools
                .All.Single(tool => tool.Name == "run_in_background")
                .Handler(new(arguments))
                .Text
        );

    [Test]
    public static void WithoutEnabledItOnlyReadsTheOption()
    {
        var original = Prefs.RunInBackground;

        var result = RunInBackground([]);

        Expect.AreEqual(original, (bool)result["enabled"]!);
        Expect.AreEqual(original, Prefs.RunInBackground);
    }

    [Test]
    public static void EnabledChangesTheOption()
    {
        var original = Prefs.RunInBackground;
        try
        {
            var result = RunInBackground(new JObject { ["enabled"] = !original });

            Expect.AreEqual(!original, (bool)result["enabled"]!);
            Expect.AreEqual(!original, Prefs.RunInBackground);
#if v1_7_OR_GREATER
            Expect.AreEqual(!original, Application.runInBackground);
            Expect.IsFalse(result.ContainsKey("pending"));
#else
            Expect.IsTrue((bool)result["pending"]!);
#endif
        }
        finally
        {
            RunInBackgroundSetting.Set(original);
        }
    }

    [Test]
    public static void ItCanBeSetBackToItsPreviousValue()
    {
        var original = Prefs.RunInBackground;
        try
        {
            _ = RunInBackground(new JObject { ["enabled"] = !original });
            var result = RunInBackground(new JObject { ["enabled"] = original });

            Expect.AreEqual(original, (bool)result["enabled"]!);
            Expect.AreEqual(original, Prefs.RunInBackground);
#if v1_7_OR_GREATER
            Expect.AreEqual(original, Application.runInBackground);
#endif
        }
        finally
        {
            RunInBackgroundSetting.Set(original);
        }
    }

    [Test]
    public static void ANonBooleanEnabledIsAnError() =>
        Expect.Throws<McpToolException>(() => RunInBackground(new JObject { ["enabled"] = "yes" }));
}
