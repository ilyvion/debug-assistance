using System.Runtime.InteropServices;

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

    internal static bool IsCurrent => IsCurrentLazy.Value;

    internal static bool Detect(bool isLinux, bool hasFlatpakInfo, string? flatpakId) =>
        isLinux && (hasFlatpakInfo || !string.IsNullOrEmpty(flatpakId));
}
