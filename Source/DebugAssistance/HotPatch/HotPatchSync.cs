namespace DebugAssistance.HotPatch;

internal enum SyncFailureReason
{
    NotFound,
    Incompatible,
    ApplyFailed,
}

internal sealed record SyncFailure(
    MethodBase Target,
    MethodInfo PatchMethod,
    OnTheFlyPatchType PatchType,
    SyncFailureReason Reason,
    string? Error
);

// Replaced/Added hold the newly applied patches (Replaced ones have a PatchIdentity that was also
// active before the sync), Removed holds previous patches with no counterpart in the new build,
// and Skipped holds discovered patches left out because DiscoveredPatchExclusions excludes them.
internal sealed record SyncResult(
    IReadOnlyList<OnTheFlyPatch> Replaced,
    IReadOnlyList<OnTheFlyPatch> Added,
    IReadOnlyList<OnTheFlyPatch> Removed,
    IReadOnlyList<SyncFailure> Failed,
    IReadOnlyList<DiscoveredPatch> Skipped
);

// A sync reload treats a freshly loaded build of a hot-patch assembly as the source of truth:
// every patch applied from an earlier generation of the same path is removed, every patch the new
// build declares through [Harmony*] attributes is applied (unless excluded), and every hand-picked
// or convenience patch is re-applied against the equivalent method in the new build.
internal static class HotPatchSync
{
    // Every active patch whose patch method lives in a generation of `path` other than `current`.
    internal static IReadOnlyList<OnTheFlyPatch> PreviousGenerationPatches(
        IEnumerable<OnTheFlyPatch> activePatches,
        Func<Assembly, string?> pathOfAssembly,
        string path,
        Assembly current
    ) =>
        [
            .. activePatches.Where(patch =>
                patch.PatchMethod.Module.Assembly is var assembly
                && assembly != current
                && pathOfAssembly(assembly) == path
            ),
        ];

    internal static SyncResult Sync(
        HotPatchManager manager,
        DiscoveredPatchExclusions exclusions,
        string path,
        LoadedAssembly loaded,
        IReadOnlyList<OnTheFlyPatch> previous,
        IReadOnlyList<DiscoveredPatch> discovered
    )
    {
        // Removed before anything is applied, so a Replace patch on the same target as its
        // previous generation never overlaps it (ReplacePatchBuilder tracks one shim per target).
        _ = manager.RemoveMany([.. previous.Select(patch => patch.Id)]);

        var previousIdentities = previous.Select(PatchIdentity.Of).ToHashSet();
        HashSet<PatchIdentity> handled = [];
        List<OnTheFlyPatch> applied = [];
        List<SyncFailure> failed = [];
        List<DiscoveredPatch> skipped = [];

        foreach (var patch in discovered)
        {
            var identity = PatchIdentity.Of(patch);
            if (exclusions.IsExcluded(path, identity))
            {
                skipped.Add(patch);
                continue;
            }
            if (!handled.Add(identity))
            {
                continue;
            }

            var (appliedPatch, error) = manager.Apply(
                patch.Target,
                patch.PatchMethod,
                patch.PatchType,
                path,
                loaded.Generation,
                OnTheFlyPatchOrigin.Discovered
            );
            if (appliedPatch is null)
            {
                failed.Add(
                    new SyncFailure(
                        patch.Target,
                        patch.PatchMethod,
                        patch.PatchType,
                        SyncFailureReason.ApplyFailed,
                        error
                    )
                );
            }
            else
            {
                applied.Add(appliedPatch);
            }
        }

        List<OnTheFlyPatch> removed = [];
        foreach (var old in previous)
        {
            var identity = PatchIdentity.Of(old);
            if (!handled.Add(identity))
            {
                continue;
            }

            if (old.Origin == OnTheFlyPatchOrigin.Discovered)
            {
                removed.Add(old);
                continue;
            }

            if (PatchIdentity.FindEquivalent(loaded.Assembly, old.PatchMethod) is not { } method)
            {
                failed.Add(Failure(old, SyncFailureReason.NotFound, null));
                continue;
            }
            if (!PatchCompatibility.IsCompatible(old.Target, method, old.PatchType))
            {
                failed.Add(Failure(old, SyncFailureReason.Incompatible, null));
                continue;
            }

            // Mirrors how HotPatchEndpoints.ServeApplyPatch attributes each origin's source.
            var (sourcePath, generation) =
                old.Origin == OnTheFlyPatchOrigin.Convenience
                    ? (loaded.Assembly.Location, 0)
                    : (path, loaded.Generation);
            var (appliedPatch, error) = manager.Apply(
                old.Target,
                method,
                old.PatchType,
                sourcePath,
                generation,
                old.Origin
            );
            if (appliedPatch is null)
            {
                failed.Add(Failure(old, SyncFailureReason.ApplyFailed, error));
            }
            else
            {
                applied.Add(appliedPatch);
            }
        }

        return new SyncResult(
            [.. applied.Where(patch => previousIdentities.Contains(PatchIdentity.Of(patch)))],
            [.. applied.Where(patch => !previousIdentities.Contains(PatchIdentity.Of(patch)))],
            removed,
            failed,
            skipped
        );
    }

    private static SyncFailure Failure(
        OnTheFlyPatch patch,
        SyncFailureReason reason,
        string? error
    ) => new(patch.Target, patch.PatchMethod, patch.PatchType, reason, error);
}
