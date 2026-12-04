# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [0.4.2] - 2026-12-04

### Dependencies

- ilyvion's Laboratory: v0.27.0

> [!IMPORTANT]  
> This release requires an update to ilyvion's Laboratory!

### Fixed

- The number fields in the mod settings (port, captured entries, probe invocations and search cache limits) now show your saved values after restarting RimWorld instead of the defaults.
- Patch projects generated on RimWorld 1.7 now target RimWorld 1.7, .NET 10 and Harmony 3 instead of RimWorld 1.6, .NET Framework 4.8.1 and Harmony 2. Projects you've already generated aren't changed; generate a new one to get the right setup.
- The convenience patches that log something, such as 'Print all arguments' and 'Print return value', no longer make the patched method throw when a value can't be turned into text. The log shows which type failed and with what exception in place of that value.
- A probe that stops itself, either at its invocation limit or because it failed, no longer makes the probed method throw when the probe can't be removed from it, for example because another mod's patch on the same method no longer works. The log shows why the probe couldn't be removed, and also the original problem if the probe failed.
- All of the mod's own log messages now start with '[Debug Assistance]', so you can find them with a single search. Messages from the logging convenience patches keep their own tags, such as '[DebugAssistance(PrintArguments)]'.
- 'Replace' patches on instance (non-static) methods work on RimWorld 1.7. Applying one failed with the error 'Failed to adapt the replacement method into a static call'.
- Applying a logging convenience patch, such as 'Print all arguments' or 'Log method call', to the game's own logging methods or anything they call no longer crashes the game at the next log message. Calls made while such a patch is writing its own message aren't logged.
- Removing a probe always stops it. If another mod's patch on the same method no longer worked, the removal failed with an error and the probe kept recording calls even though it was no longer listed.
- Probing a method again after its previous probe stopped but couldn't be fully removed no longer counts every call twice.
- Removing a stopped probe from the list no longer makes a newer probe on the same method stop recording calls.
- Probing a method that probes themselves use to record calls, such as some of Harmony's own methods, can no longer crash the game. Calls made by a probe while it's recording aren't counted.
- Adding a probe to a method at the same moment as its previous probe stops, or as another probe is being added to it (for example by you and an AI agent), no longer leaves a probe that's listed as active but never records anything, or that counts every call twice.

## [0.4.1] - 2026-10-17

### Fixed

- The game no longer crashes during startup on RimWorld 1.7 when DebugAssistance's web server port is already in use, for example by another running copy of RimWorld. The error explaining the problem now appears in the log once the game has finished loading.

## [0.4.0] - 2026-10-16

### Dependencies

- ilyvion's Laboratory: v0.25.1

> [!IMPORTANT]  
> This release requires an update to ilyvion's Laboratory!

### Added

- Support for RimWorld 1.7.
- AI agents connected through the MCP server can now check and change the game's 'Run in background' option. While it's off, the game stops running whenever its window isn't focused, so probes and patches don't fire while you're in another window talking to the agent. The agent is told to turn it on only while it needs it and to put it back afterwards. The change isn't saved to your settings, so your own setting is back the next time you start the game. On RimWorld 1.6, turning it on while the game is in the background only takes effect after you click on the game window once.
- Generated patch projects' CLAUDE.md now tells the agent to check 'Run in background' before asking you to trigger the code it wants to observe.

### Fixed

- A probe that runs into a problem while recording a call now stops itself and logs the problem, instead of making the probed method throw on every call. The Active probes panel shows that it stopped because it failed.
- If the web server's port is already in use, DebugAssistance now logs a clear error explaining what happened and how to pick a different port, instead of crashing the game on RimWorld 1.7 or failing silently on 1.6.

## [0.3.0] - 2026-10-11

### Added

