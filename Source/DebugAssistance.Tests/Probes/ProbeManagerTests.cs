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
        Action<ProbeManager, ProbeDefinition> action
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
            action(manager, probe!);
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
            (_, probe) =>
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
            (_, probe) =>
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

    private static int removeUnpatchTargetCalls;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void RemoveUnpatchTarget() => removeUnpatchTargetCalls++;

    [Test]
    [ErrorsAllowed(@"^\[Debug Assistance\] Removing the stopped probe on .* failed")]
    public static void AFailureToUnpatchAManuallyRemovedProbeStillStopsAndRemovesIt() =>
        WithFailingUnpatch(
            AccessTools.Method(typeof(ProbeManagerTests), nameof(RemoveUnpatchTarget)),
            new ProbeHitStore(() => 500),
            maxInvocations: 1000,
            (manager, probe) =>
            {
                removeUnpatchTargetCalls = 0;

                Expect.IsTrue(manager.RemoveProbe(probe.Id));
                RemoveUnpatchTarget();

                Expect.AreEqual(1, removeUnpatchTargetCalls);
                Expect.IsEmpty(manager.ActiveProbes);
                Expect.IsFalse(probe.IsActive);
                Expect.AreEqual(ProbeCapReason.ManuallyRemoved, probe.CapReason);
                Expect.AreEqual(0L, probe.TotalInvocationCount);
                ExpectLogged($"Removing the stopped probe on {probe.TargetDisplayName} failed: ");
            }
        );

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void LeftoverPrefixTarget() { }

    [Test]
    [ErrorsAllowed(@"^\[Debug Assistance\] Removing the stopped probe on .* failed")]
    public static void ReAddingAProbeWhosePrefixCouldNotBeRemovedCountsEachCallOnce()
    {
        var target = AccessTools.Method(typeof(ProbeManagerTests), nameof(LeftoverPrefixTarget));
        WithFailingUnpatch(
            target,
            new ProbeHitStore(() => 500),
            maxInvocations: 3,
            (manager, stopped) =>
            {
                LeftoverPrefixTarget();
                LeftoverPrefixTarget();
                LeftoverPrefixTarget();
                Expect.IsFalse(stopped.IsActive);

                failRebuilding = false;
                var (probe, error) = manager.AddProbe(target);
                Expect.IsTrue(error is null, error);
                LeftoverPrefixTarget();

                Expect.AreEqual(1L, probe!.TotalInvocationCount);
                Expect.AreEqual(3L, stopped.TotalInvocationCount);

                // The reused prefix is removed along with the probe that reused it.
                Expect.IsTrue(manager.RemoveProbe(probe.Id));
                Expect.IsEmpty(Harmony.GetPatchInfo(target).Prefixes);
            }
        );
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ReplacedProbeTarget() { }

    [Test]
    public static void RemovingAStoppedProbeLeavesANewerProbeOnTheSameTargetRecording()
    {
        var manager = new ProbeManager(
            new ProbeHitStore(() => 500),
            "test.debugassistance.probemanagertests.replacedprobe",
            maxInvocations: () => 2
        );
        var target = AccessTools.Method(typeof(ProbeManagerTests), nameof(ReplacedProbeTarget));

        var (stopped, _) = manager.AddProbe(target);
        ReplacedProbeTarget();
        ReplacedProbeTarget();
        Expect.IsFalse(stopped!.IsActive);
        var (probe, error) = manager.AddProbe(target);
        Expect.IsTrue(error is null, error);

        try
        {
            Expect.IsTrue(manager.RemoveProbe(stopped.Id));
            ReplacedProbeTarget();

            Expect.IsTrue(probe!.IsActive);
            Expect.AreEqual(1L, probe.TotalInvocationCount);
        }
        finally
        {
            _ = manager.RemoveProbe(probe!.Id);
        }
    }

    // Unbounded recursion would overflow the stack and kill the game, so the re-entry tests keep
    // the invocation cap low enough to end it.
    private const long ReentryMaxInvocations = 10;

    // A hit store that runs callback whenever a probe records a new hit in it.
    private static ProbeHitStore HitStoreCalling(Action callback) =>
        new(() =>
        {
            callback();
            return 500;
        });

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ReentrantTarget() { }

    [Test]
    public static void CallsToTheProbedMethodMadeWhileRecordingAreNeitherCountedNorRecorded()
    {
        var hitStore = HitStoreCalling(ReentrantTarget);
        var manager = new ProbeManager(
            hitStore,
            "test.debugassistance.probemanagertests.reentrant",
            maxInvocations: () => ReentryMaxInvocations
        );
        var (probe, error) = manager.AddProbe(
            AccessTools.Method(typeof(ProbeManagerTests), nameof(ReentrantTarget))
        );
        Expect.IsTrue(error is null, error);

        try
        {
            ReentrantTarget();
            Expect.AreEqual(1L, probe!.TotalInvocationCount);

            // The probe must record again once the first call is done.
            ReentrantTarget();
            Expect.AreEqual(2L, probe.TotalInvocationCount);

            Expect.IsTrue(probe.IsActive);
            var hits = hitStore.Snapshot();
            Expect.AreEqual(1, hits.Count);
            Expect.AreEqual(2, hits[0].OccurrenceCount);
        }
        finally
        {
            _ = manager.RemoveProbe(probe!.Id);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void FirstMutualTarget() { }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void SecondMutualTarget() { }

    [Test]
    public static void ProbesWhoseRecordingCallsEachOthersTargetsDoNotTriggerEachOther()
    {
        var firstManager = new ProbeManager(
            HitStoreCalling(SecondMutualTarget),
            "test.debugassistance.probemanagertests.firstmutual",
            maxInvocations: () => ReentryMaxInvocations
        );
        var secondManager = new ProbeManager(
            HitStoreCalling(FirstMutualTarget),
            "test.debugassistance.probemanagertests.secondmutual",
            maxInvocations: () => ReentryMaxInvocations
        );
        var (first, firstError) = firstManager.AddProbe(
            AccessTools.Method(typeof(ProbeManagerTests), nameof(FirstMutualTarget))
        );
        var (second, secondError) = secondManager.AddProbe(
            AccessTools.Method(typeof(ProbeManagerTests), nameof(SecondMutualTarget))
        );

        try
        {
            Expect.IsTrue(firstError is null, firstError);
            Expect.IsTrue(secondError is null, secondError);

            FirstMutualTarget();
            Expect.AreEqual(1L, first!.TotalInvocationCount);
            Expect.AreEqual(0L, second!.TotalInvocationCount);

            SecondMutualTarget();
            Expect.AreEqual(1L, first.TotalInvocationCount);
            Expect.AreEqual(1L, second.TotalInvocationCount);
        }
        finally
        {
            _ = firstManager.RemoveProbe(first?.Id ?? "");
            _ = secondManager.RemoveProbe(second?.Id ?? "");
        }
    }

    private static readonly TimeSpan ThreadTimeout = TimeSpan.FromSeconds(10);

    private static int SharedPrefixCount(MethodBase target) =>
        Harmony
            .GetPatchInfo(target)
            ?.Prefixes.Count(prefix => prefix.PatchMethod.DeclaringType == typeof(ProbeManager))
        ?? 0;

    // ProbeManager turns the exception into text for the log after deactivating the failed probe
    // and before unpatching it, so onToString runs between those two steps.
#pragma warning disable CA1032, CA1064 // Only thrown by the test that constructs it
    private sealed class CallbackException(Action onToString) : Exception
#pragma warning restore CA1032, CA1064
    {
        public override string ToString()
        {
            onToString();
            return nameof(CallbackException);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void AddedWhileStoppingTarget() { }

    [Test]
    [ErrorsAllowed(@"^\[Debug Assistance\] The probe on .* failed and was stopped")]
    public static void AProbeAddedWhileThePreviousOneIsStoppingKeepsRecording()
    {
        var target = AccessTools.Method(
            typeof(ProbeManagerTests),
            nameof(AddedWhileStoppingTarget)
        );
        var newerManager = new ProbeManager(
            new ProbeHitStore(() => 500),
            "test.debugassistance.probemanagertests.addedwhilestopping.newer",
            maxInvocations: () => 1000
        );
        ProbeDefinition? newer = null;
        var stoppingManager = new ProbeManager(
            new ProbeHitStore(() =>
                throw new CallbackException(() => newer ??= newerManager.AddProbe(target).Probe)
            ),
            "test.debugassistance.probemanagertests.addedwhilestopping.stopping",
            maxInvocations: () => 1000
        );
        var (stopping, error) = stoppingManager.AddProbe(target);
        Expect.IsTrue(error is null, error);

        try
        {
            AddedWhileStoppingTarget();
            Expect.IsFalse(stopping!.IsActive);
            Expect.IsTrue(newer is not null);
            Expect.IsFalse(ReferenceEquals(stopping, newer));

            AddedWhileStoppingTarget();
            Expect.IsTrue(newer!.IsActive);
            Expect.AreEqual(1L, newer.TotalInvocationCount);
            Expect.AreEqual(1, SharedPrefixCount(target));
        }
        finally
        {
            _ = stoppingManager.RemoveProbe(stopping!.Id);
            _ = newerManager.RemoveProbe(newer?.Id ?? "");
        }

        Expect.AreEqual(0, SharedPrefixCount(target));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void SimultaneousAddTarget() { }

    [Test]
    public static void AddingProbesToTheSameTargetSimultaneouslyYieldsOneProbeCountingEachCallOnce()
    {
        var target = AccessTools.Method(typeof(ProbeManagerTests), nameof(SimultaneousAddTarget));
        using var firstIsAdding = new ManualResetEventSlim();
        using var finishAdding = new ManualResetEventSlim();
        // AddProbe asks for the cap after checking for an active probe and before patching.
        var manager = new ProbeManager(
            new ProbeHitStore(() => 500),
            "test.debugassistance.probemanagertests.simultaneousadd",
            maxInvocations: () =>
            {
                firstIsAdding.Set();
                _ = finishAdding.Wait(ThreadTimeout);
                return 1000;
            }
        );
        ProbeDefinition? first = null;
        ProbeDefinition? second = null;
        var firstThread = new Thread(() => first = manager.AddProbe(target).Probe)
        {
            IsBackground = true,
        };
        var secondThread = new Thread(() => second = manager.AddProbe(target).Probe)
        {
            IsBackground = true,
        };

        try
        {
            firstThread.Start();
            Expect.IsTrue(firstIsAdding.Wait(ThreadTimeout));
            secondThread.Start();
            Expect.IsTrue(
                SpinWait.SpinUntil(
                    () => (secondThread.ThreadState & ThreadState.WaitSleepJoin) != 0,
                    ThreadTimeout
                )
            );
            finishAdding.Set();
            Expect.IsTrue(firstThread.Join(ThreadTimeout));
            Expect.IsTrue(secondThread.Join(ThreadTimeout));

            Expect.IsTrue(first is not null);
            Expect.IsTrue(ReferenceEquals(first, second));
            Expect.AreEqual(1, manager.ActiveProbes.Count);
            Expect.AreEqual(1, SharedPrefixCount(target));

            SimultaneousAddTarget();
            Expect.AreEqual(1L, first!.TotalInvocationCount);
        }
        finally
        {
            finishAdding.Set();
            foreach (var probe in manager.ActiveProbes)
            {
                _ = manager.RemoveProbe(probe.Id);
            }
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void SlowAddTarget() { }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void StoppedDuringAddTarget() { }

    // Runs whileAdding in the middle of adding a probe to SlowAddTarget, after a probe on
    // StoppedDuringAddTarget has reached its cap on another thread.
    private static void WithProbeStoppedDuringAnAdd(
        string harmonyId,
        Action<ProbeManager, MethodBase> whileAdding,
        Action<MethodBase> afterAdding
    )
    {
        var target = AccessTools.Method(typeof(ProbeManagerTests), nameof(StoppedDuringAddTarget));
        var manager = new ProbeManager(new ProbeHitStore(() => 500), harmonyId, () => 1);
        var newerManager = new ProbeManager(
            new ProbeHitStore(() => 500),
            harmonyId + ".newer",
            () => 1000
        );
        var (stopped, error) = manager.AddProbe(target);
        Expect.IsTrue(error is null, error);

        var callReturned = false;
        var slowManager = new ProbeManager(
            new ProbeHitStore(() => 500),
            harmonyId + ".slow",
            () =>
            {
                var caller = new Thread(StoppedDuringAddTarget) { IsBackground = true };
                caller.Start();
                callReturned = caller.Join(ThreadTimeout);
                whileAdding(newerManager, target);
                return 1000;
            }
        );

        try
        {
            var (_, slowError) = slowManager.AddProbe(
                AccessTools.Method(typeof(ProbeManagerTests), nameof(SlowAddTarget))
            );
            Expect.IsTrue(slowError is null, slowError);
            Expect.IsTrue(callReturned, "The probed method waited for another probe to be added");
            Expect.IsFalse(stopped!.IsActive);

            afterAdding(target);
        }
        finally
        {
            foreach (var owner in new[] { manager, newerManager, slowManager })
            {
                foreach (var probe in owner.ActiveProbes)
                {
                    _ = owner.RemoveProbe(probe.Id);
                }
            }
        }
    }

    [Test]
    public static void AProbeStoppingWhileAnotherIsBeingAddedDoesNotWaitAndIsStillUnpatched() =>
        WithProbeStoppedDuringAnAdd(
            "test.debugassistance.probemanagertests.stoppedduringadd",
            (_, _) => { },
            target => Expect.AreEqual(0, SharedPrefixCount(target))
        );

    [Test]
    public static void APostponedUnpatchLeavesANewerProbeOnTheSameTargetRecording()
    {
        ProbeDefinition? newer = null;
        WithProbeStoppedDuringAnAdd(
            "test.debugassistance.probemanagertests.postponedunpatch",
            (newerManager, target) => newer = newerManager.AddProbe(target).Probe,
            target =>
            {
                StoppedDuringAddTarget();
                Expect.AreEqual(1L, newer!.TotalInvocationCount);
                Expect.AreEqual(1, SharedPrefixCount(target));
            }
        );
    }
}
