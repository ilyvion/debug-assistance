using static DebugAssistance.Mcp.McpSchema;

namespace DebugAssistance.Mcp;

// Tools for game options that decide whether the game keeps running while the agent works.
internal static class McpGameSettingTools
{
    internal static IEnumerable<McpTool> Tools() =>
        [
            new(
                "run_in_background",
                "Reads the game's 'Run in background' option, or turns it on or off with enabled. "
                    + "While it is off and the game window isn't focused (e.g. while the player is in "
                    + "another window), the game stops updating: patched and probed methods aren't "
                    + "called and nothing is logged, so probes and patches can look like they never "
                    + "fire. Check it before relying on probes or patches running; if it is off, either "
                    + "turn it on or ask the player to keep the game window focused. When you turn it "
                    + "on, remember its previous value and set it back to that once you are done "
                    + "probing, patching, logging or checking. Changes last only for this game session "
                    + "and aren't saved to the player's settings. pending: true means the change hasn't "
                    + "reached the game yet, which happens on RimWorld 1.6 and earlier while the game "
                    + "is idle for being unfocused; the player has to click on the game window once for "
                    + "it to take effect.",
                Object(
                    P(
                        "enabled",
                        Boolean(
                            "true to turn it on, false to turn it off; leave out to only read it."
                        )
                    )
                ),
                RunInBackground
            ),
        ];

    private static McpToolResult RunInBackground(McpArgs args)
    {
        var enabled = args.OptionalBool("enabled", RunInBackgroundSetting.Enabled);
        if (enabled != RunInBackgroundSetting.Enabled)
        {
            RunInBackgroundSetting.Set(enabled);
        }
        return McpToolResult.Json(
            new RunInBackgroundDto
            {
                Enabled = RunInBackgroundSetting.Enabled,
                Pending = RunInBackgroundSetting.InEffect ? null : true,
            }
        );
    }
}
