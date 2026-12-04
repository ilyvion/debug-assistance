using System.Reflection.Emit;
using DebugAssistance.HotPatch;
using DevTools.Testing;

namespace DebugAssistance.Tests.HotPatch;

[TestFixture(TestType.MainMenu)]
internal sealed class HotPatchManagerTests
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int PrefixTarget(int value) => value + 1;

#pragma warning disable IDE0051 // Used as a Harmony patch method, invoked by reflection
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool SkipWithFixedResultPrefix(ref int __result)
    {
        __result = 100;
        return false;
    }
#pragma warning restore IDE0051

    [Test]
    public static void ApplyingAPrefixChangesTargetBehaviorAndRemovingItReverts()
    {
        var manager = new HotPatchManager("test.debugassistance.hotpatchmanagertests.prefix");
        var target = AccessTools.Method(typeof(HotPatchManagerTests), nameof(PrefixTarget));
        var patchMethod = AccessTools.Method(
            typeof(HotPatchManagerTests),
            nameof(SkipWithFixedResultPrefix)
        );

        var (patch, error) = manager.Apply(
            target,
            patchMethod,
            OnTheFlyPatchType.Prefix,
            "fixture.dll",
            1
        );

        Expect.IsTrue(error is null, error);
        Expect.AreEqual(100, PrefixTarget(5));

        Expect.IsTrue(manager.Remove(patch!));
        Expect.AreEqual(6, PrefixTarget(5));
    }

    private static readonly List<string> PostfixLog = [];

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void PostfixTarget(int value) => _ = value;

