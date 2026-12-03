using System.Diagnostics;
using DebugAssistance.Capture;
using DevTools.Testing;

namespace DebugAssistance.Tests.Capture;

[TestFixture(TestType.MainMenu)]
internal sealed class FrameModResolverTests
{
    [Test]
    public static void ResolveLiveFrameFallsBackToAssemblyResolutionForAnUnpatchedMethod()
    {
        var stackFrame = new StackTrace(fNeedFileInfo: false).GetFrame(0).OrThrow();
        var liveFrame = new CapturedStackFrame("raw", null, null, fileName: null, lineNumber: null);
        var parsedFrame = new CapturedStackFrame(
            "raw",
            typeof(FrameModResolverTests).FullName,
            nameof(ResolveLiveFrameFallsBackToAssemblyResolutionForAnUnpatchedMethod),
            fileName: null,
            lineNumber: null
        );

        FrameModResolver.ResolveLiveFrame(liveFrame, stackFrame);
        FrameModResolver.ResolveParsedFrame(parsedFrame);

        // A method Harmony has never patched must resolve the same way through both paths —
        // in particular, never the empty string GetPatchInfo(unpatched-method)?.Owners produces.
        Expect.IsFalse(string.IsNullOrEmpty(liveFrame.ResolvedModName));
        Expect.AreEqual(parsedFrame.ResolvedModName, liveFrame.ResolvedModName);
    }

    // NoInlining: a trivial one-liner like this is a prime JIT-inlining candidate, and an inlined
    // call site bypasses Harmony's patch entirely — the JIT resolves it against the original IL
    // before harmony.Patch ever runs, collapsing the exception's captured stack down to just the
    // caller and leaving no trampoline frame for GetOriginalMethodFromStackframe to find.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void MethodToPatch() =>
        throw new InvalidOperationException("FrameModResolverTests probe exception");

#pragma warning disable IDE0051 // Used as a Harmony patch method, invoked by reflection
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void NoOpPrefix() { }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void NoOpPostfix() { }
#pragma warning restore IDE0051

    [Test]
    public static void ResolveLiveFrameAttributesAPatchedMethodToItsOriginalNotTheTrampoline()
    {
        var harmony = new Harmony("test.debugassistance.framemodresolvertests");
        try
        {
            var original = AccessTools.Method(typeof(FrameModResolverTests), nameof(MethodToPatch));
            _ = harmony.Patch(
                original,
                prefix: new HarmonyMethod(
                    AccessTools.Method(typeof(FrameModResolverTests), nameof(NoOpPrefix))
                ),
                postfix: new HarmonyMethod(
                    AccessTools.Method(typeof(FrameModResolverTests), nameof(NoOpPostfix))
                )
            );

            StackFrame[] capturedFrames = [];
            try
            {
                MethodToPatch();
            }
            catch (InvalidOperationException ex)
            {
                capturedFrames = new StackTrace(ex, fNeedFileInfo: false).GetFrames() ?? [];
            }

            // The merged prefix/original/postfix trampoline is whichever captured frame Harmony
            // itself maps back to `original` — not necessarily frame 0, and not identifiable by
            // name/DeclaringType alone, since that's exactly the information this frame is
            // missing before resolution.
            var patchedFrame =
                capturedFrames.FirstOrDefault(candidate =>
                    ReferenceEquals(Harmony.GetOriginalMethodFromStackframe(candidate), original)
                )
                ?? throw new InvalidOperationException(
                    "No captured frame mapped back to the patched original method. Frames seen: "
                        + string.Join(
                            " | ",
                            capturedFrames.Select(f =>
                                $"{f.GetMethod()?.DeclaringType?.FullName}.{f.GetMethod()?.Name}"
                            )
                        )
                );

            var frame = new CapturedStackFrame(
                "raw",
                null,
                null,
                fileName: null,
                lineNumber: null,
                ilOffset: patchedFrame.GetILOffset()
            );
            FrameModResolver.ResolveLiveFrame(frame, patchedFrame);

            Expect.AreEqual(typeof(FrameModResolverTests).FullName, frame.DeclaringTypeName);
            Expect.AreEqual(nameof(MethodToPatch), frame.MethodName);
            // Resolving to the original method's identity must not discard the captured offset,
            // even though it was measured against the trampoline's own IL layout and may
            // therefore highlight the wrong line — a plausibly-wrong highlight beats none.
            Expect.AreEqual(patchedFrame.GetILOffset(), frame.IlOffset);
            // Attribution belongs to the original method's own assembly, never to whichever
            // mod(s) patched it — that's what the Patches entries below are for instead.
            Expect.IsTrue(frame.ResolvedModName != "test.debugassistance.framemodresolvertests");
            Expect.IsTrue(frame.Patches.Any(p => p.PatchKind == "prefix"));
            Expect.IsTrue(frame.Patches.Any(p => p.PatchKind == "postfix"));
            Expect.IsTrue(
                frame.Patches.All(p => p.OwnerModId == "test.debugassistance.framemodresolvertests")
            );
        }
        finally
        {
            harmony.UnpatchAll("test.debugassistance.framemodresolvertests");
        }
    }

