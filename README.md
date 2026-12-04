# Debug Assistance

A RimWorld mod that adds a web-based Error Inspector, Hot Patch view, and
method call probes for finding, understanding, and fixing mod errors without
restarting the game.

Open the Error Inspector from a new debug hotbar button, or by browsing
to `http://localhost:3294` (the port is configurable in mod settings, along
with an option to allow connections from other devices on your network). It
shows a filterable, sortable list of captured errors with per-frame mod
attribution, including which Harmony patches apply to each frame
individually. You can save the current set of errors to a file, and
load (merging or replacing) or delete a previously saved one. A toggle in
the list header (also available as a "Capture errors" checkbox in mod
settings) pauses capture without closing the inspector - already-captured
errors stay in place, and capture resumes as soon as you flip it back.
Errors logged directly to Unity rather than through RimWorld's own logging
(such as a texture dimension warning) aren't actionable from within this mod
and are excluded from capture by default; an "Ignore Unity-only errors"
setting lets you turn that back off.

Each error's detail view shows its inner-exception chain, if it has one, from
the root cause up to the exception that was actually thrown, each with its
own raw stack trace you can expand and copy.

Each stack frame, and each Harmony patch applied to it, has an inline
**Decompile** action that decompiles that method on the spot with syntax
highlighting and the crashing line highlighted and scrolled into view -
including the actual merged prefix/postfix/transpiler replacement Harmony
runs for a patched frame, so the highlighted line is correct even when the
crash happened inside that replacement rather than the original method's
own code. A **Decompile all** button decompiles every frame and patch on an
error at once in the background, with a progress bar.

A light/dark/system theme picker in the top bar uses the Catppuccin Latte
and Frappe color palettes.

The **Hot Patch** view (opened from the top bar, or from a **Patch this
method** button on any stack frame) lets you load a Harmony patch assembly
you've built yourself and apply it without restarting the game, with your
currently active patches always visible in a sidebar. Patches the assembly
declares with `[HarmonyPatch]` attributes are applied when you load it. You can
also pick them by hand: browse down through an Assembly → Namespace → Type →
Member picker (with a filter box, narrowing to only signature-compatible
methods once a patch type and target are picked) to choose which of the
assembly's methods is the Prefix, Postfix, Transpiler, or Finalizer, pick the
target method from any currently loaded mod, apply it, and remove it again
later. A fifth patch type, **Replace**, runs your method completely in place of
a target method with the same signature, which is handy for trying out a fixed
version of a method from a rebuilt mod.

Reloading an assembly after rebuilding it syncs its patches with the new build:
patches from the earlier build are removed, the ones the new build declares are
applied, and the ones you picked by hand are re-applied to the new build's
matching methods. A summary lists what changed and anything that couldn't be
carried over. Turn on **Reload automatically when rebuilt** to have this happen
by itself whenever a build finishes. The view also remembers the assembly path
and patch project location you last used.

For common debugging needs, **Use a convenience patch…** offers ready-made
patches you can apply to a target method without building anything: skip the
method, catch and log its exceptions, print its arguments or return value, log
calls to it (with or without a stack trace), or force its return value to null.
Mods and patch projects can offer their own by marking a static method with
`[ConveniencePatch]`.

A non-static patch method (other than for Replace) - the most common way to
trip a cryptic "Invalid IL code" error from Harmony - is rejected up front with
a clear message; any other failure to apply reports the specific instruction
Harmony choked on and is also logged so it shows up in the Error Inspector.
There is no sandboxing - a bug in an injected patch can crash or corrupt the
game exactly like a bug in any other Harmony patch.

A **Generate patch project** button in the Hot Patch view creates a
ready-to-build starter project (csproj, global usings, `.gitignore`, and a
stub with an example Prefix, Postfix, Transpiler, and Finalizer) in a location
you pick, so you don't have to hand-assemble a project before writing a patch;
when a target method is already picked, the stub already targets it, and its
Prefix and Postfix match that method's real parameters and return type instead
of being generic placeholders. The patch assembly path is filled in
automatically once you've built the generated project.

**Probes** show you who calls a method and from where, without needing an error
to happen. Add one with **Add probe** in the Hot Patch view or **Probe this
method** on any stack frame. Each unique call stack that reaches the method is
captured once, with running counts of total and unique calls. The captured hits
are listed on their own **Probes** page, where you can decompile their frames
and jump to the Hot Patch view from them, just like with errors. A probe stops
by itself after a large number of calls (configurable in mod settings) to keep
its overhead bounded.

The file/folder browser used throughout offers one-click shortcuts to your
Mods folder and Steam Workshop folder, a clickable root entry in the
breadcrumb trail, and a path field that doubles as a jump-to box.

An optional MCP server lets AI agents such as Claude Code work with the
running game. Turn on "Enable MCP server for AI agents" in mod settings (off
by default) and add `http://localhost:3294/mcp` (with your configured port) to
the agent as an HTTP MCP server. A connected agent can do most of what the
web UI does: inspect captured errors and probe hits, decompile methods, add
probes, generate and load patch projects, and apply and remove patches. It can
also read the game's recent log, and temporarily turn on the game's "Run in
background" option so its probes and patches keep running while you're in
another window. As with the Hot Patch view, there is no sandboxing.

## Requirements

- [Harmony](https://steamcommunity.com/workshop/filedetails/?id=2009463077)
- [ilyvion's Laboratory](https://github.com/ilyvion/ilyvion-laboratory/releases/latest)

## Building from source

Debug Assistance is part of a family of mods that share build tooling. To build it, check out these sibling repositories alongside this one (i.e. `../ilyvion.Laboratory` and `../rimworld-utils` relative to this repo):

- [`ilyvion.Laboratory`](https://github.com/ilyvion/ilyvion-laboratory) — shared library dependency.
- [`rimworld-utils`](https://github.com/ilyvion/rimworld-utils) — shared MSBuild props/targets and build scripts.

The test projects are only built in the Debug configuration, and additionally need [`SmashPhil-DevTools`](https://github.com/ilyvion/SmashPhil-DevTools) checked out at `../Third-Party/DevTools`.

Building also builds the web frontend in `web/` into `Site/`, so Node.js and npm need to be on your `PATH` (see `web/.nvmrc` for the Node version).

Then build with the .NET SDK (targets `net481` for RimWorld 1.6, `net10.0` for RimWorld 1.7):

```sh
dotnet build --configuration Release --property RimWorldVersion=1.7 DebugAssistance.sln
```

Or use `.vscode/build.sh`, which builds and copies the mod's files into your RimWorld `Mods` folder (see `.vscode/build_config.sh` for the target path).

## License

Licensed under either of

- Apache License, Version 2.0, ([LICENSE.Apache-2.0](LICENSE.Apache-2.0) or http://www.apache.org/licenses/LICENSE-2.0)
- MIT license ([LICENSE.MIT](LICENSE.MIT) or http://opensource.org/licenses/MIT)

at your option.

`SPDX-License-Identifier: Apache-2.0 OR MIT`

### Contribution

Unless you explicitly state otherwise, any contribution intentionally submitted
for inclusion in the work by you, as defined in the Apache-2.0 license, shall be
dual licensed as above, without any additional terms or conditions.
