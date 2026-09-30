using DebugAssistance.HotPatch;
using DevTools.Testing;

namespace DebugAssistance.Tests.HotPatch;

[TestFixture(TestType.MainMenu)]
internal sealed class DiscoveredPatchExclusionsTests
{
    private static readonly PatchIdentity Identity = new(
        "Target::Method()",
        "Patches::Prefix()",
        OnTheFlyPatchType.Prefix
    );

    [Test]
    public static void NothingIsExcludedByDefault() =>
        Expect.IsFalse(new DiscoveredPatchExclusions().IsExcluded("a.dll", Identity));

    [Test]
    public static void ExcludeAppliesOnlyToTheGivenPath()
    {
        var exclusions = new DiscoveredPatchExclusions();

        exclusions.Exclude("a.dll", Identity);

        Expect.IsTrue(exclusions.IsExcluded("a.dll", Identity));
        Expect.IsFalse(exclusions.IsExcluded("b.dll", Identity));
    }

    [Test]
    public static void IncludeUndoesAnExclusion()
    {
        var exclusions = new DiscoveredPatchExclusions();
        exclusions.Exclude("a.dll", Identity);

        exclusions.Include("a.dll", Identity);

        Expect.IsFalse(exclusions.IsExcluded("a.dll", Identity));
    }
}
