using DebugAssistance.Capture;
using DebugAssistance.Web;
using DevTools.Testing;

namespace DebugAssistance.Tests.Web;

[TestFixture(TestType.MainMenu)]
internal sealed class ErrorsEndpointsJsonTests
{
    private sealed class GenericDisplayNameFixture<T>
    {
#pragma warning disable CA1822 // Mark members as static -- deliberately an instance method
        public void DoTheThing() { }
#pragma warning restore CA1822
    }

    [Test]
    public static void ToListEntryJsonShapesTheErrorsOwnFieldsAndTheTopFramesModName()
    {
        var frame = new CapturedStackFrame(
            "raw",
            declaringTypeName: null,
            methodName: null,
            fileName: null,
            lineNumber: null
        )
        {
            ResolvedModName = "SomeMod",
        };
        var exception = new CapturedError(
            "System.InvalidOperationException",
            "boom",
            "trace",
            [frame],
            new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc)
        )
        {
            HarmonyRefHash = 0xABC,
        };

        var dto = ErrorsEndpoints.ToListEntryJson(exception);

        Expect.AreEqual(exception.DedupeKey, dto.DedupeKey);
        Expect.AreEqual("System.InvalidOperationException", dto.ErrorTypeName);
        Expect.AreEqual("boom", dto.Message);
        Expect.AreEqual(1, dto.OccurrenceCount);
        Expect.AreEqual(0xABC, dto.HarmonyRefHash);
        Expect.AreEqual("SomeMod", dto.TopFrameModName);
    }

    [Test]
    public static void ToListEntryJsonHasNoTopFrameModNameWhenThereAreNoFrames()
    {
        var exception = new CapturedError(
            "System.Exception",
            "message",
            "trace",
            [],
            DateTime.UtcNow
        );

        var dto = ErrorsEndpoints.ToListEntryJson(exception);

        Expect.IsTrue(dto.TopFrameModName is null);
    }

    [Test]
    public static void ToFrameJsonShapesTheFramesOwnFieldsAndIncludesItsIndex()
    {
        var frame = new CapturedStackFrame(
            "raw",
            declaringTypeName: "Some.Type",
            methodName: "Method",
            fileName: "Some.cs",
            lineNumber: 42,
            columnNumber: 7,
            ilOffset: 0x10
        )
        {
            ResolvedModName = "SomeMod",
            ResolvedAssemblyShortName = "SomeMod.dll",
        };

        var dto = ErrorsEndpoints.ToFrameJson(frame, 3);

        Expect.AreEqual(3, dto.Index);
        Expect.AreEqual("Some.Type", dto.DeclaringTypeName);
        Expect.AreEqual("Method", dto.MethodName);
        Expect.AreEqual("Some.cs", dto.FileName);
        Expect.AreEqual(42, dto.LineNumber);
        Expect.AreEqual(7, dto.ColumnNumber);
        Expect.AreEqual(0x10, dto.IlOffset);
        Expect.AreEqual("SomeMod", dto.ResolvedModName);
        Expect.AreEqual("SomeMod.dll", dto.ResolvedAssemblyShortName);
        Expect.AreEqual(0, dto.Patches.Count);
    }

    [Test]
    public static void ToFrameJsonNestsPatchesWithTheirOwnIndices()
    {
        var patchMethod = typeof(ErrorsEndpointsJsonTests)
            .GetMethod(nameof(ToFrameJsonNestsPatchesWithTheirOwnIndices))
            .OrThrow();
        var patch = new CapturedPatchFrame("SomeMod", "prefix", patchMethod);
        var frame = new CapturedStackFrame(
            "raw",
            declaringTypeName: null,
            methodName: null,
            fileName: null,
            lineNumber: null
        );
        frame.SetPatches([patch]);

        var dto = ErrorsEndpoints.ToFrameJson(frame, 0);

        Expect.AreEqual(1, dto.Patches.Count);
        Expect.AreEqual(0, dto.Patches[0].Index);
        Expect.AreEqual("SomeMod", dto.Patches[0].OwnerModId);
        Expect.AreEqual("prefix", dto.Patches[0].PatchKind);
    }

    [Test]
    public static void ToFrameJsonIncludesAPatchTargetWhenTheFramesMethodResolvesToALiveMethod()
    {
        var frame = new CapturedStackFrame(
            "raw",
            declaringTypeName: typeof(ErrorsEndpointsJsonTests).FullName,
            methodName: nameof(
                ToFrameJsonIncludesAPatchTargetWhenTheFramesMethodResolvesToALiveMethod
            ),
            fileName: null,
            lineNumber: null
        )
        {
            Assembly = typeof(ErrorsEndpointsJsonTests).Assembly,
        };

        var dto = ErrorsEndpoints.ToFrameJson(frame, 0);

        Expect.IsTrue(dto.PatchTarget is not null);
        if (dto.PatchTarget is null)
        {
            return;
        }
        Expect.AreEqual(
            typeof(ErrorsEndpointsJsonTests).FullName,
            dto.PatchTarget.DeclaringTypeName
        );
        Expect.AreEqual(
            nameof(ToFrameJsonIncludesAPatchTargetWhenTheFramesMethodResolvesToALiveMethod),
            dto.PatchTarget.MethodName
        );
    }

    // Regression coverage for the same CLR-notation problem fb408e1/CSharpTypeFormatter fixed
    // elsewhere: DeclaringTypeName (built from Type.FullName) is unreadable backtick/bracket
    // notation for a generic declaring type, but a resolved frame's DisplayName goes through
    // CSharpTypeFormatter instead and should come out as valid, readable C#.
    [Test]
    public static void ToFrameJsonDisplayNameRendersAGenericDeclaringTypeAsValidCSharp()
    {
        var declaringType = typeof(GenericDisplayNameFixture<string>);
        var frame = new CapturedStackFrame(
            "raw",
            declaringTypeName: declaringType.FullName,
            methodName: nameof(GenericDisplayNameFixture<>.DoTheThing),
            fileName: null,
            lineNumber: null
        )
        {
            Assembly = declaringType.Assembly,
        };

        var dto = ErrorsEndpoints.ToFrameJson(frame, 0);

        Expect.AreEqual(
            "DebugAssistance.Tests.Web.ErrorsEndpointsJsonTests.GenericDisplayNameFixture<string>.DoTheThing",
            dto.DisplayName
        );
    }

    [Test]
    public static void ToFrameJsonHasNoPatchTargetWhenTheFrameHasNoDeclaringTypeOrMethod()
    {
        var frame = new CapturedStackFrame(
            "raw",
            declaringTypeName: null,
            methodName: null,
            fileName: null,
            lineNumber: null
        );

        var dto = ErrorsEndpoints.ToFrameJson(frame, 0);

        Expect.IsTrue(dto.PatchTarget is null);
        Expect.IsTrue(dto.DisplayName is null);
    }

    // Mirrors FrameDecompilerTests' "not currently loaded" case: a frame loaded from a save whose
    // resolved assembly short name no longer matches anything in the AppDomain must not offer a
    // patch target, exactly like it can't be decompiled either.
    [Test]
    public static void ToFrameJsonHasNoPatchTargetWhenTheFramesAssemblyIsNotCurrentlyLoaded()
    {
        var frame = new CapturedStackFrame(
            "raw",
            "Some.Totally.Unknown.Type",
            "Method",
            fileName: null,
            lineNumber: null
        )
        {
            ResolvedAssemblyShortName = "ThisAssemblyDoesNotExistAnywhere",
        };

        var dto = ErrorsEndpoints.ToFrameJson(frame, 0);

        Expect.IsTrue(dto.PatchTarget is null);
    }

    [Test]
    public static void ToPatchJsonShapesThePatchesOwnFieldsAndIncludesItsIndex()
    {
        var patchMethod = typeof(ErrorsEndpointsJsonTests)
            .GetMethod(nameof(ToPatchJsonShapesThePatchesOwnFieldsAndIncludesItsIndex))
            .OrThrow();
        var patch = new CapturedPatchFrame("SomeMod", "postfix", patchMethod);

        var dto = ErrorsEndpoints.ToPatchJson(patch, 2);

        Expect.AreEqual(2, dto.Index);
        Expect.AreEqual("SomeMod", dto.OwnerModId);
        Expect.AreEqual("postfix", dto.PatchKind);
        Expect.AreEqual(typeof(ErrorsEndpointsJsonTests).FullName, dto.DeclaringTypeName);
        Expect.AreEqual(
            nameof(ToPatchJsonShapesThePatchesOwnFieldsAndIncludesItsIndex),
            dto.MethodName
        );
        Expect.AreEqual(
            $"{typeof(ErrorsEndpointsJsonTests).FullName}.{nameof(ToPatchJsonShapesThePatchesOwnFieldsAndIncludesItsIndex)}",
            dto.DisplayName
        );
    }

    // Same generic-declaring-type regression as ToFrameJsonDisplayNameRendersAGenericDeclaringTypeAsValidCSharp,
    // exercised through the patch (CapturedPatchFrame.Method) path instead of the frame-resolution one.
    [Test]
    public static void ToPatchJsonDisplayNameRendersAGenericDeclaringTypeAsValidCSharp()
    {
        var declaringType = typeof(GenericDisplayNameFixture<string>);
        var patchMethod = declaringType
            .GetMethod(nameof(GenericDisplayNameFixture<>.DoTheThing))
            .OrThrow();
        var patch = new CapturedPatchFrame("SomeMod", "prefix", patchMethod);

        var dto = ErrorsEndpoints.ToPatchJson(patch, 0);

        Expect.AreEqual(
            "DebugAssistance.Tests.Web.ErrorsEndpointsJsonTests.GenericDisplayNameFixture<string>.DoTheThing",
            dto.DisplayName
        );
    }
}
