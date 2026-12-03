using DebugAssistance.Capture;
using DebugAssistance.HotPatch;
using DebugAssistance.Mcp;
using DebugAssistance.Web.Dtos;
using DevTools.Testing;

namespace DebugAssistance.Tests.Mcp;

[TestFixture(TestType.MainMenu)]
internal sealed class McpResultsTests
{
#pragma warning disable CA1822 // Mark members as static -- deliberately an instance method
    [MethodImpl(MethodImplOptions.NoInlining)]
    public void InstanceTarget() { }
#pragma warning restore CA1822

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void StaticTarget() { }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void SomePostfix() { }

    private static MethodInfo Method(string name) =>
        AccessTools.Method(typeof(McpResultsTests), name);

    private static OnTheFlyPatch Patch(string path, int generation) =>
        OnTheFlyPatch.Create(
            Method(nameof(StaticTarget)),
            Method(nameof(SomePostfix)),
            Method(nameof(SomePostfix)),
            OnTheFlyPatchType.Postfix,
            path,
            generation
        );

    [Test]
    public static void AssemblyTableGivesEachDistinctNameOneIndexInOrderOfFirstUse()
    {
        var table = new McpResults.AssemblyTable();

        Expect.AreEqual(0, table.IndexOf("B"));
        Expect.AreEqual(1, table.IndexOf("A"));
        Expect.AreEqual(0, table.IndexOf("B"));
        Expect.AreEqual(2, table.FullNames.Count);
        Expect.AreEqual("B", table.FullNames[0]);
        Expect.AreEqual("A", table.FullNames[1]);
    }

    [Test]
    public static void MethodSearchListsEachAssemblyOnceAndKeepsTheMethodOrder()
    {
        var ownAssembly = typeof(McpResultsTests).Assembly;
        var stringMethod = typeof(string).GetMethod(nameof(string.Trim), Type.EmptyTypes).OrThrow();

        var result = McpResults.MethodSearch(
            10,
            [
                new BrowsedMethod(
                    ownAssembly,
                    typeof(McpResultsTests),
                    Method(nameof(StaticTarget))
                ),
                new BrowsedMethod(typeof(string).Assembly, typeof(string), stringMethod),
                new BrowsedMethod(
                    ownAssembly,
                    typeof(McpResultsTests),
                    Method(nameof(InstanceTarget))
                ),
            ]
        );

        Expect.AreEqual(10, result.TotalCount);
        Expect.AreEqual(2, result.Assemblies.Count);
        Expect.AreEqual(ownAssembly.FullName, result.Assemblies[0]);
        Expect.AreEqual(typeof(string).Assembly.FullName, result.Assemblies[1]);
        Expect.AreEqual(3, result.Methods.Count);
        Expect.AreEqual(0, result.Methods[0].Assembly);
        Expect.AreEqual(1, result.Methods[1].Assembly);
        Expect.AreEqual(0, result.Methods[2].Assembly);
        Expect.AreEqual(
            Method(nameof(StaticTarget)).MetadataToken,
            result.Methods[0].MetadataToken
        );
        Expect.AreEqual(typeof(McpResultsTests).FullName, result.Methods[0].DeclaringTypeName);
        Expect.AreEqual("Void StaticTarget()", result.Methods[0].Signature);
    }

    [Test]
    public static void MethodSearchMarksOnlyStaticMethodsAsStatic()
    {
        var assembly = typeof(McpResultsTests).Assembly;

        var result = McpResults.MethodSearch(
            2,
            [
                new BrowsedMethod(assembly, typeof(McpResultsTests), Method(nameof(StaticTarget))),
                new BrowsedMethod(
                    assembly,
                    typeof(McpResultsTests),
                    Method(nameof(InstanceTarget))
                ),
            ]
        );

        Expect.IsTrue(result.Methods[0].IsStatic == true);
        Expect.IsTrue(result.Methods[1].IsStatic is null);
    }

