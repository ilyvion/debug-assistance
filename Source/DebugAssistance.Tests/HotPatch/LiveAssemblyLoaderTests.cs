using DebugAssistance.HotPatch;
using DevTools.Testing;

namespace DebugAssistance.Tests.HotPatch;

[TestFixture(TestType.MainMenu)]
internal sealed class LiveAssemblyLoaderTests
{
    private static string UniqueFixturePath()
    {
        var dir = Path.Combine(Path.GetTempPath(), "DebugAssistanceTests");
        _ = Directory.CreateDirectory(dir);
        return Path.Combine(dir, $"DALiveAssemblyLoaderFixture_{Guid.NewGuid():N}.dll");
    }

    // A tiny real assembly containing exactly one uniquely-named, otherwise-empty type — enough
    // to tell two builds of "the same path, rebuilt" apart by which marker type they contain,
    // without needing anything Reflection.Emit-tricky (unlike MethodBrowserTests' broken-type
    // fixture, LiveAssemblyLoader itself never inspects types).
    private static byte[] BuildFixtureBytes(string markerTypeName)
    {
        var assemblyName = new AssemblyName($"DALiveAssemblyLoaderContent_{Guid.NewGuid():N}");
        var dir = Path.Combine(Path.GetTempPath(), "DebugAssistanceTests");
        _ = Directory.CreateDirectory(dir);
        var fileName = assemblyName.Name + ".dll";

        var assemblyBuilder = new FixtureAssemblyBuilder(assemblyName, dir, fileName);
        var moduleBuilder = assemblyBuilder.Module;
        var typeBuilder = moduleBuilder.DefineType(
            markerTypeName,
            TypeAttributes.Public | TypeAttributes.Class
        );
        _ = typeBuilder.CreateType();
        assemblyBuilder.Save();

        return File.ReadAllBytes(Path.Combine(dir, fileName));
    }

    [Test]
    public static void LoadReturnsAnAssemblyContainingTheExpectedMarkerType()
    {
        var path = UniqueFixturePath();
        File.WriteAllBytes(path, BuildFixtureBytes("Fixture.Marker"));
        var loader = new LiveAssemblyLoader();

        var loaded = loader.Load(path);

        Expect.IsTrue(loaded.Assembly.GetType("Fixture.Marker") is not null);
    }

    [Test]
    public static void GetLoadedReturnsNullForAPathThatWasNeverLoaded()
    {
        var loader = new LiveAssemblyLoader();

        Expect.IsTrue(loader.GetLoaded(UniqueFixturePath()) is null);
    }

    [Test]
    public static void GetLoadedReturnsTheMostRecentLoadForAPath()
    {
        var path = UniqueFixturePath();
        File.WriteAllBytes(path, BuildFixtureBytes("Fixture.Marker"));
        var loader = new LiveAssemblyLoader();

        var loaded = loader.Load(path);

        Expect.IsTrue(ReferenceEquals(loader.GetLoaded(path)!.Value.Assembly, loaded.Assembly));
    }

    // Assembly.Load(byte[]) (unlike LoadFrom) never memory-maps or locks the file it read from —
    // the whole point is that the player can rebuild the DLL mid-session without restarting
    // RimWorld. Overwriting it here would throw IOException if it were locked.
    [Test]
    public static void LoadDoesNotLockTheFileOnDiskForFurtherWrites()
    {
        var path = UniqueFixturePath();
        File.WriteAllBytes(path, BuildFixtureBytes("Fixture.Lockable"));
        var loader = new LiveAssemblyLoader();
        _ = loader.Load(path);

        File.WriteAllBytes(path, BuildFixtureBytes("Fixture.Overwritten"));
    }

    [Test]
    public static void LoadingTheSamePathTwiceReplacesTheAssemblyAndIncrementsTheGeneration()
    {
        var path = UniqueFixturePath();
        File.WriteAllBytes(path, BuildFixtureBytes("Fixture.First"));
        var loader = new LiveAssemblyLoader();
        var first = loader.Load(path);
        File.WriteAllBytes(path, BuildFixtureBytes("Fixture.Second"));

        var second = loader.Load(path);

        Expect.IsFalse(ReferenceEquals(second.Assembly, first.Assembly));
        Expect.IsTrue(second.Assembly.GetType("Fixture.Second") is not null);
        Expect.GreaterThan(second.Generation, first.Generation);
    }

