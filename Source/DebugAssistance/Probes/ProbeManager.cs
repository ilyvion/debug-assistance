using System.Collections.Concurrent;
using System.Diagnostics;
using DebugAssistance.Capture;
using DebugAssistance.HotPatch;

namespace DebugAssistance.Probes;

// Owns the Harmony mechanics for probes: injects one shared static prefix method onto every
// probed target (Harmony hands it __originalMethod so it knows which target fired), tracked by
// ProbeDefinition in a global MethodBase -> ProbeDefinition map. Deliberately its own dedicated
// Harmony instance — distinct from both the error-capture patches' PatchAll instance and
// HotPatchManager's own instance — so removing a probe or resetting this manager never disturbs
// either of those.
internal sealed class ProbeManager
{
    internal const string HarmonyId = "ilyvion.debugassistance.probe";

    // Keyed by MethodBase rather than owned per ProbeManager instance, since Harmony patch
    // prefixes must be a single static method — SharedPrefix has no instance of its own to look an
    // owning ProbeManager up through, so every instance shares this one routing table. Each
    // ProbeDefinition still carries its own creating instance's Harmony (OwningHarmony) and
    // ProbeHitStore, so per-instance ownership (e.g. isolated instances in tests) is preserved for
    // everything else.
    private static readonly ConcurrentDictionary<MethodBase, ProbeDefinition> ActiveByTarget =
        new();

    private static readonly MethodInfo SharedPrefixMethod = AccessTools.Method(
        typeof(ProbeManager),
        nameof(SharedPrefix)
    );

    // Held while checking, patching or unpatching a target, so that a target's shared prefix and its
    // ActiveByTarget entry change together. Harmony's own lock is taken inside it. SharedPrefix can
    // run while Harmony's lock is held, so it must never wait for this one.
    private static readonly Lock PatchLock = new();

    // Deactivated probes whose targets are still to be unpatched by UnpatchStoppedProbes.
    private static readonly ConcurrentQueue<ProbeDefinition> StoppedProbes = new();

    // Set while SharedPrefix handles a call on this thread. Every probe ignores calls made while
    // it's set, because the methods called to record a hit can themselves be probed.
    [ThreadStatic]
    private static bool isHandlingCall;

    private readonly Lock _lock = new();
    private readonly Harmony _harmony;
    private readonly ProbeHitStore _hitStore;
    private readonly Func<long> _maxInvocations;
    private readonly Dictionary<string, ProbeDefinition> _byId = [];

    internal ProbeManager()
        : this(DebugAssistanceMod.ProbeHitStore, HarmonyId) { }

    internal ProbeManager(
        ProbeHitStore hitStore,
        string harmonyId,
        Func<long>? maxInvocations = null
    )
    {
        _harmony = new Harmony(harmonyId);
        _hitStore = hitStore;
        _maxInvocations =
            maxInvocations ?? (() => DebugAssistanceMod.Settings.ProbeMaxInvocations.Value);
    }

    internal IReadOnlyList<ProbeDefinition> ActiveProbes
    {
        get
        {
            lock (_lock)
            {
                return [.. _byId.Values];
            }
        }
    }

    // Returns the target's active probe if it has one. A prefix left on the target by a stopped
    // probe that isn't unpatched yet, or couldn't be, is reused, since a second copy would count
    // every call twice.
    // Harmony throws for a target it can't patch at all (e.g. an abstract or generic-definition
    // method) -- caught here and returned as a message rather than left to propagate, the same as
    // HotPatchManager.Apply.
    internal (ProbeDefinition? Probe, string? Error) AddProbe(MethodBase target)
    {
        try
        {
            lock (PatchLock)
            {
                return AddProbeLocked(target);
            }
        }
        finally
        {
            // Probes that stopped while the lock was held left their unpatching to its holder.
            UnpatchStoppedProbes();
        }
    }

