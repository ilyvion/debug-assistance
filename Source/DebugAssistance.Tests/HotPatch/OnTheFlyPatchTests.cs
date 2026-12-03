using DebugAssistance.HotPatch;
using DevTools.Testing;

namespace DebugAssistance.Tests.HotPatch;

[TestFixture(TestType.MainMenu)]
internal sealed class OnTheFlyPatchTests
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void FixtureTarget() { }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void FixturePatchMethod() { }

    [Test]
    public static void CreatePopulatesEveryFieldFromItsArguments()
    {
        var target = typeof(OnTheFlyPatchTests)
            .GetMethod(nameof(FixtureTarget), BindingFlags.NonPublic | BindingFlags.Static)
            .OrThrow();
        var patchMethod = typeof(OnTheFlyPatchTests)
            .GetMethod(nameof(FixturePatchMethod), BindingFlags.NonPublic | BindingFlags.Static)
            .OrThrow();

        var patch = OnTheFlyPatch.Create(
            target,
            patchMethod,
            patchMethod,
            OnTheFlyPatchType.Prefix,
            "/some/path/Patches.dll",
            3,
            OnTheFlyPatchOrigin.Discovered
        );

        Expect.AreEqual(target.Name, patch.Target.Name);
        Expect.AreEqual(patchMethod.Name, patch.PatchMethod.Name);
        Expect.AreEqual(patchMethod.Name, patch.AppliedMethod.Name);
        Expect.AreEqual(OnTheFlyPatchType.Prefix, patch.PatchType);
        Expect.AreEqual("/some/path/Patches.dll", patch.SourceAssemblyPath);
        Expect.AreEqual(3, patch.SourceAssemblyGeneration);
        Expect.AreEqual(OnTheFlyPatchOrigin.Discovered, patch.Origin);
    }

    [Test]
    public static void CreateGeneratesADifferentIdForEachCall()
    {
        var target = typeof(OnTheFlyPatchTests)
            .GetMethod(nameof(FixtureTarget), BindingFlags.NonPublic | BindingFlags.Static)
            .OrThrow();
        var patchMethod = typeof(OnTheFlyPatchTests)
            .GetMethod(nameof(FixturePatchMethod), BindingFlags.NonPublic | BindingFlags.Static)
            .OrThrow();

        var first = OnTheFlyPatch.Create(
            target,
            patchMethod,
            patchMethod,
            OnTheFlyPatchType.Prefix,
            "path",
            1
        );
        var second = OnTheFlyPatch.Create(
            target,
            patchMethod,
            patchMethod,
            OnTheFlyPatchType.Prefix,
            "path",
            1
        );

        Expect.IsFalse(first.Id.Equals(second.Id));
    }
}
