using DebugAssistance.HotPatch;
using DevTools.Testing;
using MethodType = HarmonyLib.MethodType;

namespace DebugAssistance.Tests.HotPatch;

// Every test scans this whole assembly, so each one sees the scanner skip the deliberately
// unresolvable NullTargetMethodPatch and TargetMethodWithNamedTargetPatch.
[TestFixture(TestType.MainMenu)]
[WarningsAllowed(
    @"^\[Debug Assistance\] Skipping DebugAssistance\.Tests\.HotPatch\.PatchAttributeScannerTests\+(NullTargetMethodPatch|TargetMethodWithNamedTargetPatch) while scanning"
)]
internal sealed class PatchAttributeScannerTests
{
#pragma warning disable IDE0060 // Remove unused parameter -- only its type matters to the test
    private sealed class Targets
    {
        public Targets() { }

        public static void Foo(int x) { }

        public static void Bar() { }

        public static int Baz => 0;
    }

    [HarmonyPatch(typeof(Targets), nameof(Targets.Foo))]
    private static class ClassLevelPatches
    {
        [HarmonyPrefix]
        internal static bool Prefix(int x) => true;

        [HarmonyPostfix]
        internal static void Postfix(int x) { }
#pragma warning restore IDE0060

        [HarmonyTranspiler]
        internal static IEnumerable<CodeInstruction> Transpiler(
            IEnumerable<CodeInstruction> instructions
        ) => instructions;

        [HarmonyFinalizer]
        internal static Exception? Finalizer(Exception? __exception) => __exception;

        // No [Harmony*] attribute at all -- must never show up as a discovered patch.
        internal static void NotAPatchMethod() { }
    }

    [HarmonyPatch(typeof(Targets), MethodType.Constructor)]
    private static class ConstructorTargetPatch
    {
        [HarmonyPrefix]
        internal static bool Prefix() => true;
    }

    private static class MethodLevelPatch
    {
        [HarmonyPatch(typeof(Targets), nameof(Targets.Bar))]
        [HarmonyPrefix]
        internal static bool Prefix() => true;
    }

    private static class UnresolvableTargetPatch
    {
        [HarmonyPatch(typeof(Targets), "DoesNotExist")]
        [HarmonyPrefix]
        internal static bool Prefix() => true;
    }

    [HarmonyPatch(typeof(Targets), nameof(Targets.Bar))]
    private static class NameOnlyPatch
    {
        internal static void Postfix() { }
    }

    [HarmonyPatch(typeof(Targets), nameof(Targets.Baz), MethodType.Getter)]
    private static class GetterTargetPatch
    {
        internal static void Postfix() { }
    }

    [HarmonyPatch]
    private static class TargetMethodPatch
    {
        internal static MethodInfo TargetMethod() => AccessTools.Method(typeof(Targets), "Foo");

        internal static void Prefix() { }

        [HarmonyPostfix]
        internal static void AttributedPostfix() { }
    }

    [HarmonyPatch]
    private static class AttributedTargetMethodPatch
    {
        [HarmonyTargetMethod]
        internal static MethodInfo Target() => AccessTools.Method(typeof(Targets), "Bar");

        internal static void Prefix() { }
    }

    [HarmonyPatch]
    private static class TargetMethodsPatch
    {
        internal static IEnumerable<MethodBase> TargetMethods() =>
            [
                AccessTools.Method(typeof(Targets), "Foo"),
                AccessTools.Method(typeof(Targets), "Bar"),
            ];

        internal static void Prefix() { }

        internal static void Postfix() { }
    }

    [HarmonyPatch]
    private static class NullTargetMethodPatch
    {
        internal static MethodBase? TargetMethod() => null;

        internal static void Prefix() { }
    }

    [HarmonyPatch(typeof(Targets), nameof(Targets.Bar))]
    private static class TargetMethodWithNamedTargetPatch
    {
        internal static MethodInfo TargetMethod() => AccessTools.Method(typeof(Targets), "Foo");

        internal static void Prefix() { }
    }

    private static List<DiscoveredPatch> ScanThisAssembly() =>
        PatchAttributeScanner.Scan(typeof(PatchAttributeScannerTests).Assembly);

    private static List<DiscoveredPatch> DiscoveredFrom(Type patchContainer) =>
        [
            .. ScanThisAssembly()
                .Where(discovered => discovered.PatchMethod.DeclaringType == patchContainer),
        ];

    [Test]
    public static void ScanFindsAllFourAttributedMethodsOnAClassLevelTarget()
    {
        var discovered = DiscoveredFrom(typeof(ClassLevelPatches));
        var fooMethod = typeof(Targets).GetMethod(nameof(Targets.Foo));

        Expect.AreEqual(4, discovered.Count);
        var patchTypes = discovered.Select(d => d.PatchType).ToList();
        Expect.IsTrue(patchTypes.Contains(OnTheFlyPatchType.Prefix));
        Expect.IsTrue(patchTypes.Contains(OnTheFlyPatchType.Postfix));
        Expect.IsTrue(patchTypes.Contains(OnTheFlyPatchType.Transpiler));
        Expect.IsTrue(patchTypes.Contains(OnTheFlyPatchType.Finalizer));
        foreach (var d in discovered)
        {
            Expect.IsTrue(d.Target == fooMethod);
        }
    }

