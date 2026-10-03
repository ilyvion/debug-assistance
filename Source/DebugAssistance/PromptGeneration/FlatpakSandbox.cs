using System.Runtime.InteropServices;
using System.Text;

namespace DebugAssistance.PromptGeneration;

// Whether the game runs inside a Flatpak sandbox (such as Flatpak Steam's), where the paths the game
// sees differ from the ones outside it. Flatpak puts /.flatpak-info in every sandbox it creates and
// sets FLATPAK_ID in its environment.
internal static class FlatpakSandbox
{
    private static readonly Lazy<bool> IsCurrentLazy = new(() =>
        Detect(
            RuntimeInformation.IsOSPlatform(OSPlatform.Linux),
            File.Exists("/.flatpak-info"),
            Environment.GetEnvironmentVariable("FLATPAK_ID")
        )
    );

    private static readonly Lazy<string?> HostTmpPathLazy = new(() =>
    {
        if (!IsCurrent)
        {
            return null;
        }

        try
        {
            return HostTmpPathFrom(
                File.ReadAllLines("/proc/self/mountinfo"),
                Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR")
            );
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    });

    internal static bool IsCurrent => IsCurrentLazy.Value;

    // Where the sandbox's /tmp is outside it, or null when it can't be told from inside.
    internal static string? HostTmpPath => HostTmpPathLazy.Value;

    internal static bool Detect(bool isLinux, bool hasFlatpakInfo, string? flatpakId) =>
        isLinux && (hasFlatpakInfo || !string.IsNullOrEmpty(flatpakId));

    internal static bool IsUnderTmp(string path) =>
        path == "/tmp" || path.StartsWith("/tmp/", StringComparison.Ordinal);

    // Tells an agent passing the game a path under /tmp where that path is outside the sandbox;
    // port is the game's web server port, for finding its process ID when hostTmpPath is unknown.
    internal static string TmpNote(string? hostTmpPath, int port)
    {
        var whereOutside = hostTmpPath is not null
            ? $"Outside the sandbox, the game's `/tmp` is `{hostTmpPath}`, e.g. the game's "
                + $"`/tmp/Some.dll` is `{hostTmpPath}/Some.dll`."
            : "Outside the sandbox, reach the game's `/tmp` through `/proc/<pid>/root/tmp`, where "
                + "`<pid>` is the process ID of this game instance: "
                + $"`ss -Hltnp 'sport = :{port}'` shows it as `pid=<pid>`.";
        return "Note: RimWorld runs inside a Flatpak sandbox, so the game's `/tmp` is not the `/tmp` "
            + $"outside it. {whereOutside} Paths passed to the MCP tools must be the game's own "
            + "paths.";
    }

    // Flatpak mounts its per-app tmp directory, $XDG_RUNTIME_DIR/.flatpak/<app id>/tmp, as the
    // sandbox's /tmp, from the same filesystem the sandbox's $XDG_RUNTIME_DIR is mounted from, and
    // gives the sandbox the same $XDG_RUNTIME_DIR path as outside. mountInfo is
    // /proc/self/mountinfo's lines.
    internal static string? HostTmpPathFrom(IEnumerable<string> mountInfo, string? xdgRuntimeDir)
    {
        if (string.IsNullOrEmpty(xdgRuntimeDir))
        {
            return null;
        }

        var runtimeDir = xdgRuntimeDir.TrimEnd('/');
        string? tmpDevice = null;
        string? tmpRoot = null;
        string? runtimeDirDevice = null;
        foreach (var line in mountInfo)
        {
            // mount ID, parent ID, major:minor, root, mount point, ...
            var fields = line.Split(' ');
            if (fields.Length < 5)
            {
                continue;
            }

            var mountPoint = Unescape(fields[4]);
            if (mountPoint == "/tmp")
            {
                tmpDevice = fields[2];
                tmpRoot = Unescape(fields[3]);
            }
            else if (mountPoint == runtimeDir)
            {
                runtimeDirDevice = fields[2];
            }
        }

        return
            tmpRoot is not null
            && tmpRoot.StartsWith("/.flatpak/", StringComparison.Ordinal)
            && tmpDevice == runtimeDirDevice
            ? runtimeDir + tmpRoot
            : null;
    }

    // mountinfo writes space, tab, newline and backslash in paths as \ooo octal escapes.
    private static string Unescape(string field)
    {
        var sb = new StringBuilder(field.Length);
        for (var i = 0; i < field.Length; i++)
        {
            if (
                field[i] == '\\'
                && i + 3 < field.Length
                && IsOctal(field[i + 1])
                && IsOctal(field[i + 2])
                && IsOctal(field[i + 3])
            )
            {
                _ = sb.Append(
                    (char)(
                        ((field[i + 1] - '0') * 64)
                        + ((field[i + 2] - '0') * 8)
                        + (field[i + 3] - '0')
                    )
                );
                i += 3;
            }
            else
            {
                _ = sb.Append(field[i]);
            }
        }
        return sb.ToString();
    }

    private static bool IsOctal(char c) => c is >= '0' and <= '7';
}
