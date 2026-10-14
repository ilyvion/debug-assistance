namespace DebugAssistance;

// The game's "Run in background" option, changeable from any thread for this session only: the
// change goes into Prefs' in-memory data without Prefs.Save, so the player's saved setting returns
// on restart.
internal static class RunInBackgroundSetting
{
#if !v1_7_OR_GREATER
    private static int _pendingApplies;
#endif

    internal static bool Enabled => Prefs.data.runInBackground;

    // False while a change is still waiting for the main thread. Unity only accepts
    // Application.runInBackground from the main thread, which runs no frames while the window is
    // unfocused with the option off; Waylith's Application.runInBackground can be set from any
    // thread.
#if v1_7_OR_GREATER
    internal static bool InEffect => true;
#else
    internal static bool InEffect => Volatile.Read(ref _pendingApplies) == 0;
#endif

    internal static void Set(bool enabled)
    {
        Prefs.data.runInBackground = enabled;
#if v1_7_OR_GREATER
        Application.runInBackground = enabled;
#else
        _ = Interlocked.Increment(ref _pendingApplies);
        MainThreadQueue.Enqueue(() =>
        {
            try
            {
                Application.runInBackground = Prefs.data.runInBackground;
            }
            finally
            {
                _ = Interlocked.Decrement(ref _pendingApplies);
            }
        });
#endif
    }
}
