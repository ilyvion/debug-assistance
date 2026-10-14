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
    [ErrorsAllowed("The probe on .* failed and was stopped")]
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
}
