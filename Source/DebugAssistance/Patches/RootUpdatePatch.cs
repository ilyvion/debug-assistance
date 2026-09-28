namespace DebugAssistance.Patches;

// Root.Update runs once per frame on the main thread, both in the main menu and in a game.
[HarmonyPatch(typeof(Root), nameof(Root.Update))]
internal static class RootUpdatePatch
{
    // Runs every frame; but on an empty queue Drain is a few lock-free, allocation-free reads.
    private static void Postfix() => MainThreadQueue.Drain();
}
