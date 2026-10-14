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
        bool hasDebugTask,
        bool flatpakSandboxed,
        string? flatpakHostTmpPath
    )
    {
        var sb = new StringBuilder();

        _ = sb.AppendLine("# " + projectName);
        _ = sb.AppendLine();
        _ = sb.AppendLine(
            "This is a DebugAssistance hot patch project: a Harmony patch assembly for RimWorld that is built "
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
            "Run `dotnet build` in this directory. The assembly is written to `"
                + expectedAssemblyPath
                + "`."
        );
        _ = sb.AppendLine();

        if (flatpakSandboxed)
        {
            _ = sb.AppendLine("## File paths");
            _ = sb.AppendLine();
            var pathSources = hasDebugTask
                ? $"this file, in `{DebugTaskFileName}` and in the MCP tools' results"
                : "this file and in the MCP tools' results";
            _ = sb.AppendLine(
                $"RimWorld runs inside a Flatpak sandbox. The paths in {pathSources} are the paths "
                    + "as the game sees them; outside the sandbox the same path can be missing or be a different "
                    + "file. To reach one from outside, put `/proc/<pid>/root` in front of the path, "
                    + "e.g. `/proc/<pid>/root/tmp/Some.dll` for the game's `/tmp/Some.dll`, where "
                    + "`<pid>` is the process ID of the game instance whose MCP server you use: "
                    + $"`ss -Hltnp 'sport = :{port}'` shows it as `pid=<pid>`. Several instances of "
                    + "the game can be running at once, and the process ID changes whenever the game "
                    + "restarts. Paths passed to the MCP tools, such as "
                    + "`load_assembly`'s, must be the game's own paths, without that prefix."
            );
            if (flatpakHostTmpPath is not null)
            {
                _ = sb.AppendLine();
                _ = sb.AppendLine(
                    "The game's `/tmp` is also at `"
                        + flatpakHostTmpPath
                        + "` outside the sandbox, so the game's `/tmp/Some.dll` is `"
                        + flatpakHostTmpPath
                        + "/Some.dll` there."
                );
            }
            _ = sb.AppendLine();
        }

        _ = sb.AppendLine("## Working with the running game");
        _ = sb.AppendLine();
        _ = sb.AppendLine(
            "Use the DebugAssistance MCP server's tools to work with the running game (it is usually "
                + "configured under the name `debug-assistance`). Do not call DebugAssistance's web "
                + "endpoints directly. If those tools aren't available, stop and ask the user to set "
                + "it up: turn on 'Enable MCP server for AI agents' in DebugAssistance's mod settings, "
                + "then add the server to the agent."
        );
        _ = sb.AppendLine();
        _ = sb.AppendLine("The loop:");
        _ = sb.AppendLine();
        _ = sb.AppendLine(
            "1. Note `latestSequence` from `get_recent_log`, so you can later read only what was "
                + "logged since."
        );
        _ = sb.AppendLine("2. Write or change the patches in `Patches.cs`, then `dotnet build`.");
        _ = sb.AppendLine(
            $"3. The first time, call `load_assembly` with the path `{expectedAssemblyPath}`, then "
                + "`set_assembly_watch` with `watching: true`. From then on, every build is reloaded "
                + "automatically a few seconds after it finishes; `list_loaded_assemblies` shows "
                + "the generation now loaded and the latest automatic reload's result, including any "
                + "error. Each load removes the patches the previous build applied and applies every "
                + "patch the new build declares with `[HarmonyPatch]` attributes or "
                + "`TargetMethod`/`TargetMethods`."
        );
        _ = sb.AppendLine(
            "4. Ask the user to make the game run the code you want to observe, and wait for them "
                + "to say they have. Expect the game to be paused while you work: most game code only "
                + "runs while a game is loaded and unpaused, so tell the user what to do, e.g. load a "
                + "save, unpause for a while, or do whatever triggers the problem. If the game's 'Run "
                + "in background' option is off, the game stops updating while its window is "
                + "unfocused; check it with `run_in_background` first, turn it on if needed, and set "
                + "it back to its previous value once you are done. Do not continue the task until "
                + "the user tells you the results are ready to be inspected."
        );
        _ = sb.AppendLine(
            "5. Inspect the results: `get_recent_log` with `afterSequence` set to the noted "
                + "`latestSequence` for what was logged since (e.g. by your patches' "
                + "`Log.Message`/`Log.Warning`/`Log.Error` calls), `list_errors`/`get_error` for "
                + "captured errors, `list_probe_hits`/`get_probe_hit` for captured call stacks, and "
                + "`decompile_error_frame`/`decompile_probe_hit_frame` for the game's and mods' source "
                + "(as originally written, or as currently patched with `patched: true`)."
        );
        _ = sb.AppendLine("6. Repeat until the task is done.");
        _ = sb.AppendLine();

        _ = sb.AppendLine("## Useful to know");
        _ = sb.AppendLine();
        _ = sb.AppendLine(
            "- Methods are passed to the tools as `{ assemblyFullName, metadataToken }`. Find them "
                + "with `search_methods`, or take them from a stack frame's `patchTarget` in "
                + "`get_error`/`get_probe_hit`; both name the assembly by an index into their "
                + "result's `assemblies` list."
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
            "- Patches change the live game immediately and are not sandboxed. Remove patches that "
                + "are no longer needed with `remove_patches` (`list_active_patches` lists them)."
        );

        return sb.ToString();
    }
}