- A 'Reload automatically when rebuilt' checkbox for the loaded patch assembly in the Hot Patch view. While it's on, rebuilding the assembly reloads it and syncs its patches by itself once the build has finished writing the file, without going back to the browser to click Reload. The result shows up in the Hot Patch view and as an in-game message, including when the reload failed. Assemblies set to reload automatically are marked in the 'Already loaded assemblies' list. The setting lasts until the game is closed.
- An MCP server for AI agents such as Claude Code, turned on with the new 'Enable MCP server for AI agents' mod setting (off by default) and added to the agent as an HTTP MCP server at `http://localhost:3294/mcp` (with your configured port). A connected agent can do most of what the web UI does by itself: list and inspect captured errors and probe hits, decompile their stack frames (as originally written or as currently patched), add and remove probes, search for methods, generate a patch project, load a patch assembly and have it reload automatically when rebuilt, and apply and remove patches, including convenience patches. It can also read the game's recent log messages, so it sees what its own patches print with `Log.Message`. Like the Hot Patch view, it can change the running game with no sandboxing.
- Every captured error and probe hit now has a short code (e.g. 'K7Q2XM'), shown in its list entry and at the top of its details with a copy button, so you can tell an AI agent which one you mean, e.g. 'find the root cause of error K7Q2XM'. Codes are kept when captures are saved and loaded, can be typed into the error list's filter, and are included in generated AI prompts.
- While 'Enable AI prompt buttons' is on, generated patch projects include a CLAUDE.md that tells AI agents how to build the project and work with the running game through the MCP server. A project generated from an error or probe hit also gets a DEBUG-TASK.md describing it, so you can open the project in your agent and ask it to work on DEBUG-TASK.md. When RimWorld runs inside a Flatpak sandbox on Linux (such as Flatpak Steam), the CLAUDE.md also tells the agent how to reach the paths the game reports from outside the sandbox, including where the game's `/tmp` is outside it (e.g. `/run/user/1000/.flatpak/com.valvesoftware.Steam/tmp`), and MCP tools given a path under `/tmp` remind the agent of this in their results.
- Loading a patch assembly now also picks up patch classes that find their target with a `TargetMethod` or `TargetMethods` method (or a `[HarmonyTargetMethod]`/`[HarmonyTargetMethods]` one) instead of naming it in `[HarmonyPatch]`. With `TargetMethods`, each patch method is offered once for every method it returns. Patch methods simply named `Prefix`, `Postfix`, `Transpiler` or `Finalizer` are now recognized without a `[HarmonyPrefix]`-style attribute, and `[HarmonyPatch]` targets such as property getters and setters are now found too, the same way Harmony finds them.

### Changed

- Loading or reloading a patch assembly in the Hot Patch view now syncs its patches automatically instead of asking through two dialogs: patches from earlier builds of the same file are removed, every patch the new build declares with `[HarmonyPatch]` attributes is applied, and patches you picked by hand are re-applied to the new build's method with the same name and parameters. A summary under the Load button lists what was replaced, added, removed, and anything that couldn't be carried over (with the reason). Pre-configured patches you uncheck in the checklist, or remove from the active patches list, stay left out on later loads. The previous step-by-step flow is still available through the new 'Advanced load…' button.

### Fixed

- Decompilation no longer breaks for the rest of the session when another mod ships its own copy of `System.Memory`/`System.Collections.Immutable`. DebugAssistance now bundles its decompiler and JSON libraries inside its own assembly instead of shipping them as separate DLLs that could get mixed up with another mod's copies.
- 'Decompile all' on an error now also decompiles the methods in its 'Root cause' and 'Caused by' stack traces, not just the outer one. The button also shows up now when only an inner exception has decompilable frames.

## [0.2.0] - 2026-09-27

### Added

- Probes: on the Hot Patch view, pick a method and click 'Add probe' to record who calls it and from where, without needing an error to happen. Any stack frame shown in an error or a probe hit also gets its own 'Probe this method' button for the same purpose. Each unique call stack that invokes the method is captured once, with a running count of total and unique calls shown in an 'Active probes' panel that keeps itself up to date while you're on the Hot Patch view; a probe stops tracking automatically once it's recorded a very large number of calls, to keep the overhead bounded. Captured probe hits get their own 'Probes' section, where they can be decompiled, used to jump into Hot Patch on any frame, and turned into an AI prompt, the same as captured errors. Errors, Hot Patch, and Probes are all presented as equal, side-by-side pages via a shared set of tabs.
- A 'Replace' patch type in the Hot Patch view, alongside Prefix/Postfix/Transpiler/Finalizer: pick a method from a loaded (e.g. rebuilt, bug-fixed) assembly with the same signature as a target method, and it runs completely in place of the target's own body — no need to hand-write a prefix that skips the original and copies out the result yourself.
- Checkboxes on the Hot Patch view's active patches list, with a 'Select all' toggle and a 'Remove selected' button, so multiple patches can be removed together with a single confirmation instead of one at a time.
- Generated patch projects now come with `[HarmonyPatch]`/`[HarmonyPrefix]`/`[HarmonyPostfix]`/`[HarmonyTranspiler]`/`[HarmonyFinalizer]` attributes already filled in for the target method. Loading (or reloading) an assembly built from such a project now detects these attributes and offers a checklist of the pre-configured target/patch method/patch type combinations to apply, so re-using a previously created patch project no longer requires re-picking the target method, patch method, and patch type by hand every time.
- A 'Use a convenience patch…' button in the Hot Patch view's 'Patch method' section offers ready-made patches for common debugging needs, applied against the target method above with one click instead of writing a custom patch: skip a method entirely, catch and log its exceptions, print its arguments or return value, log every call to it (with or without a stack trace), or force its return value to null. A 'Rescan' button in that dialog picks up new convenience patches from mods or hot-patch assemblies loaded since the panel opened. Mod authors and scaffolded patch projects can offer their own by marking a static method with `[ConveniencePatch]`.

