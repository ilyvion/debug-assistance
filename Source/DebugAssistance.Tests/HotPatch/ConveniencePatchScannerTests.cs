using DebugAssistance.HotPatch;
using DevTools.Testing;

namespace DebugAssistance.Tests.HotPatch;

[TestFixture(TestType.MainMenu)]
internal sealed class ConveniencePatchScannerTests
{
#pragma warning disable IDE0060 // Remove unused parameter -- only its type matters to the test
    private static class ConveniencePatchFixtures
    {
        [ConveniencePatch(
            "Skip it",
            "A prefix that skips the method.",
            ConveniencePatchType.Prefix
        )]
        internal static bool Prefix() => false;

        [ConveniencePatch(
            "Log return",
            "A postfix that logs the return value.",
            ConveniencePatchType.Postfix
        )]
        internal static void Postfix(object __result) { }

        [ConveniencePatch(
            "Swallow exception",
            "A finalizer that swallows the exception.",
            ConveniencePatchType.Finalizer
        )]
        internal static Exception? Finalizer(Exception? __exception) => null;
#pragma warning restore IDE0060

        // No [ConveniencePatch] attribute at all -- must never show up as a discovered one.
        internal static void NotAConveniencePatch() { }
    }

    private static List<ConveniencePatch> ScanThisAssembly() =>
        ConveniencePatchScanner.Scan([typeof(ConveniencePatchScannerTests).Assembly]);

    private static List<ConveniencePatch> DiscoveredFrom(Type patchContainer) =>
        [.. ScanThisAssembly().Where(patch => patch.PatchMethod.DeclaringType == patchContainer)];

    [Test]
    public static void ScanFindsEveryAttributedMethod()
    {
        var discovered = DiscoveredFrom(typeof(ConveniencePatchFixtures));

        Expect.AreEqual(3, discovered.Count);
        var names = discovered.Select(d => d.Name).ToList();
        Expect.IsTrue(names.Contains("Skip it"));
        Expect.IsTrue(names.Contains("Log return"));
        Expect.IsTrue(names.Contains("Swallow exception"));
    }

    [Test]
    public static void ScanMapsEachConveniencePatchTypeToItsOnTheFlyEquivalent()
    {
        var discovered = DiscoveredFrom(typeof(ConveniencePatchFixtures));

        var skipIt = discovered.Single(d => d.Name == "Skip it");
        Expect.AreEqual(OnTheFlyPatchType.Prefix, skipIt.PatchType);

        var logReturn = discovered.Single(d => d.Name == "Log return");
        Expect.AreEqual(OnTheFlyPatchType.Postfix, logReturn.PatchType);

        var swallow = discovered.Single(d => d.Name == "Swallow exception");
        Expect.AreEqual(OnTheFlyPatchType.Finalizer, swallow.PatchType);
    }

    [Test]
    public static void ScanCarriesTheAttributesDescription()
    {
        var discovered = DiscoveredFrom(typeof(ConveniencePatchFixtures));

        var skipIt = discovered.Single(d => d.Name == "Skip it");
        Expect.AreEqual("A prefix that skips the method.", skipIt.Description);
    }

    [Test]
    public static void ScanSkipsAMethodWithNoConveniencePatchAttribute()
    {
        var discovered = DiscoveredFrom(typeof(ConveniencePatchFixtures));

        Expect.IsFalse(discovered.Any(d => d.PatchMethod.Name == "NotAConveniencePatch"));
    }

    [Test]
    public static void DebugAssistancesOwnBuiltInsAreAllDiscoverable()
    {
        var discovered = ConveniencePatchScanner.Scan([typeof(ConveniencePatchType).Assembly]);

        Expect.AreEqual(7, discovered.Count);
    }
}
