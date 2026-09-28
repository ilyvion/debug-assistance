using System.Reflection.Emit;
using DebugAssistance.HotPatch;
using RimTestRedux;

namespace DebugAssistance.Tests.HotPatch;

[TestSuite]
internal static class HotPatchSyncTests
{
    // Each test uses its own path so DiscoveredPatchExclusions and PreviousGenerationPatches never
    // see another test's state.
    private static string UniquePath() => $"/fixture/HotPatchSyncTests_{Guid.NewGuid():N}.dll";

    // The "new build" in most tests below is this test assembly itself: PatchIdentity resolves the
    // equivalent method by declaring type, name and signature, which finds the same method again.
    private static LoadedAssembly NewBuild(int generation = 2) =>
        new(typeof(HotPatchSyncTests).Assembly, generation);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int DiscoveredTarget(int value) => value;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int ManualTarget(int value) => value;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void EmittedPatchTarget() { }

#pragma warning disable IDE0051 // Used as Harmony patch methods, invoked by reflection
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void AddTenPostfix(ref int __result) => __result += 10;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void AddHundredPostfix(ref int __result) => __result += 100;
#pragma warning restore IDE0051

    private static MethodInfo Method(string name) =>
        AccessTools.Method(typeof(HotPatchSyncTests), name);

    private static DiscoveredPatch DiscoveredAddTen() =>
        new(
            Method(nameof(DiscoveredTarget)),
            Method(nameof(AddTenPostfix)),
            OnTheFlyPatchType.Postfix
        );

    // A saved-to-disk assembly declaring `typeName` with one static, parameterless `methodName`
    // returning `returnType`, loaded through LiveAssemblyLoader -- standing in for one generation
    // of a player's build.
    private static Assembly BuildPatchAssembly(string typeName, string methodName, Type returnType)
    {
        var name = $"DAHotPatchSyncFixture_{Guid.NewGuid():N}";
        var assemblyName = new AssemblyName(name);
        var dir = Path.Combine(Path.GetTempPath(), "DebugAssistanceTests");
        _ = Directory.CreateDirectory(dir);
        var fileName = name + ".dll";

        var assemblyBuilder = AppDomain.CurrentDomain.DefineDynamicAssembly(
            assemblyName,
            AssemblyBuilderAccess.Save,
            dir
        );
        var moduleBuilder = assemblyBuilder.DefineDynamicModule(assemblyName.Name, fileName);
        var type = moduleBuilder.DefineType(typeName, TypeAttributes.Public | TypeAttributes.Class);
        var method = type.DefineMethod(
            methodName,
            MethodAttributes.Public | MethodAttributes.Static,
            returnType,
            Type.EmptyTypes
        );
        var il = method.GetILGenerator();
        if (returnType != typeof(void))
        {
            il.Emit(OpCodes.Ldnull);
        }
        il.Emit(OpCodes.Ret);
        _ = type.CreateType();
        assemblyBuilder.Save(fileName);

        return new LiveAssemblyLoader().Load(Path.Combine(dir, fileName)).Assembly;
    }

    private static void RemoveAll(HotPatchManager manager) =>
        _ = manager.RemoveMany([.. manager.ActivePatches.Select(patch => patch.Id)]);

    [Test]
    public static void SyncAppliesDiscoveredPatchesAndReportsThemAsAddedWhenNothingWasActive()
    {
        var manager = new HotPatchManager("test.debugassistance.hotpatchsynctests.added");
        try
        {
            var result = HotPatchSync.Sync(
                manager,
                new DiscoveredPatchExclusions(),
                UniquePath(),
                NewBuild(1),
                [],
                [DiscoveredAddTen()]
            );

            Assert.ThatCollection(result.Added).Has.Count(1);
            Assert.ThatCollection(result.Replaced).Has.Count(0);
            Assert.That(result.Added[0].Origin).Is.EqualTo(OnTheFlyPatchOrigin.Discovered);
            Assert.That(result.Added[0].SourceAssemblyGeneration).Is.EqualTo(1);
            Assert.That(DiscoveredTarget(1)).Is.EqualTo(11);
        }
        finally
        {
            RemoveAll(manager);
        }
    }

