namespace DebugAssistance.HotPatch;

// Shows an AssemblyWatcher reload's outcome as an in-game message. Messages must be posted from the
// main thread, and the watcher reloads on a thread pool thread, so this goes through
// MainThreadQueue.
internal static class AutoReloadMessage
{
    internal static void Post(AutoReloadResult result) =>
        MainThreadQueue.Enqueue(() => Show(result));

    private static void Show(AutoReloadResult result)
    {
        if (result is { Loaded: { } loaded, Sync: { } sync })
        {
            Messages.Message(
                "DebugAssistance.HotPatch.AutoReloaded".Translate(
                    loaded.Assembly.GetName().Name ?? Path.GetFileName(result.Path),
                    loaded.Generation,
                    sync.Replaced.Count,
                    sync.Added.Count,
                    sync.Removed.Count,
                    sync.Failed.Count
                ),
                sync.Failed.Count > 0
                    ? MessageTypeDefOf.CautionInput
                    : MessageTypeDefOf.NeutralEvent,
                historical: false
            );
        }
        else
        {
            Messages.Message(
                "DebugAssistance.HotPatch.AutoReloadFailed".Translate(
                    Path.GetFileName(result.Path),
                    result.Error ?? ""
                ),
                MessageTypeDefOf.RejectInput,
                historical: false
            );
        }
    }
}