    private (ProbeDefinition? Probe, string? Error) AddProbeLocked(MethodBase target)
    {
        if (ActiveByTarget.TryGetValue(target, out var existingActive) && existingActive.IsActive)
        {
            return (existingActive, null);
        }

        var probe = new ProbeDefinition(
            Guid.NewGuid().ToString(),
            target,
            CSharpTypeFormatter.DescribeMethod(target),
            _harmony,
            _hitStore,
            _maxInvocations()
        );

        try
        {
            if (!HasSharedPrefix(target))
            {
                _ = _harmony.Patch(target, prefix: new HarmonyMethod(SharedPrefixMethod));
            }
        }
        catch (Exception ex)
        {
            DebugAssistanceMod.Instance.LogError($"Adding a probe failed: {ex}");
            return (null, ex.Message);
        }

        ActiveByTarget[target] = probe;
        lock (_lock)
        {
            _byId[probe.Id] = probe;
        }

        return (probe, null);
    }

    private static bool HasSharedPrefix(MethodBase target) =>
        Harmony
            .GetPatchInfo(target)
            ?.Prefixes.Any(prefix => prefix.PatchMethod == SharedPrefixMethod) == true;

    // Drops the ProbeDefinition from the active set entirely — unlike an invocation-capped probe, a
    // manually removed one isn't kept around for the UI to keep showing — and, if it's still
    // active, marks it ManuallyRemoved and unpatches it. A failure to unpatch is only logged, since
    // the probe has stopped recording either way. Returns false without touching Harmony at all if
    // `id` isn't (or is no longer) tracked.
    internal bool RemoveProbe(string id)
    {
        ProbeDefinition? probe;
        lock (_lock)
        {
            if (!_byId.TryGetValue(id, out probe))
            {
                return false;
            }
            _ = _byId.Remove(id);
        }

        var wasActive = probe.TryDeactivate(ProbeCapReason.ManuallyRemoved);

        // Removes the entry only if it's this probe's own: a stopped probe's target may have a
        // newer probe by now.
        _ = ((ICollection<KeyValuePair<MethodBase, ProbeDefinition>>)ActiveByTarget).Remove(
            new KeyValuePair<MethodBase, ProbeDefinition>(probe.TargetMethod, probe)
        );

        if (wasActive)
        {
            RequestUnpatch(probe);
        }

        return true;
    }

    // Harmony's injected special parameter: the original method being probed, so this one shared
    // prefix can look up which ProbeDefinition fired regardless of which target it's patched onto.
#pragma warning disable IDE0051 // Used by Harmony via reflection
    private static void SharedPrefix(MethodBase __originalMethod)
    {
        if (isHandlingCall)
        {
            return;
        }

        isHandlingCall = true;
        try
        {
            if (!ActiveByTarget.TryGetValue(__originalMethod, out var probe) || !probe.IsActive)
            {
                return;
            }

            var newTotal = probe.IncrementInvocationCount();
            if (newTotal >= probe.MaxInvocations)
            {
                // Only the call that lands exactly on the cap actually unpatches — Harmony supports
                // unpatching a method while a call to it is already in flight (future calls hit the
                // original; this call finishes running whatever body it's already inside of), so a
                // handful of calls racing past the cap concurrently just fall through to this same
                // early return rather than each trying to unpatch again.
                if (
                    newTotal == probe.MaxInvocations
                    && probe.TryDeactivate(ProbeCapReason.InvocationCapReached)
                )
                {
                    RequestUnpatch(probe);
                }
                return;
            }

            // A failure here would otherwise propagate into the probed method itself, so the probe
            // turns itself off instead.
            try
            {
                RecordInvocation(probe);
            }
            catch (Exception ex)
            {
                if (probe.TryDeactivate(ProbeCapReason.Failed))
                {
                    DebugAssistanceMod.Instance.LogError(
                        $"The probe on {probe.TargetDisplayName} failed and was stopped: {ex}"
                    );
                    RequestUnpatch(probe);
                }
            }
        }
        finally
        {
            isHandlingCall = false;
        }
    }
#pragma warning restore IDE0051

    // Unpatches the probe's target without waiting for PatchLock: if it's taken, its holder does the
    // unpatching after releasing it. The probe must already be deactivated, so that a prefix still
    // in place does nothing.
    private static void RequestUnpatch(ProbeDefinition probe)
    {
        StoppedProbes.Enqueue(probe);
        UnpatchStoppedProbes();
    }

    // Must be called after every release of PatchLock. The queue is checked again after the release
    // here too, since a probe may have been queued by a thread that found the lock taken.
    private static void UnpatchStoppedProbes()
    {
        while (!StoppedProbes.IsEmpty && !PatchLock.IsHeldByCurrentThread && PatchLock.TryEnter())
        {
            try
            {
                while (StoppedProbes.TryDequeue(out var probe))
                {
                    UnpatchStoppedProbe(probe);
                }
            }
            finally
            {
                PatchLock.Exit();
            }
        }
    }