    // The previous generation's patch must be unpatched, not left running next to its
    // replacement -- otherwise the postfix would add 10 twice.
    [Test]
    public static void SyncRemovesThePreviousGenerationsPatchAndReportsItsReapplicationAsReplaced()
    {
        var manager = new HotPatchManager("test.debugassistance.hotpatchsynctests.replaced");
        var path = UniquePath();
        try
        {
            var discovered = DiscoveredAddTen();
            var (old, _) = manager.Apply(
                discovered.Target,
                discovered.PatchMethod,
                discovered.PatchType,
                path,
                1,
                OnTheFlyPatchOrigin.Discovered
            );

            var result = HotPatchSync.Sync(
                manager,
                new DiscoveredPatchExclusions(),
                path,
                NewBuild(),
                [old!],
                [discovered]
            );

            Assert.ThatCollection(result.Replaced).Has.Count(1);
            Assert.ThatCollection(result.Added).Has.Count(0);
            Assert.ThatCollection(result.Removed).Has.Count(0);
            Assert.That(manager.ActivePatches.Any(patch => patch.Id == old!.Id)).Is.False();
            Assert.ThatCollection(manager.ActivePatches).Has.Count(1);
            Assert.That(DiscoveredTarget(1)).Is.EqualTo(11);
        }
        finally
        {
            RemoveAll(manager);
        }
    }

    [Test]
    public static void SyncReportsADiscoveredPatchTheNewBuildNoLongerDeclaresAsRemoved()
    {
        var manager = new HotPatchManager("test.debugassistance.hotpatchsynctests.removed");
        var path = UniquePath();
        try
        {
            var discovered = DiscoveredAddTen();
            var (old, _) = manager.Apply(
                discovered.Target,
                discovered.PatchMethod,
                discovered.PatchType,
                path,
                1,
                OnTheFlyPatchOrigin.Discovered
            );

            var result = HotPatchSync.Sync(
                manager,
                new DiscoveredPatchExclusions(),
                path,
                NewBuild(),
                [old!],
                []
            );

            Assert.ThatCollection(result.Removed).Has.Count(1);
            Assert.That(result.Removed[0].Id.Equals(old!.Id)).Is.True();
            Assert.ThatCollection(manager.ActivePatches).Has.Count(0);
            Assert.That(DiscoveredTarget(1)).Is.EqualTo(1);
        }
        finally
        {
            RemoveAll(manager);
        }
    }

    [Test]
    public static void SyncSkipsAnExcludedDiscoveredPatch()
    {
        var manager = new HotPatchManager("test.debugassistance.hotpatchsynctests.skipped");
        var path = UniquePath();
        var exclusions = new DiscoveredPatchExclusions();
        var discovered = DiscoveredAddTen();
        exclusions.Exclude(path, PatchIdentity.Of(discovered));
        try
        {
            var result = HotPatchSync.Sync(manager, exclusions, path, NewBuild(), [], [discovered]);

            Assert.ThatCollection(result.Skipped).Has.Count(1);
            Assert.ThatCollection(result.Added).Has.Count(0);
            Assert.ThatCollection(manager.ActivePatches).Has.Count(0);
            Assert.That(DiscoveredTarget(1)).Is.EqualTo(1);
        }
        finally
        {
            RemoveAll(manager);
        }
    }

    [Test]
    public static void SyncCarriesAHandPickedPatchOverToTheNewGeneration()
    {
        var manager = new HotPatchManager("test.debugassistance.hotpatchsynctests.manual");
        var path = UniquePath();
        try
        {
            var (old, _) = manager.Apply(
                Method(nameof(ManualTarget)),
                Method(nameof(AddHundredPostfix)),
                OnTheFlyPatchType.Postfix,
                path,
                1,
                OnTheFlyPatchOrigin.Manual
            );

            var result = HotPatchSync.Sync(
                manager,
                new DiscoveredPatchExclusions(),
                path,
                NewBuild(2),
                [old!],
                []
            );

            Assert.ThatCollection(result.Replaced).Has.Count(1);
            var carried = result.Replaced[0];
            Assert.That(carried.Id == old!.Id).Is.False();
            Assert.That(carried.Origin).Is.EqualTo(OnTheFlyPatchOrigin.Manual);
            Assert.That(carried.PatchType).Is.EqualTo(OnTheFlyPatchType.Postfix);
            Assert.That(carried.SourceAssemblyGeneration).Is.EqualTo(2);
            Assert.That(ManualTarget(1)).Is.EqualTo(101);
        }
        finally
        {
            RemoveAll(manager);
        }
    }

    [Test]
    public static void SyncReportsAHandPickedPatchWithNoEquivalentInTheNewBuildAsNotFound()
    {
        var manager = new HotPatchManager("test.debugassistance.hotpatchsynctests.notfound");
        var path = UniquePath();
        try
        {
            var oldBuild = BuildPatchAssembly("Fixture.GonePatches", "Postfix", typeof(void));
            var (old, error) = manager.Apply(
                Method(nameof(EmittedPatchTarget)),
                oldBuild.GetType("Fixture.GonePatches")!.GetMethod("Postfix")!,
                OnTheFlyPatchType.Postfix,
                path,
                1,
                OnTheFlyPatchOrigin.Manual
            );
            Assert.That(error is null).Is.True();

            var result = HotPatchSync.Sync(
                manager,
                new DiscoveredPatchExclusions(),
                path,
                NewBuild(),
                [old!],
                []
            );

            Assert.ThatCollection(result.Failed).Has.Count(1);
            Assert.That(result.Failed[0].Reason).Is.EqualTo(SyncFailureReason.NotFound);
            Assert.ThatCollection(manager.ActivePatches).Has.Count(0);
        }
        finally
        {
            RemoveAll(manager);
        }
    }

