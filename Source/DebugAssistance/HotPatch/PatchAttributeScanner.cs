namespace DebugAssistance.HotPatch;

// One Prefix/Postfix/Transpiler/Finalizer patch method found by Scan below (by [HarmonyPrefix]-
// style attribute or by name, as Harmony recognizes them), together with the target method its
// class's TargetMethod/TargetMethods or its [HarmonyPatch] attribute(s) (class-level,
// method-level, or both, merged the same way Harmony itself merges them) resolve to.
internal sealed record DiscoveredPatch(
    MethodBase Target,
    MethodInfo PatchMethod,
    OnTheFlyPatchType PatchType
);

// Finds every Harmony patch method already declared in a hot-patch assembly, so a project built
// from a previous scaffold (or hand-written the same way) can be offered to the player as a
// checklist of pre-configured target/patch method/patch type combinations right after loading,
// instead of requiring each one to be picked by hand through the target- and patch-method
// pickers. Each type goes through HarmonyLib's own PatchClassProcessor, so patch methods and
// their targets are resolved exactly as Harmony's PatchAll would resolve them.
internal static class PatchAttributeScanner
{
    // Handed to TargetMethod/TargetMethods methods that take a Harmony parameter; the instance
    // whose id every discovered patch is later applied under.
    private static readonly Harmony ScanHarmony = new(HotPatchManager.HarmonyId);

    internal static List<DiscoveredPatch> Scan(Assembly assembly)
    {
        List<DiscoveredPatch> results = [];
        foreach (var type in MethodBrowser.GetLoadableTypes(assembly))
        {
            try
            {
                results.AddRange(ScanType(type));
            }
            catch (Exception ex)
            {
                DebugAssistanceMod.Instance.LogWarning(
                    $"Skipping {type.FullName} while scanning for Harmony patches, its patches could not be resolved: {ex}"
                );
            }
        }
        return results;
    }

    private static IEnumerable<DiscoveredPatch> ScanType(Type type)
    {
        // [HarmonyPatchAll] patches every method of its declared type, which isn't offered as
        // discovered patches.
        if (type.IsDefined(typeof(HarmonyPatchAll), inherit: true))
        {
            return [];
        }

        var processor = new PatchClassProcessor(ScanHarmony, type);
        List<(AttributePatch Patch, OnTheFlyPatchType PatchType)> patchMethods =
        [
            .. processor.patchMethods.SelectMany(patch =>
                ToOnTheFlyPatchType(patch.type) is { } patchType
                    ? [(patch, patchType)]
                    : Array.Empty<(AttributePatch, OnTheFlyPatchType)>()
            ),
        ];
        if (patchMethods.Count == 0)
        {
            return [];
        }

        var bulkTargets = processor.GetBulkMethods();
        if (bulkTargets.Count == 0)
        {
            return patchMethods.SelectMany(entry =>
                ResolveOriginalMethod(entry.Patch.info) is { } target
                    ? [new DiscoveredPatch(target, entry.Patch.info.method, entry.PatchType)]
                    : Array.Empty<DiscoveredPatch>()
            );
        }

        // Harmony refuses to patch a class that pairs TargetMethod/TargetMethods with a
        // [HarmonyPatch] naming its own target.
        return patchMethods.Any(entry => NamesOwnTarget(entry.Patch.info))
            ? throw new ArgumentException(
                "TargetMethod/TargetMethods cannot be combined with a [HarmonyPatch] that names a method, method type, or argument types"
            )
            : bulkTargets.SelectMany(target =>
                patchMethods.Select(entry => new DiscoveredPatch(
                    target,
                    entry.Patch.info.method,
                    entry.PatchType
                ))
            );
    }

    private static OnTheFlyPatchType? ToOnTheFlyPatchType(HarmonyPatchType? patchType) =>
        patchType switch
        {
            HarmonyPatchType.Prefix => OnTheFlyPatchType.Prefix,
            HarmonyPatchType.Postfix => OnTheFlyPatchType.Postfix,
            HarmonyPatchType.Transpiler => OnTheFlyPatchType.Transpiler,
            HarmonyPatchType.Finalizer => OnTheFlyPatchType.Finalizer,
            HarmonyPatchType.All
            or HarmonyPatchType.ReversePatch
            or HarmonyPatchType.InnerPrefix
            or HarmonyPatchType.InnerPostfix
#if v1_7_OR_GREATER
            or HarmonyPatchType.InnerFinalizer
#endif
            or null => null,
            _ => null,
        };

    private static bool NamesOwnTarget(HarmonyMethod info) =>
        info.methodName is not null
        || (info.methodType is { } methodType && methodType != MethodType.Normal)
        || info.argumentTypes is not null;

    // A patch with no declaring type has no target to resolve.
    private static MethodBase? ResolveOriginalMethod(HarmonyMethod info) =>
        info.declaringType is null ? null : info.GetOriginalMethod();
}