    [Test]
    public static void ScanSkipsAMethodWithNoHarmonyPatchAttribute()
    {
        var discovered = DiscoveredFrom(typeof(ClassLevelPatches));

        Expect.IsFalse(discovered.Any(d => d.PatchMethod.Name == "NotAPatchMethod"));
    }

    [Test]
    public static void ScanResolvesAConstructorTarget()
    {
        var discovered = DiscoveredFrom(typeof(ConstructorTargetPatch));
        var constructor = typeof(Targets).GetConstructor(Type.EmptyTypes);

        Expect.AreEqual(1, discovered.Count);
        Expect.IsTrue(discovered[0].Target == constructor);
        Expect.AreEqual(OnTheFlyPatchType.Prefix, discovered[0].PatchType);
    }

    [Test]
    public static void ScanMergesAMethodLevelHarmonyPatchAttributeWithNoClassLevelOne()
    {
        var discovered = DiscoveredFrom(typeof(MethodLevelPatch));
        var barMethod = typeof(Targets).GetMethod(nameof(Targets.Bar));

        Expect.AreEqual(1, discovered.Count);
        Expect.IsTrue(discovered[0].Target == barMethod);
    }

    [Test]
    public static void ScanSkipsAPatchWhoseTargetDoesNotResolve()
    {
        var discovered = DiscoveredFrom(typeof(UnresolvableTargetPatch));

        Expect.AreEqual(0, discovered.Count);
    }

    [Test]
    public static void ScanFindsAPatchMethodRecognizedOnlyByItsName()
    {
        var discovered = DiscoveredFrom(typeof(NameOnlyPatch));
        var barMethod = typeof(Targets).GetMethod(nameof(Targets.Bar));

        Expect.AreEqual(1, discovered.Count);
        Expect.IsTrue(discovered[0].Target == barMethod);
        Expect.AreEqual(OnTheFlyPatchType.Postfix, discovered[0].PatchType);
    }

    [Test]
    public static void ScanResolvesAPropertyGetterTarget()
    {
        var discovered = DiscoveredFrom(typeof(GetterTargetPatch));
        var getter = typeof(Targets).GetProperty(nameof(Targets.Baz)).OrThrow().GetGetMethod();

        Expect.AreEqual(1, discovered.Count);
        Expect.IsTrue(discovered[0].Target == getter);
    }

    [Test]
    public static void ScanTargetsEveryPatchMethodAtWhatTargetMethodReturns()
    {
        var discovered = DiscoveredFrom(typeof(TargetMethodPatch));
        var fooMethod = typeof(Targets).GetMethod(nameof(Targets.Foo));

        Expect.AreEqual(2, discovered.Count);
        Expect.IsTrue(discovered.All(d => d.Target == fooMethod));
        Expect.IsTrue(
            discovered.Any(d =>
                d.PatchMethod.Name == "Prefix" && d.PatchType == OnTheFlyPatchType.Prefix
            )
        );
        Expect.IsTrue(
            discovered.Any(d =>
                d.PatchMethod.Name == "AttributedPostfix"
                && d.PatchType == OnTheFlyPatchType.Postfix
            )
        );
    }

    [Test]
    public static void ScanResolvesAHarmonyTargetMethodAttributedMethod()
    {
        var discovered = DiscoveredFrom(typeof(AttributedTargetMethodPatch));
        var barMethod = typeof(Targets).GetMethod(nameof(Targets.Bar));

        Expect.AreEqual(1, discovered.Count);
        Expect.IsTrue(discovered[0].Target == barMethod);
    }

    [Test]
    public static void ScanDiscoversEachPatchMethodForEveryTargetMethodsResult()
    {
        var discovered = DiscoveredFrom(typeof(TargetMethodsPatch));
        var fooMethod = typeof(Targets).GetMethod(nameof(Targets.Foo));
        var barMethod = typeof(Targets).GetMethod(nameof(Targets.Bar));

        Expect.AreEqual(4, discovered.Count);
        foreach (var target in new[] { fooMethod, barMethod })
        {
            foreach (var patchType in new[] { OnTheFlyPatchType.Prefix, OnTheFlyPatchType.Postfix })
            {
                Expect.IsTrue(discovered.Any(d => d.Target == target && d.PatchType == patchType));
            }
        }
    }

    [Test]
    public static void ScanSkipsAClassWhoseTargetMethodReturnsNull()
    {
        var discovered = DiscoveredFrom(typeof(NullTargetMethodPatch));

        Expect.AreEqual(0, discovered.Count);
    }

    [Test]
    public static void ScanSkipsAClassCombiningTargetMethodWithANamedHarmonyPatchTarget()
    {
        var discovered = DiscoveredFrom(typeof(TargetMethodWithNamedTargetPatch));

        Expect.AreEqual(0, discovered.Count);
    }
}