    // Same type, name and (empty) parameter list, so PatchIdentity finds it -- but a postfix
    // returning string on a void target no longer passes PatchCompatibility.
    [Test]
    public static void SyncReportsAHandPickedPatchWhoseEquivalentIsNoLongerCompatibleAsIncompatible()
    {
        var manager = new HotPatchManager("test.debugassistance.hotpatchsynctests.incompatible");
        var path = UniquePath();
        try
        {
            var oldBuild = BuildPatchAssembly("Fixture.Patches", "Postfix", typeof(void));
            var newBuild = BuildPatchAssembly("Fixture.Patches", "Postfix", typeof(string));
            var (old, error) = manager.Apply(
                Method(nameof(EmittedPatchTarget)),
                oldBuild.GetType("Fixture.Patches")!.GetMethod("Postfix")!,
                OnTheFlyPatchType.Postfix,
                path,
                1,
                OnTheFlyPatchOrigin.Manual
            );
            Assert.That(error is null).Is.True();

            var result = HotPatchSync.Sync(
                manager,
                new DiscoveredPatchExclusions(),
                path,
                new LoadedAssembly(newBuild, 2),
                [old!],
                []
            );

            Assert.ThatCollection(result.Failed).Has.Count(1);
            Assert.That(result.Failed[0].Reason).Is.EqualTo(SyncFailureReason.Incompatible);
            Assert.ThatCollection(manager.ActivePatches).Has.Count(0);
        }
        finally
        {
            RemoveAll(manager);
        }
    }

    // A hand-picked patch identical to one the new build now declares by attribute is applied
    // once, not twice.
    [Test]
    public static void SyncAppliesAHandPickedPatchTheNewBuildAlsoDeclaresOnlyOnce()
    {
        var manager = new HotPatchManager("test.debugassistance.hotpatchsynctests.dedupe");
        var path = UniquePath();
        try
        {
            var discovered = DiscoveredAddTen();
            var (old, _) = manager.Apply(
                discovered.Target,
                discovered.PatchMethod,
                discovered.PatchType,
                path,
                1,
                OnTheFlyPatchOrigin.Manual
            );

            var result = HotPatchSync.Sync(
                manager,
                new DiscoveredPatchExclusions(),
                path,
                NewBuild(),
                [old!],
                [discovered]
            );

            Assert.ThatCollection(result.Replaced).Has.Count(1);
            Assert.That(result.Replaced[0].Origin).Is.EqualTo(OnTheFlyPatchOrigin.Discovered);
            Assert.ThatCollection(manager.ActivePatches).Has.Count(1);
            Assert.That(DiscoveredTarget(1)).Is.EqualTo(11);
        }
        finally
        {
            RemoveAll(manager);
        }
    }

    [Test]
    public static void PreviousGenerationPatchesKeepsOnlyOtherGenerationsOfTheSamePath()
    {
        var path = UniquePath();
        var olderBuild = BuildPatchAssembly("Fixture.Older", "Postfix", typeof(void));
        var otherPathBuild = BuildPatchAssembly("Fixture.OtherPath", "Postfix", typeof(void));
        var current = typeof(HotPatchSyncTests).Assembly;
        var target = Method(nameof(EmittedPatchTarget));

        OnTheFlyPatch PatchFrom(MethodInfo method)
        {
            return OnTheFlyPatch.Create(target, method, method, OnTheFlyPatchType.Postfix, path, 1);
        }

        var fromOlder = PatchFrom(olderBuild.GetType("Fixture.Older").GetMethod("Postfix"));
        var fromOtherPath = PatchFrom(
            otherPathBuild.GetType("Fixture.OtherPath").GetMethod("Postfix")
        );
        var fromCurrent = PatchFrom(Method(nameof(AddTenPostfix)));

        string? PathOf(Assembly assembly)
        {
            return assembly == olderBuild || assembly == current ? path
                : assembly == otherPathBuild ? "/fixture/other.dll"
                : null;
        }

        var previous = HotPatchSync.PreviousGenerationPatches(
            [fromOlder, fromOtherPath, fromCurrent],
            PathOf,
            path,
            current
        );

        Assert.ThatCollection(previous).Has.Count(1);
        Assert.That(previous[0].Id.Equals(fromOlder.Id)).Is.True();
    }
}