    // The generation counter disambiguates reloads of the *same* path in the active-patch list
    // ("MyPatches#2") -- an unrelated path's own reloads must count separately rather than
    // sharing one global counter, or two different patch assemblies loaded once each would show
    // as #1 and #2 instead of both starting at #1.
    [Test]
    public static void EachPathCountsItsOwnGenerationsIndependently()
    {
        var pathA = UniqueFixturePath();
        var pathB = UniqueFixturePath();
        File.WriteAllBytes(pathA, BuildFixtureBytes("Fixture.A1"));
        File.WriteAllBytes(pathB, BuildFixtureBytes("Fixture.B1"));
        var loader = new LiveAssemblyLoader();

        var a1 = loader.Load(pathA);
        var b1 = loader.Load(pathB);
        File.WriteAllBytes(pathA, BuildFixtureBytes("Fixture.A2"));
        var a2 = loader.Load(pathA);

        Expect.AreEqual(1, a1.Generation);
        Expect.AreEqual(1, b1.Generation);
        Expect.AreEqual(2, a2.Generation);
    }

    [Test]
    public static void GetAllLoadedListsEveryLoadedPathWithItsCurrentGeneration()
    {
        var pathA = UniqueFixturePath();
        var pathB = UniqueFixturePath();
        File.WriteAllBytes(pathA, BuildFixtureBytes("Fixture.A"));
        File.WriteAllBytes(pathB, BuildFixtureBytes("Fixture.B"));
        var loader = new LiveAssemblyLoader();
        var a = loader.Load(pathA);
        var b = loader.Load(pathB);

        var all = loader.GetAllLoaded();

        Expect.AreEqual(2, all.Count);
        Expect.IsTrue(
            all.Any(entry => entry.Path == pathA && entry.Loaded.Generation == a.Generation)
        );
        Expect.IsTrue(
            all.Any(entry => entry.Path == pathB && entry.Loaded.Generation == b.Generation)
        );
    }

    // Reloading a path overwrites GetAllLoaded's entry for it with the new generation rather than
    // appending a second entry -- the picker should only ever offer the current generation of a
    // given path, since browsing an older, superseded generation for new patches makes no sense.
    [Test]
    public static void GetAllLoadedReflectsOnlyTheMostRecentGenerationOfAReloadedPath()
    {
        var path = UniqueFixturePath();
        File.WriteAllBytes(path, BuildFixtureBytes("Fixture.First"));
        var loader = new LiveAssemblyLoader();
        _ = loader.Load(path);
        File.WriteAllBytes(path, BuildFixtureBytes("Fixture.Second"));
        var second = loader.Load(path);

        var all = loader.GetAllLoaded();

        Expect.AreEqual(1, all.Count);
        Expect.AreEqual(second.Generation, all[0].Loaded.Generation);
    }

    [Test]
    public static void GetPathForAssemblyReturnsNullForAnAssemblyNeverLoadedThroughThisLoader()
    {
        var loader = new LiveAssemblyLoader();

        Expect.IsTrue(loader.GetPathForAssembly(typeof(object).Assembly) is null);
    }

    [Test]
    public static void GetPathForAssemblyResolvesTheCurrentlyLoadedGeneration()
    {
        var path = UniqueFixturePath();
        File.WriteAllBytes(path, BuildFixtureBytes("Fixture.Marker"));
        var loader = new LiveAssemblyLoader();
        var loaded = loader.Load(path);

        Expect.AreEqual(path, loader.GetPathForAssembly(loaded.Assembly));
    }

    // A CapturedPatchFrame built before a reload can still hold a live MethodBase against the
    // *previous* generation's Assembly instance — see FrameDecompiler's own regression test for
    // why: the classic .NET/Mono runtime RimWorld embeds never actually unloads it. Loading a path
    // again overwrites GetLoaded's per-path entry with the new generation, but GetPathForAssembly
    // must still resolve the superseded instance back to its path rather than reporting it as gone.
    [Test]
    public static void GetPathForAssemblyStillResolvesAGenerationSupersededByAReload()
    {
        var path = UniqueFixturePath();
        File.WriteAllBytes(path, BuildFixtureBytes("Fixture.First"));
        var loader = new LiveAssemblyLoader();
        var first = loader.Load(path);
        File.WriteAllBytes(path, BuildFixtureBytes("Fixture.Second"));
        var second = loader.Load(path);

        Expect.AreEqual(path, loader.GetPathForAssembly(first.Assembly));
        Expect.AreEqual(path, loader.GetPathForAssembly(second.Assembly));
    }

