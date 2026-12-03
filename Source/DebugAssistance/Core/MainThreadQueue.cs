using System.Collections.Concurrent;

namespace DebugAssistance;

// Actions queued from background threads to run on Unity's main thread, drained once per frame by
// RootUpdatePatch.
internal static class MainThreadQueue
{
    private static readonly ConcurrentQueue<Action> Queue = new();

    internal static void Enqueue(Action action) => Queue.Enqueue(action);

    // Runs every frame; on an empty queue TryDequeue is a few lock-free, allocation-free reads.
    internal static void Drain()
    {
        while (Queue.TryDequeue(out var action))
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                DebugAssistanceMod.Instance.LogError($"A queued main-thread action failed: {ex}");
            }
        }
    }
}