    [Test]
    public static void ActivePatchesGroupsPatchesBySourceAssembly()
    {
        var first = Patch("a.dll", 1);
        var second = Patch("b.dll", 4);
        var third = Patch("a.dll", 2);

        var groups = McpResults.ActivePatches([first, second, third]);

        Expect.AreEqual(2, groups.Count);
        Expect.AreEqual("a.dll", groups[0].SourceAssemblyPath);
        Expect.AreEqual(
            typeof(McpResultsTests).Assembly.GetName().Name,
            groups[0].SourceAssemblyName
        );
        Expect.AreEqual(2, groups[0].Patches.Count);
        Expect.AreEqual(first.Id.ToString(), groups[0].Patches[0].Id);
        Expect.AreEqual(1, groups[0].Patches[0].SourceAssemblyGeneration);
        Expect.AreEqual(third.Id.ToString(), groups[0].Patches[1].Id);
        Expect.AreEqual(2, groups[0].Patches[1].SourceAssemblyGeneration);
        Expect.AreEqual("Postfix", groups[0].Patches[0].PatchType);
        Expect.AreEqual("b.dll", groups[1].SourceAssemblyPath);
        Expect.AreEqual(second.Id.ToString(), groups[1].Patches[0].Id);
    }

    [Test]
    public static void ConveniencePatchesGroupsPatchesByAssemblyAndKeepsTheirMetadataTokens()
    {
        var ownMethod = Method(nameof(SomePostfix));
        var stringMethod = typeof(string).GetMethod(nameof(string.Trim), Type.EmptyTypes).OrThrow();

        var groups = McpResults.ConveniencePatches([
            new ConveniencePatch("One", "First", OnTheFlyPatchType.Postfix, ownMethod),
            new ConveniencePatch("Two", "Second", OnTheFlyPatchType.Prefix, stringMethod),
            new ConveniencePatch("Three", "Third", OnTheFlyPatchType.Finalizer, ownMethod),
        ]);

        Expect.AreEqual(2, groups.Count);
        Expect.AreEqual(typeof(McpResultsTests).Assembly.FullName, groups[0].AssemblyFullName);
        Expect.AreEqual(2, groups[0].Patches.Count);
        Expect.AreEqual("One", groups[0].Patches[0].Name);
        Expect.AreEqual("First", groups[0].Patches[0].Description);
        Expect.AreEqual("Postfix", groups[0].Patches[0].PatchType);
        Expect.AreEqual(ownMethod.MetadataToken, groups[0].Patches[0].MetadataToken);
        Expect.AreEqual("Three", groups[0].Patches[1].Name);
        Expect.AreEqual(typeof(string).Assembly.FullName, groups[1].AssemblyFullName);
        Expect.AreEqual(stringMethod.MetadataToken, groups[1].Patches[0].MetadataToken);
    }

    private static FrameDto Frame(string rawText, BrowsedMethodDto? patchTarget) =>
        new()
        {
            Index = 0,
            RawText = rawText,
            Patches = [],
            PatchTarget = patchTarget,
        };

    private static BrowsedMethodDto Target(string assemblyFullName, int metadataToken) =>
        new()
        {
            AssemblyName = "unused",
            AssemblyFullName = assemblyFullName,
            MetadataToken = metadataToken,
            DeclaringTypeName = "Some.Type",
            Namespace = "Some",
            MethodName = "Method",
            Signature = "Void Method()",
            IsStatic = false,
        };

    [Test]
    public static void FramesReferenceTheirPatchTargetsAssemblyByIndex()
    {
        var table = new McpResults.AssemblyTable();

        var frames = McpResults.Frames(
            [
                Frame("first", Target("A, Version=1.0.0.0", 11)),
                Frame("second", patchTarget: null),
                Frame("third", Target("B, Version=1.0.0.0", 22)),
                Frame("fourth", Target("A, Version=1.0.0.0", 33)),
            ],
            table
        );

        Expect.AreEqual(2, table.FullNames.Count);
        Expect.AreEqual("A, Version=1.0.0.0", table.FullNames[0]);
        Expect.AreEqual("B, Version=1.0.0.0", table.FullNames[1]);
        Expect.AreEqual(0, frames[0].PatchTarget!.Assembly);
        Expect.AreEqual(11, frames[0].PatchTarget!.MetadataToken);
        Expect.IsTrue(frames[1].PatchTarget is null);
        Expect.AreEqual(1, frames[2].PatchTarget!.Assembly);
        Expect.AreEqual(0, frames[3].PatchTarget!.Assembly);
        Expect.AreEqual(33, frames[3].PatchTarget!.MetadataToken);
        Expect.AreEqual("second", frames[1].RawText);
    }