    [Test]
    public static void BuildAssemblyToModNameMapMapsEachAssemblyToItsOwningMod()
    {
        var modAssembly = typeof(FrameModResolverTests).Assembly;
        var otherAssembly = typeof(object).Assembly;
        (string ModName, IEnumerable<Assembly> Assemblies)[] mods =
        [
            ("Debug Assistance", [modAssembly]),
            ("mscorlib", [otherAssembly]),
        ];

        var map = FrameModResolver.BuildAssemblyToModNameMap(mods);

        Expect.AreEqual("Debug Assistance", map[modAssembly]);
        Expect.AreEqual("mscorlib", map[otherAssembly]);
    }

    [Test]
    public static void BuildAssemblyToModNameMapFirstModWinsWhenAnAssemblyIsClaimedTwice()
    {
        var assembly = typeof(FrameModResolverTests).Assembly;
        (string ModName, IEnumerable<Assembly> Assemblies)[] mods =
        [
            ("First", [assembly]),
            ("Second", [assembly]),
        ];

        var map = FrameModResolver.BuildAssemblyToModNameMap(mods);

        Expect.AreEqual("First", map[assembly]);
    }

    [Test]
    public static void BuildAssemblyToModNameMapIsEmptyForNoMods()
    {
        var map = FrameModResolver.BuildAssemblyToModNameMap([]);

        Expect.IsEmpty(map);
    }

    [Test]
    public static void ClassifyFrameworkAssemblyResolvesTheBaseGameAssemblyToRimWorld()
    {
        var name = FrameModResolver.ClassifyFrameworkAssembly(typeof(Game).Assembly);

        Expect.AreEqual("RimWorld", name);
    }

#if v1_7_OR_GREATER
    [Test]
    public static void ClassifyFrameworkAssemblyResolvesTheUnityStubsToWaylith()
    {
        var name = FrameModResolver.ClassifyFrameworkAssembly(typeof(Rect).Assembly);

        Expect.AreEqual("Waylith", name);
    }

    [Test]
    public static void ClassifyFrameworkAssemblyResolvesTheWaylithEngineToWaylith()
    {
        var waylith = AppDomain
            .CurrentDomain.GetAssemblies()
            .First(assembly => assembly.GetName().Name == "Waylith");

        var name = FrameModResolver.ClassifyFrameworkAssembly(waylith);

        Expect.AreEqual("Waylith", name);
    }
#else
    [Test]
    public static void ClassifyFrameworkAssemblyResolvesAnyUnityEngineModuleToUnity()
    {
        var name = FrameModResolver.ClassifyFrameworkAssembly(typeof(Rect).Assembly);

        Expect.AreEqual("Unity", name);
    }
#endif

    [Test]
    public static void ClassifyFrameworkAssemblyResolvesTheBclToDotNetRuntime()
    {
        var name = FrameModResolver.ClassifyFrameworkAssembly(typeof(object).Assembly);

        Expect.AreEqual(".NET Runtime", name);
    }

    [Test]
    public static void ClassifyFrameworkAssemblyReturnsNullForAnOrdinaryModAssembly()
    {
        var name = FrameModResolver.ClassifyFrameworkAssembly(
            typeof(FrameModResolverTests).Assembly
        );

        Expect.IsTrue(name is null);
    }

    [Test]
    public static void FindTypeByNameResolvesARealTypeFromAnAlreadyLoadedAssembly()
    {
        var type = FrameModResolver.FindTypeByName(typeof(CaptureStore).FullName);

        Expect.IsTrue(ReferenceEquals(type, typeof(CaptureStore)));
    }

    [Test]
    public static void FindTypeByNameReturnsNullForAnUnknownTypeName()
    {
        var type = FrameModResolver.FindTypeByName("DebugAssistance.Capture.ThisTypeDoesNotExist");

        Expect.IsTrue(type is null);
    }

    [Test]
    public static void FindTypeByNameReturnsNullForNullOrEmptyInput()
    {
        Expect.IsTrue(FrameModResolver.FindTypeByName(null) is null);
        Expect.IsTrue(FrameModResolver.FindTypeByName("") is null);
    }

    [Test]
    public static void ResolveParsedFrameResolvesThisModsOwnAssembly()
    {
        var frame = new CapturedStackFrame(
            "raw",
            typeof(CaptureStore).FullName,
            "Add",
            fileName: null,
            lineNumber: null
        );

        FrameModResolver.ResolveParsedFrame(frame);

        Expect.AreEqual("DebugAssistance", frame.ResolvedAssemblyShortName);
        Expect.IsTrue(frame.ResolvedModName != FrameModResolver.UnresolvableLabel);
    }

    [Test]
    public static void ResolveParsedFrameIsUnresolvableWhenTheDeclaringTypeCannotBeFound()
    {
        var frame = new CapturedStackFrame(
            "raw",
            "Some.Totally.Unknown.Type",
            "Method",
            fileName: null,
            lineNumber: null
        );

        FrameModResolver.ResolveParsedFrame(frame);

        Expect.AreEqual(FrameModResolver.UnresolvableLabel, frame.ResolvedModName);
    }
}
