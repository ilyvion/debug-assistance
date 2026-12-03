using DebugAssistance.Probes;
using DevTools.Testing;

namespace DebugAssistance.Tests.Probes;

// Exercises ProbeManager the same way HotPatchManagerTests exercises HotPatchManager: real Harmony
// patching against plain static fixture methods, no live RimWorld/game process needed. Each test
// uses its own fixture target method (never shared) since ProbeManager's target->probe routing
// table is process-global.
[TestFixture(TestType.MainMenu)]
internal sealed class ProbeManagerTests
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void UniqueHitTarget() { }

    [Test]
    public static void CallingTheProbedMethodFromTheSameCallSiteTwiceCountsOneUniqueHit()
    {
        var hitStore = new ProbeHitStore(() => 500);
        var manager = new ProbeManager(
            hitStore,
            "test.debugassistance.probemanagertests.uniquehit",
            maxInvocations: () => 1000
        );
        var target = AccessTools.Method(typeof(ProbeManagerTests), nameof(UniqueHitTarget));

        var (probe, error) = manager.AddProbe(target);
        Expect.IsTrue(error is null);

        UniqueHitTarget();
        UniqueHitTarget();

        Expect.AreEqual(2L, probe!.TotalInvocationCount);
        Expect.AreEqual(1, probe.UniqueHitCount);
        var hits = hitStore.Snapshot();
        Expect.AreEqual(1, hits.Count);
        Expect.AreEqual(2, hits[0].OccurrenceCount);
        Expect.AreEqual(nameof(UniqueHitTarget), hits[0].TargetMethodName);

        _ = manager.RemoveProbe(probe.Id);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void CapTarget() { }

    [Test]
    public static void ReachingTheInvocationCapAutoUnpatchesAndStopsCountingFurtherCalls()
    {
        var hitStore = new ProbeHitStore(() => 500);
        var manager = new ProbeManager(
            hitStore,
            "test.debugassistance.probemanagertests.cap",
            maxInvocations: () => 2
        );
        var target = AccessTools.Method(typeof(ProbeManagerTests), nameof(CapTarget));

        var (probe, error) = manager.AddProbe(target);
        Expect.IsTrue(error is null);

        CapTarget();
        CapTarget();
        Expect.IsFalse(probe!.IsActive);
        Expect.AreEqual(ProbeCapReason.InvocationCapReached, probe.CapReason);
        Expect.AreEqual(2L, probe.TotalInvocationCount);

        // Already unpatched, so this call never reaches the shared prefix at all.
        CapTarget();
        Expect.AreEqual(2L, probe.TotalInvocationCount);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void RemoveTarget() { }

    [Test]
    public static void RemoveProbeUnpatchesAndDropsItFromActiveProbes()
    {
        var hitStore = new ProbeHitStore(() => 500);
        var manager = new ProbeManager(
            hitStore,
            "test.debugassistance.probemanagertests.remove",
            maxInvocations: () => 1000
        );
        var target = AccessTools.Method(typeof(ProbeManagerTests), nameof(RemoveTarget));

        var (probe, error) = manager.AddProbe(target);
        Expect.IsTrue(error is null);
        Expect.AreEqual(1, manager.ActiveProbes.Count);

        var removed = manager.RemoveProbe(probe!.Id);

        Expect.IsTrue(removed);
        Expect.IsEmpty(manager.ActiveProbes);

        RemoveTarget();
        Expect.AreEqual(0L, probe.TotalInvocationCount);
    }

    [Test]
    public static void RemoveProbeReturnsFalseForAnUnknownId()
    {
        var manager = new ProbeManager(
            new ProbeHitStore(() => 500),
            "test.debugassistance.probemanagertests.removeunknown",
            maxInvocations: () => 1000
        );

        Expect.IsFalse(manager.RemoveProbe(Guid.NewGuid().ToString()));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ReAddTarget() { }

    [Test]
    public static void AddingAProbeForAnAlreadyActiveTargetReturnsTheExistingProbeInstead()
    {
        var manager = new ProbeManager(
            new ProbeHitStore(() => 500),
            "test.debugassistance.probemanagertests.readd",
            maxInvocations: () => 1000
        );
        var target = AccessTools.Method(typeof(ProbeManagerTests), nameof(ReAddTarget));

        var (first, errorA) = manager.AddProbe(target);
        var (second, errorB) = manager.AddProbe(target);

        Expect.IsTrue(errorA is null);
        Expect.IsTrue(errorB is null);
        Expect.IsTrue(ReferenceEquals(first, second));
        Expect.AreEqual(1, manager.ActiveProbes.Count);

        _ = manager.RemoveProbe(first!.Id);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void DynamicCallerTarget() { }

    [Test]
    public static void ProbingAMethodCalledFromADynamicMethodRecordsItsHitsWithoutThrowing()
    {
        var hitStore = new ProbeHitStore(() => 500);
        var manager = new ProbeManager(
            hitStore,
            "test.debugassistance.probemanagertests.dynamiccaller",
            maxInvocations: () => 1000
        );
        var target = AccessTools.Method(typeof(ProbeManagerTests), nameof(DynamicCallerTarget));
        // A compiled expression tree runs as a DynamicMethod, putting one on the probed stack.
        var dynamicCaller = System
            .Linq.Expressions.Expression.Lambda<Action>(
                System.Linq.Expressions.Expression.Call(target)
            )
            .Compile();

        var (probe, error) = manager.AddProbe(target);
        Expect.IsTrue(error is null);

        dynamicCaller();
        dynamicCaller();

        Expect.IsTrue(probe!.IsActive);
        Expect.AreEqual(2L, probe.TotalInvocationCount);
        Expect.AreEqual(1, probe.UniqueHitCount);
        var hits = hitStore.Snapshot();
        Expect.AreEqual(1, hits.Count);
        Expect.AreEqual(2, hits[0].OccurrenceCount);

        _ = manager.RemoveProbe(probe.Id);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void FailingRecordTarget() { }

    [Test]
    [ErrorsAllowed(@"^\[Debug Assistance\] The probe on .* failed and was stopped")]
    public static void AFailureWhileRecordingAHitStopsTheProbeWithoutBreakingTheProbedMethod()
    {
        var manager = new ProbeManager(
            new ProbeHitStore(() => throw new InvalidOperationException("test failure")),
            "test.debugassistance.probemanagertests.failingrecord",
            maxInvocations: () => 1000
        );
        var target = AccessTools.Method(typeof(ProbeManagerTests), nameof(FailingRecordTarget));

        var (probe, error) = manager.AddProbe(target);
        Expect.IsTrue(error is null);

        FailingRecordTarget();

        Expect.IsFalse(probe!.IsActive);
        Expect.AreEqual(ProbeCapReason.Failed, probe.CapReason);
        Expect.AreEqual(1L, probe.TotalInvocationCount);

        // Already unpatched, so this call never reaches the shared prefix at all.
        FailingRecordTarget();
        Expect.AreEqual(1L, probe.TotalInvocationCount);

        _ = manager.RemoveProbe(probe.Id);
    }

    private abstract class AbstractTargets
    {
        public abstract void Unpatchable();
    }

    [Test]
    [ErrorsAllowed(@"^\[Debug Assistance\] Adding a probe failed: ")]
    public static void AddingAProbeToAnUnpatchableMethodLogsAndReturnsTheError()
    {
        var manager = new ProbeManager(
            new ProbeHitStore(() => 500),
            "test.debugassistance.probemanagertests.unpatchable",
            maxInvocations: () => 1000
        );

        var (probe, error) = manager.AddProbe(
            AccessTools.Method(typeof(AbstractTargets), nameof(AbstractTargets.Unpatchable))
        );

        Expect.IsTrue(probe is null);
        Expect.IsFalse(string.IsNullOrEmpty(error));
        Expect.IsEmpty(manager.ActiveProbes);
        ExpectLogged("[Debug Assistance] Adding a probe failed: ");
    }

    private static bool failRebuilding;

    private static IEnumerable<CodeInstruction> FailingRebuildTranspiler(
        IEnumerable<CodeInstruction> instructions
    ) =>
        failRebuilding ? throw new InvalidOperationException("test rebuild failure") : instructions;

    // Harmony reruns every transpiler on a method when removing a patch from it, so one that has
    // started throwing makes Unpatch throw.
    private static void WithFailingUnpatch(
        MethodInfo target,
        ProbeHitStore hitStore,
        long maxInvocations,
        Action<ProbeDefinition> action
    )
    {
        const string ProbeHarmonyId = "test.debugassistance.probemanagertests.failingunpatch";
        const string OtherHarmonyId = ProbeHarmonyId + ".other";
        var otherHarmony = new Harmony(OtherHarmonyId);
        var manager = new ProbeManager(hitStore, ProbeHarmonyId, () => maxInvocations);

        try
        {
            _ = otherHarmony.Patch(
                target,
                transpiler: new HarmonyMethod(
                    AccessTools.Method(typeof(ProbeManagerTests), nameof(FailingRebuildTranspiler))
                )
            );
            var (probe, error) = manager.AddProbe(target);
            Expect.IsTrue(error is null, error);

            failRebuilding = true;
            action(probe!);
        }
        finally
        {
            failRebuilding = false;
            otherHarmony.UnpatchAll(OtherHarmonyId);
            otherHarmony.UnpatchAll(ProbeHarmonyId);
            foreach (var probe in manager.ActiveProbes)
            {
                _ = manager.RemoveProbe(probe.Id);
            }
        }
    }

    private static void ExpectLogged(string text) =>
        Expect.IsTrue(
            Log.Messages.Any(message => message.text.Contains(text, StringComparison.Ordinal)),
            $"Expected a log message containing: {text}"
        );

    private static int capUnpatchTargetCalls;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void CapUnpatchTarget() => capUnpatchTargetCalls++;

    [Test]
    [ErrorsAllowed(@"^\[Debug Assistance\] Removing the stopped probe on .* failed")]
    public static void AFailureToUnpatchAtTheInvocationCapStopsTheProbeWithoutBreakingTheProbedMethod() =>
        WithFailingUnpatch(
            AccessTools.Method(typeof(ProbeManagerTests), nameof(CapUnpatchTarget)),
            new ProbeHitStore(() => 500),
            maxInvocations: 2,
            probe =>
            {
                capUnpatchTargetCalls = 0;

                CapUnpatchTarget();
                CapUnpatchTarget();
                CapUnpatchTarget();

                Expect.AreEqual(3, capUnpatchTargetCalls);
                Expect.IsFalse(probe.IsActive);
                Expect.AreEqual(ProbeCapReason.InvocationCapReached, probe.CapReason);
                Expect.AreEqual(2L, probe.TotalInvocationCount);
                ExpectLogged($"Removing the stopped probe on {probe.TargetDisplayName} failed: ");
            }
        );

    private static int failedUnpatchTargetCalls;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void FailedUnpatchTarget() => failedUnpatchTargetCalls++;

    [Test]
    [ErrorsAllowed(
        @"^\[Debug Assistance\] The probe on .* failed and was stopped",
        @"^\[Debug Assistance\] Removing the stopped probe on .* failed"
    )]
    public static void AFailureToUnpatchAFailedProbeLogsBothFailuresWithoutBreakingTheProbedMethod() =>
        WithFailingUnpatch(
            AccessTools.Method(typeof(ProbeManagerTests), nameof(FailedUnpatchTarget)),
            new ProbeHitStore(() => throw new InvalidOperationException("test failure")),
            maxInvocations: 1000,
            probe =>
            {
                failedUnpatchTargetCalls = 0;

                FailedUnpatchTarget();
                FailedUnpatchTarget();

                Expect.AreEqual(2, failedUnpatchTargetCalls);
                Expect.IsFalse(probe.IsActive);
                Expect.AreEqual(ProbeCapReason.Failed, probe.CapReason);
                Expect.AreEqual(1L, probe.TotalInvocationCount);
                ExpectLogged(
                    $"The probe on {probe.TargetDisplayName} failed and was stopped: System.InvalidOperationException: test failure"
                );
                ExpectLogged($"Removing the stopped probe on {probe.TargetDisplayName} failed: ");
            }
        );
}