#pragma warning disable IDE0051 // Used as a Harmony patch method, invoked by reflection
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void LoggingPostfixA(int value) => PostfixLog.Add($"A:{value}");

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void LoggingPostfixB(int value) => PostfixLog.Add($"B:{value}");
#pragma warning restore IDE0051

    // Direct regression coverage for the "must not disturb other patches" design decision: two
    // independent on-the-fly patches on the same target, applied through the same HotPatchManager,
    // must be removable one at a time without the other one going along with it.
    [Test]
    public static void RemovingOneOfTwoIndependentPatchesOnTheSameTargetLeavesTheOtherActive()
    {
        PostfixLog.Clear();
        var manager = new HotPatchManager("test.debugassistance.hotpatchmanagertests.two");
        var target = AccessTools.Method(typeof(HotPatchManagerTests), nameof(PostfixTarget));
        var (patchA, errorA) = manager.Apply(
            target,
            AccessTools.Method(typeof(HotPatchManagerTests), nameof(LoggingPostfixA)),
            OnTheFlyPatchType.Postfix,
            "fixture.dll",
            1
        );
        var (patchB, errorB) = manager.Apply(
            target,
            AccessTools.Method(typeof(HotPatchManagerTests), nameof(LoggingPostfixB)),
            OnTheFlyPatchType.Postfix,
            "fixture.dll",
            1
        );
        Expect.IsTrue(errorA is null, errorA);
        Expect.IsTrue(errorB is null, errorB);

        PostfixTarget(1);
        Expect.IsTrue(PostfixLog.Contains("A:1"));
        Expect.IsTrue(PostfixLog.Contains("B:1"));

        Expect.IsTrue(manager.Remove(patchA!));
        PostfixLog.Clear();
        PostfixTarget(2);

        Expect.IsFalse(PostfixLog.Contains("A:2"));
        Expect.IsTrue(PostfixLog.Contains("B:2"));

        _ = manager.Remove(patchB!);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void WrongSignatureTarget() { }

#pragma warning disable IDE0051 // Used as a Harmony patch method, invoked by reflection
    // A postfix with no parameters and a non-void return type isn't a valid "pass through"
    // postfix (that requires the return type to match its first parameter's type) -- Harmony
    // rejects it at Patch() time.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string WrongSignaturePostfix() => "not-void";
#pragma warning restore IDE0051

    [Test]
    [ErrorsAllowed(
        @"^\[Debug Assistance\] Applying an on-the-fly Postfix patch failed: .*WrongSignaturePostfix"
    )]
    public static void ApplyingAWrongSignaturePatchMethodReturnsAnErrorInsteadOfThrowing()
    {
        var manager = new HotPatchManager("test.debugassistance.hotpatchmanagertests.badsig");
        var target = AccessTools.Method(typeof(HotPatchManagerTests), nameof(WrongSignatureTarget));
        var patchMethod = AccessTools.Method(
            typeof(HotPatchManagerTests),
            nameof(WrongSignaturePostfix)
        );

        var (patch, error) = manager.Apply(
            target,
            patchMethod,
            OnTheFlyPatchType.Postfix,
            "fixture.dll",
            1
        );

        Expect.IsTrue(patch is null);
        Expect.IsFalse(string.IsNullOrEmpty(error));
        Expect.IsEmpty(manager.ActivePatches);
    }

    private sealed class InstancePatchMethods
    {
#pragma warning disable CA1822 // Mark members as static -- deliberately an instance method
        [MethodImpl(MethodImplOptions.NoInlining)]
        public void InstancePrefix() { }
#pragma warning restore CA1822
    }

    // Harmony's manual Patch(target, prefix: new HarmonyMethod(patchMethod)) API has no way to
    // supply an instance for a non-static patch method -- letting one through produces the opaque
    // "Invalid IL code ... call 0x00000001"-style JIT error this rejects up front instead.
    [Test]
    public static void ApplyingANonStaticPatchMethodIsRejectedBeforeReachingHarmony()
    {
        var manager = new HotPatchManager("test.debugassistance.hotpatchmanagertests.nonstatic");
        var target = AccessTools.Method(typeof(HotPatchManagerTests), nameof(PrefixTarget));
        var patchMethod = AccessTools.Method(
            typeof(InstancePatchMethods),
            nameof(InstancePatchMethods.InstancePrefix)
        );

        var (patch, error) = manager.Apply(
            target,
            patchMethod,
            OnTheFlyPatchType.Prefix,
            "fixture.dll",
            1
        );

        Expect.IsTrue(patch is null);
        Expect.IsTrue(error is not null && error.Contains("static", StringComparison.Ordinal));
        Expect.IsEmpty(manager.ActivePatches);
        Expect.AreEqual(6, PrefixTarget(5));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int ReplaceStaticTarget(int value) => value + 1;

#pragma warning disable IDE0051 // Used as a Harmony patch method, invoked by reflection
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int ReplaceStaticReplacement(int value) => value * 2;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int ReplaceMismatchedReplacement(int value, int extra) => value + extra;
#pragma warning restore IDE0051

    [Test]
    public static void ApplyingAReplaceOnAStaticMethodCallsTheReplacementInsteadAndRemovingItReverts()
    {
        var manager = new HotPatchManager(
            "test.debugassistance.hotpatchmanagertests.replacestatic"
        );
        var target = AccessTools.Method(typeof(HotPatchManagerTests), nameof(ReplaceStaticTarget));
        var replacement = AccessTools.Method(
            typeof(HotPatchManagerTests),
            nameof(ReplaceStaticReplacement)
        );

        var (patch, error) = manager.Apply(
            target,
            replacement,
            OnTheFlyPatchType.Replace,
            "fixture.dll",
            1
        );

        Expect.IsTrue(error is null, error);
        Expect.AreEqual(10, ReplaceStaticTarget(5));

        Expect.IsTrue(manager.Remove(patch!));
        Expect.AreEqual(6, ReplaceStaticTarget(5));
    }

    [Test]
    public static void ApplyingAReplaceWithAMismatchedSignatureReturnsAnErrorInsteadOfThrowing()
    {
        var manager = new HotPatchManager(
            "test.debugassistance.hotpatchmanagertests.replacemismatch"
        );
        var target = AccessTools.Method(typeof(HotPatchManagerTests), nameof(ReplaceStaticTarget));
        var replacement = AccessTools.Method(
            typeof(HotPatchManagerTests),
            nameof(ReplaceMismatchedReplacement)
        );

        var (patch, error) = manager.Apply(
            target,
            replacement,
            OnTheFlyPatchType.Replace,
            "fixture.dll",
            1
        );

        Expect.IsTrue(patch is null);
        Expect.IsFalse(string.IsNullOrEmpty(error));
        Expect.IsEmpty(manager.ActivePatches);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ReplaceRefTarget(ref int value) => value += 1;

#pragma warning disable IDE0051 // Used as a Harmony patch method, invoked by reflection
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ReplaceRefReplacement(ref int value) => value *= 2;
#pragma warning restore IDE0051

    [Test]
    public static void ApplyingAReplaceForwardsRefParametersToTheReplacement()
    {
        var manager = new HotPatchManager("test.debugassistance.hotpatchmanagertests.replaceref");
        var target = AccessTools.Method(typeof(HotPatchManagerTests), nameof(ReplaceRefTarget));
        var replacement = AccessTools.Method(
            typeof(HotPatchManagerTests),
            nameof(ReplaceRefReplacement)
        );

        var (patch, error) = manager.Apply(
            target,
            replacement,
            OnTheFlyPatchType.Replace,
            "fixture.dll",
            1
        );

        Expect.IsTrue(error is null, error);
        var value = 5;
        ReplaceRefTarget(ref value);
        Expect.AreEqual(10, value);

        _ = manager.Remove(patch!);
    }

    // Simulates the feature's real motivating scenario: a target instance method and a
    // "replacement" instance method declared on two entirely distinct (but layout-identical)
    // types, standing in for a target's original type and the reloaded fixed assembly's own
    // (necessarily distinct, per LiveAssemblyLoader) copy of that type. Proves the replacement's
    // body actually runs against the *original* type's live instance.
    private sealed class ReplaceOriginalInstanceType
    {
        public int Field = 10;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public int Compute(int value) => value + Field;
    }

    private sealed class ReplaceReplacementInstanceType
    {
        public int Field = 10;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public int Compute(int value) => value * Field;
    }

    [Test]
    public static void ApplyingAReplaceOnAnInstanceMethodRunsTheReplacementAgainstTheOriginalInstance()
    {
        var manager = new HotPatchManager(
            "test.debugassistance.hotpatchmanagertests.replaceinstance"
        );
        var target = AccessTools.Method(
            typeof(ReplaceOriginalInstanceType),
            nameof(ReplaceOriginalInstanceType.Compute)
        );
        var replacement = AccessTools.Method(
            typeof(ReplaceReplacementInstanceType),
            nameof(ReplaceReplacementInstanceType.Compute)
        );

        var (patch, error) = manager.Apply(
            target,
            replacement,
            OnTheFlyPatchType.Replace,
            "fixture.dll",
            1
        );

        Expect.IsTrue(error is null, error);
        var instance = new ReplaceOriginalInstanceType();
        Expect.AreEqual(40, instance.Compute(4));

        Expect.IsTrue(manager.Remove(patch!));
        Expect.AreEqual(14, instance.Compute(4));
    }

    // Regression test: the reverse-patched static "core" that the Replace shim calls into used to
    // have no GC root of its own once Build() returned, so a collection between applying the patch
    // and the target actually running could free its JIT-compiled code out from under the shim.
    [Test]
    public static void ApplyingAReplaceOnAnInstanceMethodSurvivesAGarbageCollectionBeforeItRuns()
    {
        var manager = new HotPatchManager(
            "test.debugassistance.hotpatchmanagertests.replaceinstance.gc"
        );
        var target = AccessTools.Method(
            typeof(ReplaceOriginalInstanceType),
            nameof(ReplaceOriginalInstanceType.Compute)
        );
        var replacement = AccessTools.Method(
            typeof(ReplaceReplacementInstanceType),
            nameof(ReplaceReplacementInstanceType.Compute)
        );

        var (patch, error) = manager.Apply(
            target,
            replacement,
            OnTheFlyPatchType.Replace,
            "fixture.dll",
            1
        );
        Expect.IsTrue(error is null, error);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        var instance = new ReplaceOriginalInstanceType();
        Expect.AreEqual(40, instance.Compute(4));

        Expect.IsTrue(manager.Remove(patch!));
    }

    [Test]
    public static void FormatIlDiagnosticMarksTheFailingInstructionAndKeepsSurroundingContext()
    {
        List<CodeInstruction> instructions =
        [
            new(OpCodes.Ldarg_0),
            new(OpCodes.Ldc_I4_1),
            new(OpCodes.Call),
            new(OpCodes.Ret),
        ];

        var result = HotPatchManager.FormatIlDiagnostic(
            "Invalid IL code: call 0x00000001",
            instructions,
            2
        );

        Expect.IsTrue(
            result.Contains("Invalid IL code: call 0x00000001", StringComparison.Ordinal)
        );
        var lines = result.Split(Environment.NewLine);
        Expect.IsTrue(
            lines.Any(l =>
                l.StartsWith("-> ", StringComparison.Ordinal)
                && l.Contains("call", StringComparison.Ordinal)
            )
        );
        Expect.IsTrue(
            lines.Any(l =>
                l.StartsWith("   ", StringComparison.Ordinal)
                && l.Contains("ldarg", StringComparison.Ordinal)
            )
        );
    }

    [Test]
    public static void FormatIlDiagnosticClampsContextAtTheStartAndEndOfTheInstructionList()
    {
        List<CodeInstruction> instructions = [new(OpCodes.Nop), new(OpCodes.Ret)];

        var result = HotPatchManager.FormatIlDiagnostic("boom", instructions, 0);

        Expect.IsTrue(result.Contains("boom", StringComparison.Ordinal));
        var lines = result.Split(Environment.NewLine);
        Expect.AreEqual(
            2,
            lines.Count(l =>
                l.StartsWith("-> ", StringComparison.Ordinal)
                || l.StartsWith("   ", StringComparison.Ordinal)
            )
        );
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void RemoveManyTargetA(int value) => _ = value;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void RemoveManyTargetB(int value) => _ = value;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void RemoveManyTargetC(int value) => _ = value;

#pragma warning disable IDE0051 // Used as a Harmony patch method, invoked by reflection
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void RemoveManyNoOpPrefix() { }
#pragma warning restore IDE0051

    // The multi-select "Remove selected" scenario: only the ids passed in are removed, an active
    // patch whose id isn't among them is left alone, and an id that doesn't match any active patch
    // is silently ignored rather than erroring the whole call.
    [Test]
    public static void RemoveManyRemovesOnlyTheGivenIdsAndIgnoresUnknownOnes()
    {
        var manager = new HotPatchManager("test.debugassistance.hotpatchmanagertests.removemany");
        var patchMethod = AccessTools.Method(
            typeof(HotPatchManagerTests),
            nameof(RemoveManyNoOpPrefix)
        );

        var (patchA, errorA) = manager.Apply(
            AccessTools.Method(typeof(HotPatchManagerTests), nameof(RemoveManyTargetA)),
            patchMethod,
            OnTheFlyPatchType.Prefix,
            "fixture.dll",
            1
        );
        var (patchB, errorB) = manager.Apply(
            AccessTools.Method(typeof(HotPatchManagerTests), nameof(RemoveManyTargetB)),
            patchMethod,
            OnTheFlyPatchType.Prefix,
            "fixture.dll",
            1
        );
        var (patchC, errorC) = manager.Apply(
            AccessTools.Method(typeof(HotPatchManagerTests), nameof(RemoveManyTargetC)),
            patchMethod,
            OnTheFlyPatchType.Prefix,
            "fixture.dll",
            1
        );
        Expect.IsTrue(errorA is null, errorA);
        Expect.IsTrue(errorB is null, errorB);
        Expect.IsTrue(errorC is null, errorC);

        var removed = manager.RemoveMany([patchA!.Id, patchC!.Id, Guid.NewGuid()]);

        Expect.AreEqual(2, removed.Count);
        Expect.AreEqual(1, manager.ActivePatches.Count);
        Expect.IsTrue(manager.ActivePatches[0].Id.Equals(patchB!.Id));

        _ = manager.Remove(patchB!);
    }
}