    // Unpatching makes Harmony rebuild the target with its remaining patches, which throws if one
    // of them no longer applies. The exception must not reach the probed method or the caller
    // removing the probe.
    private static void UnpatchStoppedProbe(ProbeDefinition probe)
    {
        // A newer probe on the same target relies on the same prefix.
        if (ActiveByTarget.TryGetValue(probe.TargetMethod, out var current) && current.IsActive)
        {
            return;
        }

        try
        {
            probe.OwningHarmony.Unpatch(probe.TargetMethod, SharedPrefixMethod);
        }
        catch (Exception ex)
        {
            DebugAssistanceMod.Instance.LogError(
                $"Removing the stopped probe on {probe.TargetDisplayName} failed: {ex}"
            );
        }
    }

    // The cheap fast path: a hash built purely from each live frame's MethodBase, with no string
    // formatting or PDB/file lookups — cheap enough to run on every invocation of a potentially hot
    // method. Only once a fast-path key is genuinely new does this fall through to the expensive
    // full symbolication (BuildCapturedHit) that error capture also pays on every occurrence.
    private static void RecordInvocation(ProbeDefinition probe)
    {
        // Skips this method's own frame and SharedPrefix's (its caller) — frame 2 onward is the
        // actual call chain that reached the probed target, without ProbeManager's own plumbing
        // cluttering the captured stack.
        var cheapFrames = new StackTrace(2, fNeedFileInfo: false).GetFrames();
        if (cheapFrames is null || cheapFrames.Length == 0)
        {
            return;
        }

        var fastPathKey = ComputeFastPathKey(cheapFrames);
        if (probe.TryGetDedupeKeyForFastPathKey(fastPathKey, out var existingDedupeKey))
        {
            if (existingDedupeKey is not null)
            {
                _ = probe.HitStore.RecordOccurrence(existingDedupeKey, DateTime.UtcNow);
            }
            return;
        }

        var hit = BuildCapturedHit(probe);
        var stored = probe.HitStore.Add(hit);
        probe.RecordFastPathKey(fastPathKey, stored.DedupeKey);
    }

    private static CapturedProbeHit BuildCapturedHit(ProbeDefinition probe)
    {
        // Skips BuildCapturedHit's own frame, RecordInvocation's (its caller), and SharedPrefix's
        // (RecordInvocation's caller) — same three frames of ProbeManager's own plumbing the cheap
        // fast-path key above already skips, kept in sync so both agree on where the real call
        // chain starts.
        var stackTrace = new StackTrace(3, fNeedFileInfo: true);
        var rawText = StackTraceText.Render(stackTrace);
        var frames = LiveStackFrameBuilder.BuildFrames(stackTrace.GetFrames() ?? [], rawText);
        return new CapturedProbeHit(
            probe.TargetMethod.DeclaringType?.FullName ?? "?",
            probe.TargetMethod.Name,
            probe.TargetDisplayName,
            rawText,
            frames,
            DateTime.UtcNow
        );
    }

    // Combines each frame's method identity (its handle, not its symbolicated name) into one hash
    // — deliberately no string formatting or file/line lookups here, that's the whole point of the
    // fast path.
    internal static long ComputeFastPathKey(StackFrame[] frames)
    {
        unchecked
        {
            var hash = 17L;
            foreach (var frame in frames)
            {
#if v1_7_OR_GREATER
                // DynamicMethod.MethodHandle throws on CoreCLR, so a dynamic method (e.g. the
                // compiled lambda the engine invokes Unity messages through) is identified by its
                // object identity instead.
                var method = frame.GetMethod();
                var identity =
                    method is System.Reflection.Emit.DynamicMethod
                        ? RuntimeHelpers.GetHashCode(method)
                        : method?.MethodHandle.Value.ToInt64() ?? 0L;
                hash = (hash * 31) + identity;
#else
                var handle = frame.GetMethod()?.MethodHandle.Value ?? IntPtr.Zero;
                hash = (hash * 31) + handle.ToInt64();
#endif
            }
            return hash;
        }
    }
}