### Changed

- The Hot Patch view's active patches list is easier to scan when many patches are applied: each entry now shows a color-coded badge for the patch type, the target method as the prominent line, and the patch method/source assembly on a smaller line below it, with long names truncated (hover to see the full name) instead of wrapping across several lines.
- The Errors, Hot Patch, and Probes pages now share the exact same header layout: every page shows its own subheader alongside the shared tabs, and the theme picker is now available from the Hot Patch and Probes pages too, not just Errors.
- Removing one or more active patches now opens the same kind of checklist dialog as applying pre-configured patches, instead of an inline confirmation in the active patches list.
- Reloading a patch assembly that still has patches active from its previous load now opens a checklist dialog to choose which of those patches to remove and which to keep running, instead of an all-or-nothing choice.
- Searching for a method in the target-method or patch-method picker now puts the most likely matches first (an exact name beats a name that merely contains your search) instead of an arbitrary order, and highlights the part of the type and method name that matched, so it's clear at a glance why each result showed up. A 'Highlight matches' checkbox next to each picker's header, checked by default, turns this highlighting off if it's not to your taste.
- A broad search in the target-method or patch-method picker (e.g. one matching hundreds of methods) no longer loads every result at once, which could make the page sluggish. Only the first 10 results are shown, with a 'Load more' button to fetch the next 10; repeating or narrowing a recent search reuses its cached results instead of searching again. Two new mod settings, 'Method search cache lifetime' and 'Method search cache size' (defaulting to 3 minutes and 20 searches), control how long and how many recent searches are kept cached.

### Fixed

- Generating a patch project for a method that references types from another mod no longer produces a project that fails to build: the scaffolded .csproj now automatically references that mod's assembly, and publicizes it if the referenced types are internal or private.
- In the Hot Patch view's 'Patch method' browser, navigating back up to a type or namespace after changing the target method (or Prefix/Postfix/etc.) no longer shows the old, now-outdated list of compatible types and methods.
- Applying a hot patch after reloading the same patch assembly several times in a row no longer sometimes fails with 'Unexpected null in ...' (or silently applies against a stale, previously-loaded version of your patch method).
- In the Error Inspector's stack frame listing, each applied patch now shows its fully qualified type and method name instead of just the method name.
- The Hot Patch view's target-method picker now lists constructors alongside ordinary methods, shown as `TypeName(parameters)`. Previously constructors never appeared in the list at all, so they couldn't be picked as a patch target.
- Searching a type's own name plus its constructor (e.g. `Pawn.Pawn`) in the method pickers now finds its constructors, matching how searching just the type name alone already did. A type's static constructor is now shown as `static TypeName()` so it's no longer indistinguishable from its parameterless instance constructor.
- Searching in the target-method or patch-method picker while browsing inside a specific assembly, namespace, or type now puts methods declared there ahead of equally-matching methods elsewhere, instead of treating every loaded method as equally relevant. For example, searching 'Draw' while browsing `Pawn`'s own methods now puts `Pawn.Draw` ahead of an unrelated `DrawStyle.Draw`.

## [0.1.0] - 2026-09-10

### Added

- An Error Inspector for browsing captured errors, with inline decompilation of stack frames and applied Harmony patches.
- A Hot Patch view for hot-loading assemblies with patches and applying them live, without restarting the game, as well as a button to scaffold a ready-to-build patch project for a given target method.

[Unreleased]: https://github.com/ilyvion/debug-assistance/compare/v0.4.2...HEAD
[0.4.2]: https://github.com/ilyvion/debug-assistance/compare/v0.4.1..v0.4.2
[0.4.1]: https://github.com/ilyvion/debug-assistance/compare/v0.4.0..v0.4.1
[0.4.0]: https://github.com/ilyvion/debug-assistance/compare/v0.3.0..v0.4.0
[0.3.0]: https://github.com/ilyvion/debug-assistance/compare/v0.2.0..v0.3.0
[0.2.0]: https://github.com/ilyvion/debug-assistance/compare/v0.1.0..v0.2.0
[0.1.0]: https://github.com/ilyvion/debug-assistance/releases/tag/v0.1.0
