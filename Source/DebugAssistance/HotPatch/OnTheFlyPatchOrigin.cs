namespace DebugAssistance.HotPatch;

// How an on-the-fly patch was applied, which decides what a sync reload (HotPatchSync) does with
// it: Discovered patches are re-derived from the new build's own [Harmony*] attributes, while
// Manual (picked through the target/patch-method pickers) and Convenience ones are carried over by
// resolving the equivalent method in the new build.
internal enum OnTheFlyPatchOrigin
{
    Discovered,
    Manual,
    Convenience,
}
