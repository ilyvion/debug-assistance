using System.Text;

namespace DebugAssistance.PromptGeneration;

// The CLAUDE.md written into a scaffolded patch project: how to build it, and how an AI agent
// drives the build -> load -> observe loop against the running game through DebugAssistance's MCP
// server. Every `tool_name` it mentions must be one McpTools defines.
internal static class AgentInstructionsTemplate
{
    internal const string FileName = "CLAUDE.md";
    internal const string DebugTaskFileName = "DEBUG-TASK.md";

    internal static string Build(
        string projectName,
        string expectedAssemblyPath,
        int port,
        bool hasDebugTask
    )
    {
        var sb = new StringBuilder();

        _ = sb.AppendLine($"# {projectName}");
        _ = sb.AppendLine();
        _ = sb.AppendLine(
            "A DebugAssistance hot patch project: a Harmony patch assembly for RimWorld that is built "
                + "here and loaded into the already running game by the DebugAssistance mod, without "
                + "restarting it. The patches go in `Patches.cs`."
        );
        if (hasDebugTask)
        {
            _ = sb.AppendLine();
            _ = sb.AppendLine(
                $"The task to work on is described in `{DebugTaskFileName}`, which also says what the "
                    + "project was generated from."
            );
        }
        _ = sb.AppendLine();

        _ = sb.AppendLine("## Building");
        _ = sb.AppendLine();
        _ = sb.AppendLine(
            $"Run `dotnet build` in this directory. The assembly is written to `{expectedAssemblyPath}`."
        );
        _ = sb.AppendLine();

        _ = sb.AppendLine("## Working with the running game");
        _ = sb.AppendLine();
        _ = sb.AppendLine(
            "Use the DebugAssistance MCP server's tools to work with the running game (it is usually "
                + "configured under the name `debug-assistance`). Do not call DebugAssistance's web "
                + "endpoints directly. If those tools aren't available, stop and ask the user to set "
                + "it up: turn on 'Enable MCP server for AI agents' in DebugAssistance's mod settings, "
                + "then add the server to the agent, e.g. "
                + $"`claude mcp add --transport http debug-assistance http://localhost:{port}/mcp`."
        );
        _ = sb.AppendLine();
        _ = sb.AppendLine("The loop:");
        _ = sb.AppendLine();
        _ = sb.AppendLine("1. Write or change the patches in `Patches.cs`, then `dotnet build`.");
        _ = sb.AppendLine(
            $"2. The first time, call `load_assembly` with the path `{expectedAssemblyPath}`, then "
                + "`set_assembly_watch` with `watching: true`. From then on, every build is reloaded "
                + "automatically a few seconds after it finishes; `list_loaded_assemblies` shows "
                + "the generation now loaded and the latest automatic reload's result, including any "
                + "error. Each load removes the patches the previous build applied and applies every "
                + "patch the new build declares with `[HarmonyPatch]` attributes."
        );
        _ = sb.AppendLine(
            "3. Before a reload, note `latestSequence` from `get_recent_log`; afterwards, call "
                + "`get_recent_log` with `afterSequence` set to it to read only what was logged since "
                + "(e.g. by your patches' `Log.Message`/`Log.Warning`/`Log.Error` calls)."
        );
        _ = sb.AppendLine(
            "4. Inspect the results: `list_errors`/`get_error` for captured errors, "
                + "`list_probe_hits`/`get_probe_hit` for captured call stacks, and "
                + "`decompile_error_frame`/`decompile_probe_hit_frame` for the game's and mods' source "
                + "(as originally written, or as currently patched with `patched: true`)."
        );
        _ = sb.AppendLine("5. Repeat until the task is done.");
        _ = sb.AppendLine();

        _ = sb.AppendLine("## Useful to know");
        _ = sb.AppendLine();
        _ = sb.AppendLine(
            "- Methods are passed to the tools as `{ assemblyFullName, metadataToken }`. Find them "
                + "with `search_methods`, or take them from a stack frame's `patchTarget` in "
                + "`get_error`/`get_probe_hit`."
        );
        _ = sb.AppendLine(
            "- `add_probe` records every distinct call stack that calls a method, without writing "
                + "a patch; the stacks show up in `list_probe_hits`."
        );
        _ = sb.AppendLine(
            "- `list_convenience_patches`/`apply_convenience_patch` offer ready-made patches, such as "
                + "logging a method's arguments or return value, or catching its exceptions."
        );
        _ = sb.AppendLine(
            "- Most game code only runs while a game is loaded and unpaused. If nothing is happening, "
                + "ask the user to load a save or unpause, or to do whatever triggers the problem."
        );
        _ = sb.AppendLine(
            "- Patches change the live game immediately and are not sandboxed. Remove patches that "
                + "are no longer needed with `remove_patches` (`list_active_patches` lists them)."
        );

        return sb.ToString();
    }
}