    [Test]
    public static void FramesLeaveOutAnEmptyPatchListAndKeepAFilledOne()
    {
        var patched = Frame("patched", patchTarget: null) with
        {
            Patches =
            [
                new PatchDto
                {
                    Index = 0,
                    OwnerModId = "some.mod",
                    PatchKind = "postfix",
                    DeclaringTypeName = "Some.Type",
                    MethodName = "Postfix",
                    DisplayName = "Some.Type.Postfix",
                },
            ],
        };

        var frames = McpResults.Frames(
            [Frame("plain", patchTarget: null), patched],
            new McpResults.AssemblyTable()
        );

        Expect.IsTrue(frames[0].Patches is null);
        Expect.AreEqual(1, frames[1].Patches!.Count);
        Expect.AreEqual("some.mod", frames[1].Patches![0].OwnerModId);
        Expect.AreEqual("postfix", frames[1].Patches![0].PatchKind);
        Expect.AreEqual("Some.Type.Postfix", frames[1].Patches![0].DisplayName);
    }

    [Test]
    public static void ErrorDetailLeavesOutAssembliesAndInnerCausesWhenThereAreNone()
    {
        var error = new CapturedError(
            "System.Exception",
            "boom",
            "trace",
            [
                new CapturedStackFrame(
                    "raw",
                    declaringTypeName: null,
                    methodName: null,
                    fileName: null,
                    lineNumber: null
                ),
            ],
            new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc)
        );

        var dto = McpResults.ErrorDetail(error);

        Expect.AreEqual(error.Code, dto.Code);
        Expect.AreEqual("System.Exception", dto.ErrorTypeName);
        Expect.AreEqual("boom", dto.Message);
        Expect.AreEqual("trace", dto.RawStackTrace);
        Expect.AreEqual(1, dto.OccurrenceCount);
        Expect.AreEqual(1, dto.Frames.Count);
        Expect.AreEqual("raw", dto.Frames[0].RawText);
        Expect.IsTrue(dto.Assemblies is null);
        Expect.IsTrue(dto.InnerCauses is null);
    }

    [Test]
    public static void ErrorListEntryKeepsTheErrorsFieldsAndTheTopFramesModName()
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
        var error = new CapturedError(
            "System.InvalidOperationException",
            "boom",
            "trace",
            [frame],
            new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc)
        );

        var dto = McpResults.ErrorListEntry(error);

        Expect.AreEqual(error.Code, dto.Code);
        Expect.AreEqual("System.InvalidOperationException", dto.ErrorTypeName);
        Expect.AreEqual("boom", dto.Message);
        Expect.AreEqual(1, dto.OccurrenceCount);
        Expect.AreEqual("SomeMod", dto.TopFrameModName);
    }

    [Test]
    public static void SyncSummaryLeavesOutEmptyListsAndSourceFieldsMatchingTheLoad()
    {
        var loaded = new LoadedAssembly(typeof(McpResultsTests).Assembly, 3);
        var added = Patch("p.dll", 3);
        var removed = Patch("p.dll", 2);
        var elsewhere = Patch("other.dll", 0);

        var summary = McpResults.SyncSummary(
            new SyncResult([], [added, elsewhere], [removed], [], []),
            "p.dll",
            loaded
        );

        Expect.IsTrue(summary.Replaced is null);
        Expect.IsTrue(summary.Failed is null);
        Expect.IsTrue(summary.Skipped is null);
        Expect.AreEqual(2, summary.Added!.Count);
        Expect.AreEqual(added.Id.ToString(), summary.Added[0].Id);
        Expect.AreEqual("Postfix", summary.Added[0].PatchType);
        Expect.IsTrue(summary.Added[0].SourceAssemblyPath is null);
        Expect.IsTrue(summary.Added[0].SourceAssemblyName is null);
        Expect.IsTrue(summary.Added[0].SourceAssemblyGeneration is null);
        Expect.AreEqual("other.dll", summary.Added[1].SourceAssemblyPath);
        Expect.AreEqual(0, summary.Added[1].SourceAssemblyGeneration);
        Expect.AreEqual(1, summary.Removed!.Count);
        Expect.IsTrue(summary.Removed[0].SourceAssemblyPath is null);
        Expect.AreEqual(2, summary.Removed[0].SourceAssemblyGeneration);
    }

    [Test]
    public static void JsonLeavesOutNullFields()
    {
        var text = McpToolResult
            .Json(
                new McpMethodDto
                {
                    Assembly = 0,
                    MetadataToken = 1,
                    DeclaringTypeName = "Some.Type",
                    Signature = "Void Method()",
                }
            )
            .Text;

        Expect.AreEqual(
            "{\"assembly\":0,\"metadataToken\":1,\"declaringTypeName\":\"Some.Type\",\"signature\":\"Void Method()\"}",
            text
        );
    }
}
