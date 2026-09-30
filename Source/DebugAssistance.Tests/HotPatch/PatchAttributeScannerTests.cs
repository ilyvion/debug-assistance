using DebugAssistance.HotPatch;
using RimTestRedux;

namespace DebugAssistance.Tests.HotPatch;

[TestSuite]
internal static class PatchAttributeScannerTests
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

        Assert.ThatCollection(discovered).Has.Count(4);
        var patchTypes = discovered.Select(d => d.PatchType).ToList();
        Assert.ThatCollection(patchTypes).Does.Contain(OnTheFlyPatchType.Prefix);
        Assert.ThatCollection(patchTypes).Does.Contain(OnTheFlyPatchType.Postfix);
        Assert.ThatCollection(patchTypes).Does.Contain(OnTheFlyPatchType.Transpiler);
        Assert.ThatCollection(patchTypes).Does.Contain(OnTheFlyPatchType.Finalizer);
        foreach (var d in discovered)
        {
            Assert.That(d.Target == fooMethod).Is.True();
        }
    }

    [Test]
    public static void ScanSkipsAMethodWithNoHarmonyPatchAttribute()
    {
        var discovered = DiscoveredFrom(typeof(ClassLevelPatches));

        Assert.That(discovered.Any(d => d.PatchMethod.Name == "NotAPatchMethod")).Is.False();
    }

    [Test]
    public static void ScanResolvesAConstructorTarget()
    {
        var discovered = DiscoveredFrom(typeof(ConstructorTargetPatch));
        var constructor = typeof(Targets).GetConstructor(Type.EmptyTypes);

        Assert.ThatCollection(discovered).Has.Count(1);
        Assert.That(discovered[0].Target == constructor).Is.True();
        Assert.That(discovered[0].PatchType).Is.EqualTo(OnTheFlyPatchType.Prefix);
    }

    [Test]
    public static void ScanMergesAMethodLevelHarmonyPatchAttributeWithNoClassLevelOne()
    {
        var discovered = DiscoveredFrom(typeof(MethodLevelPatch));
        var barMethod = typeof(Targets).GetMethod(nameof(Targets.Bar));

        Assert.ThatCollection(discovered).Has.Count(1);
        Assert.That(discovered[0].Target == barMethod).Is.True();
    }

    [Test]
    public static void ScanSkipsAPatchWhoseTargetDoesNotResolve()
    {
        var discovered = DiscoveredFrom(typeof(UnresolvableTargetPatch));

        Assert.ThatCollection(discovered).Has.Count(0);
    }

    [Test]
    public static void ScanFindsAPatchMethodRecognizedOnlyByItsName()
    {
        var discovered = DiscoveredFrom(typeof(NameOnlyPatch));
        var barMethod = typeof(Targets).GetMethod(nameof(Targets.Bar));

        Assert.ThatCollection(discovered).Has.Count(1);
        Assert.That(discovered[0].Target == barMethod).Is.True();
        Assert.That(discovered[0].PatchType).Is.EqualTo(OnTheFlyPatchType.Postfix);
    }

    [Test]
    public static void ScanResolvesAPropertyGetterTarget()
    {
        var discovered = DiscoveredFrom(typeof(GetterTargetPatch));
        var getter = typeof(Targets).GetProperty(nameof(Targets.Baz)).GetGetMethod();

        Assert.ThatCollection(discovered).Has.Count(1);
        Assert.That(discovered[0].Target == getter).Is.True();
    }

    [Test]
    public static void ScanTargetsEveryPatchMethodAtWhatTargetMethodReturns()
    {
        var discovered = DiscoveredFrom(typeof(TargetMethodPatch));
        var fooMethod = typeof(Targets).GetMethod(nameof(Targets.Foo));

        Assert.ThatCollection(discovered).Has.Count(2);
        Assert.That(discovered.All(d => d.Target == fooMethod)).Is.True();
        Assert
            .That(
                discovered.Any(d =>
                    d.PatchMethod.Name == "Prefix" && d.PatchType == OnTheFlyPatchType.Prefix
                )
            )
            .Is.True();
        Assert
            .That(
                discovered.Any(d =>
                    d.PatchMethod.Name == "AttributedPostfix"
                    && d.PatchType == OnTheFlyPatchType.Postfix
                )
            )
            .Is.True();
    }

    [Test]
    public static void ScanResolvesAHarmonyTargetMethodAttributedMethod()
    {
        var discovered = DiscoveredFrom(typeof(AttributedTargetMethodPatch));
        var barMethod = typeof(Targets).GetMethod(nameof(Targets.Bar));

        Assert.ThatCollection(discovered).Has.Count(1);
        Assert.That(discovered[0].Target == barMethod).Is.True();
    }

    [Test]
    public static void ScanDiscoversEachPatchMethodForEveryTargetMethodsResult()
    {
        var discovered = DiscoveredFrom(typeof(TargetMethodsPatch));
        var fooMethod = typeof(Targets).GetMethod(nameof(Targets.Foo));
        var barMethod = typeof(Targets).GetMethod(nameof(Targets.Bar));

        Assert.ThatCollection(discovered).Has.Count(4);
        foreach (var target in new[] { fooMethod, barMethod })
        {
            foreach (var patchType in new[] { OnTheFlyPatchType.Prefix, OnTheFlyPatchType.Postfix })
            {
                Assert
                    .That(discovered.Any(d => d.Target == target && d.PatchType == patchType))
                    .Is.True();
            }
        }
    }

    [Test]
    public static void ScanSkipsAClassWhoseTargetMethodReturnsNull()
    {
        var discovered = DiscoveredFrom(typeof(NullTargetMethodPatch));

        Assert.ThatCollection(discovered).Has.Count(0);
    }

    [Test]
    public static void ScanSkipsAClassCombiningTargetMethodWithANamedHarmonyPatchTarget()
    {
        var discovered = DiscoveredFrom(typeof(TargetMethodWithNamedTargetPatch));

        Assert.ThatCollection(discovered).Has.Count(0);
    }
}
