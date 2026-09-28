using DebugAssistance.HotPatch;
using RimTestRedux;

namespace DebugAssistance.Tests.HotPatch;

[TestSuite]
internal static class DiscoveredPatchExclusionsTests
{
    private static readonly PatchIdentity Identity = new(
        "Target::Method()",
        "Patches::Prefix()",
        OnTheFlyPatchType.Prefix
    );

    [Test]
    public static void NothingIsExcludedByDefault() =>
        Assert.That(new DiscoveredPatchExclusions().IsExcluded("a.dll", Identity)).Is.False();

    [Test]
    public static void ExcludeAppliesOnlyToTheGivenPath()
    {
        var exclusions = new DiscoveredPatchExclusions();

        exclusions.Exclude("a.dll", Identity);

        Assert.That(exclusions.IsExcluded("a.dll", Identity)).Is.True();
        Assert.That(exclusions.IsExcluded("b.dll", Identity)).Is.False();
    }

    [Test]
    public static void IncludeUndoesAnExclusion()
    {
        var exclusions = new DiscoveredPatchExclusions();
        exclusions.Exclude("a.dll", Identity);

        exclusions.Include("a.dll", Identity);

        Assert.That(exclusions.IsExcluded("a.dll", Identity)).Is.False();
    }
}