    // Harmony resolves an applied patch method by module MVID + metadata token, so two
    // generations built from identical bytes must still get distinct MVIDs.
    [Test]
    public static void LoadingIdenticalBytesTwiceGivesEachGenerationItsOwnModuleVersionId()
    {
        var path = UniqueFixturePath();
        File.WriteAllBytes(path, BuildFixtureBytes("Fixture.Same"));
        var loader = new LiveAssemblyLoader();

        var first = loader.Load(path);
        var second = loader.Load(path);

        Expect.IsFalse(
            first.Assembly.ManifestModule.ModuleVersionId
                == second.Assembly.ManifestModule.ModuleVersionId
        );
    }

    private static int _reloadedPostfixTargetCalls;

    // The exception handler makes Harmony on 1.7 compile the patched method into a generated
    // assembly bound to the patch method's exact assembly.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ReloadedPostfixTarget()
    {
        try
        {
            _reloadedPostfixTargetCalls++;
        }
        catch (InvalidOperationException) { }
    }

    // A static, parameterless no-op `Fixture.Patches.Postfix`, usable as a Harmony postfix.
    private static byte[] BuildPostfixFixtureBytes()
    {
        var assemblyName = new AssemblyName($"DALiveAssemblyLoaderPostfix_{Guid.NewGuid():N}");
        var dir = Path.Combine(Path.GetTempPath(), "DebugAssistanceTests");
        _ = Directory.CreateDirectory(dir);
        var fileName = assemblyName.Name + ".dll";

        var assemblyBuilder = new FixtureAssemblyBuilder(assemblyName, dir, fileName);
        var type = assemblyBuilder.Module.DefineType(
            "Fixture.Patches",
            TypeAttributes.Public | TypeAttributes.Class
        );
        var method = type.DefineMethod(
            "Postfix",
            MethodAttributes.Public | MethodAttributes.Static,
            typeof(void),
            Type.EmptyTypes
        );
        method.GetILGenerator().Emit(System.Reflection.Emit.OpCodes.Ret);
        _ = type.CreateType();
        assemblyBuilder.Save();

        return File.ReadAllBytes(Path.Combine(dir, fileName));
    }

    // Harmony binds a patch method to the exact loaded assembly declaring it, so a reload of a
    // path, which keeps its simple name, must not resolve back to an earlier generation.
    [Test]
    public static void APatchMethodFromAReloadedGenerationCanBeApplied()
    {
        var path = UniqueFixturePath();
        File.WriteAllBytes(path, BuildPostfixFixtureBytes());
        var loader = new LiveAssemblyLoader();
        var first = loader.Load(path);
        var second = loader.Load(path);
        var manager = new HotPatchManager("test.debugassistance.liveassemblyloadertests.reload");
        var target = AccessTools.Method(
            typeof(LiveAssemblyLoaderTests),
            nameof(ReloadedPostfixTarget)
        );
        try
        {
            foreach (var loaded in new[] { first, second })
            {
                var (patch, error) = manager.Apply(
                    target,
                    loaded
                        .Assembly.GetType("Fixture.Patches")
                        .OrThrow()
                        .GetMethod("Postfix")
                        .OrThrow(),
                    OnTheFlyPatchType.Postfix,
                    path,
                    loaded.Generation
                );

                Expect.IsTrue(error is null, error ?? "");
                Expect.IsTrue(patch is not null);
            }

            var callsBefore = _reloadedPostfixTargetCalls;
            ReloadedPostfixTarget();
            Expect.AreEqual(callsBefore + 1, _reloadedPostfixTargetCalls);
        }
        finally
        {
            _ = manager.RemoveMany([.. manager.ActivePatches.Select(patch => patch.Id)]);
        }
    }

    [Test]
    public static void GetLoadedStampReturnsTheStampOfTheFileAsItWasLoaded()
    {
        var path = UniqueFixturePath();
        File.WriteAllBytes(path, BuildFixtureBytes("Fixture.Marker"));
        var loader = new LiveAssemblyLoader();
        var before = FileStamp.Read(path);

        _ = loader.Load(path);

        Expect.IsTrue(before is not null && loader.GetLoadedStamp(path) == before);
    }

    [Test]
    public static void GetLoadedStampReturnsNullForAPathThatWasNeverLoaded() =>
        Expect.IsTrue(new LiveAssemblyLoader().GetLoadedStamp(UniqueFixturePath()) is null);

    [Test]
    public static void FileStampReadReturnsNullForAMissingFile() =>
        Expect.IsTrue(FileStamp.Read(UniqueFixturePath()) is null);

    [Test]
    public static void FileStampReadReportsTheFilesSize()
    {
        var path = UniqueFixturePath();
        File.WriteAllBytes(path, new byte[42]);

        Expect.IsTrue(FileStamp.Read(path)?.Length == 42);
    }
}
