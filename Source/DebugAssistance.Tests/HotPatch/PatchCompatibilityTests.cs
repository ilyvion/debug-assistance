using System.Reflection.Emit;
using DebugAssistance.HotPatch;
using DevTools.Testing;

namespace DebugAssistance.Tests.HotPatch;

[TestFixture(TestType.MainMenu)]
internal sealed class PatchCompatibilityTests
{
    private sealed class TargetFixture
    {
        public static string SomeField = "value";

        public static bool StaticTarget(int index, ref bool flag) => flag && index == 0;

        public static void VoidTarget() { }

#pragma warning disable CA1822 // Mark members as static -- deliberately an instance method
        public bool InstanceTarget(string label) => label.Length == 0;
#pragma warning restore CA1822
    }

    // Every member here stands in for a candidate patch method resolved by name via Candidate()
    // below -- none is ever actually invoked, only reflected over, so their parameters are
    // deliberately unread.
#pragma warning disable IDE0060 // Remove unused parameter
    private sealed class PatchFixtureMethods
    {
        public static void VoidPrefix() { }

        public static bool BoolPrefix() => true;

        public static int IntPrefix() => 0;

        public static void VoidPostfix() { }

        public static bool MatchingReturnPostfix() => true;

        public static string MismatchedReturnPostfix() => "";

        public static void ResultRefPrefix(ref bool __result) { }

        public static void InstanceParamPrefix(TargetFixture __instance) { }

        public static void FieldAccessPrefix(ref string ___SomeField) { }

        public static void UnknownFieldAccessPrefix(ref string ___NoSuchField) { }

        public static void NamedParamPrefix(int index) { }

        public static void PositionalParamPrefix(int __0) { }

        public static void UnknownNamedParamPrefix(int notAParam) { }

        public static void StateParamPrefix(ref object __state) { }

        public static void ExceptionParamFinalizer(Exception __exception) { }

        public static Exception ExceptionReturnFinalizer() => null!;

        public static int InvalidFinalizerReturn() => 0;

        public static IEnumerable<CodeInstruction> ValidTranspiler(
            IEnumerable<CodeInstruction> instructions
        ) => instructions;

        public static IEnumerable<CodeInstruction> ValidTranspilerWithExtras(
            IEnumerable<CodeInstruction> instructions,
            ILGenerator il,
            MethodBase original
        ) => instructions;

        public static void InvalidTranspilerReturnType(
            IEnumerable<CodeInstruction> instructions
        ) { }

        public static IEnumerable<CodeInstruction> InvalidTranspilerParam(
            IEnumerable<CodeInstruction> instructions,
            int extra
        ) => instructions;

        public static bool ExactMatchReplacement(int index, ref bool flag) => flag && index == 0;

        public static bool MismatchedParamReplacement(string index, ref bool flag) =>
            flag && index == null;

        public static void MismatchedReturnReplacement(int index, ref bool flag) { }

#pragma warning disable CA1822 // Mark members as static -- deliberately an instance method
        public bool NotStatic() => true;

        public bool InstanceReplacement(string label) => label.Length == 0;
#pragma warning restore CA1822
    }
#pragma warning restore IDE0060

    private static MethodInfo Target(string name) =>
        typeof(TargetFixture).GetMethod(name).OrThrow();

    private static MethodInfo Candidate(string name) =>
        typeof(PatchFixtureMethods).GetMethod(name).OrThrow();

    [Test]
    public static void RejectsANonStaticCandidateRegardlessOfPatchType() =>
        Expect.IsFalse(
            PatchCompatibility.IsCompatible(
                Target(nameof(TargetFixture.StaticTarget)),
                Candidate(nameof(PatchFixtureMethods.NotStatic)),
                OnTheFlyPatchType.Prefix
            )
        );

    [Test]
    public static void PrefixAcceptsVoidAndBoolReturnTypes()
    {
        var target = Target(nameof(TargetFixture.StaticTarget));

        Expect.IsTrue(
            PatchCompatibility.IsCompatible(
                target,
                Candidate(nameof(PatchFixtureMethods.VoidPrefix)),
                OnTheFlyPatchType.Prefix
            )
        );
        Expect.IsTrue(
            PatchCompatibility.IsCompatible(
                target,
                Candidate(nameof(PatchFixtureMethods.BoolPrefix)),
                OnTheFlyPatchType.Prefix
            )
        );
    }

    [Test]
    public static void PrefixRejectsANonBoolNonVoidReturnType() =>
        Expect.IsFalse(
            PatchCompatibility.IsCompatible(
                Target(nameof(TargetFixture.StaticTarget)),
                Candidate(nameof(PatchFixtureMethods.IntPrefix)),
                OnTheFlyPatchType.Prefix
            )
        );

    [Test]
    public static void PostfixAcceptsVoidOrAReturnTypeMatchingTheTargets()
    {
        var target = Target(nameof(TargetFixture.StaticTarget));

        Expect.IsTrue(
            PatchCompatibility.IsCompatible(
                target,
                Candidate(nameof(PatchFixtureMethods.VoidPostfix)),
                OnTheFlyPatchType.Postfix
            )
        );
        Expect.IsTrue(
            PatchCompatibility.IsCompatible(
                target,
                Candidate(nameof(PatchFixtureMethods.MatchingReturnPostfix)),
                OnTheFlyPatchType.Postfix
            )
        );
    }

    [Test]
    public static void PostfixRejectsAReturnTypeThatDoesNotMatchTheTargets() =>
        Expect.IsFalse(
            PatchCompatibility.IsCompatible(
                Target(nameof(TargetFixture.StaticTarget)),
                Candidate(nameof(PatchFixtureMethods.MismatchedReturnPostfix)),
                OnTheFlyPatchType.Postfix
            )
        );

    [Test]
    public static void PostfixRejectsANonVoidReturnTypeWhenTheTargetItselfReturnsVoid() =>
        Expect.IsFalse(
            PatchCompatibility.IsCompatible(
                Target(nameof(TargetFixture.VoidTarget)),
                Candidate(nameof(PatchFixtureMethods.MatchingReturnPostfix)),
                OnTheFlyPatchType.Postfix
            )
        );

    [Test]
    public static void ResultParameterIsAcceptedOnlyWhenTheTargetReturnsANonVoidType()
    {
        Expect.IsTrue(
            PatchCompatibility.IsCompatible(
                Target(nameof(TargetFixture.StaticTarget)),
                Candidate(nameof(PatchFixtureMethods.ResultRefPrefix)),
                OnTheFlyPatchType.Prefix
            )
        );
        Expect.IsFalse(
            PatchCompatibility.IsCompatible(
                Target(nameof(TargetFixture.VoidTarget)),
                Candidate(nameof(PatchFixtureMethods.ResultRefPrefix)),
                OnTheFlyPatchType.Prefix
            )
        );
    }

    [Test]
    public static void InstanceParameterIsAcceptedOnlyAgainstAnInstanceTarget()
    {
        Expect.IsTrue(
            PatchCompatibility.IsCompatible(
                Target(nameof(TargetFixture.InstanceTarget)),
                Candidate(nameof(PatchFixtureMethods.InstanceParamPrefix)),
                OnTheFlyPatchType.Prefix
            )
        );
        Expect.IsFalse(
            PatchCompatibility.IsCompatible(
                Target(nameof(TargetFixture.StaticTarget)),
                Candidate(nameof(PatchFixtureMethods.InstanceParamPrefix)),
                OnTheFlyPatchType.Prefix
            )
        );
    }

    [Test]
    public static void FieldAccessParameterIsAcceptedWhenTheNamedFieldExistsOnTheTargetsDeclaringType() =>
        Expect.IsTrue(
            PatchCompatibility.IsCompatible(
                Target(nameof(TargetFixture.StaticTarget)),
                Candidate(nameof(PatchFixtureMethods.FieldAccessPrefix)),
                OnTheFlyPatchType.Prefix
            )
        );

    [Test]
    public static void FieldAccessParameterIsRejectedWhenNoSuchFieldExists() =>
        Expect.IsFalse(
            PatchCompatibility.IsCompatible(
                Target(nameof(TargetFixture.StaticTarget)),
                Candidate(nameof(PatchFixtureMethods.UnknownFieldAccessPrefix)),
                OnTheFlyPatchType.Prefix
            )
        );

    [Test]
    public static void ParameterNamedAfterAnOriginalParameterIsAccepted() =>
        Expect.IsTrue(
            PatchCompatibility.IsCompatible(
                Target(nameof(TargetFixture.StaticTarget)),
                Candidate(nameof(PatchFixtureMethods.NamedParamPrefix)),
                OnTheFlyPatchType.Prefix
            )
        );

    [Test]
    public static void ParameterNamedByPositionalIndexIsAccepted() =>
        Expect.IsTrue(
            PatchCompatibility.IsCompatible(
                Target(nameof(TargetFixture.StaticTarget)),
                Candidate(nameof(PatchFixtureMethods.PositionalParamPrefix)),
                OnTheFlyPatchType.Prefix
            )
        );

    [Test]
    public static void ParameterMatchingNoOriginalParameterIsRejected() =>
        Expect.IsFalse(
            PatchCompatibility.IsCompatible(
                Target(nameof(TargetFixture.StaticTarget)),
                Candidate(nameof(PatchFixtureMethods.UnknownNamedParamPrefix)),
                OnTheFlyPatchType.Prefix
            )
        );

    [Test]
    public static void StateParameterIsAlwaysAccepted() =>
        Expect.IsTrue(
            PatchCompatibility.IsCompatible(
                Target(nameof(TargetFixture.VoidTarget)),
                Candidate(nameof(PatchFixtureMethods.StateParamPrefix)),
                OnTheFlyPatchType.Prefix
            )
        );

    [Test]
    public static void FinalizerAcceptsAnExceptionParameterAndAnExceptionOrVoidReturnType()
    {
        var target = Target(nameof(TargetFixture.StaticTarget));

        Expect.IsTrue(
            PatchCompatibility.IsCompatible(
                target,
                Candidate(nameof(PatchFixtureMethods.ExceptionParamFinalizer)),
                OnTheFlyPatchType.Finalizer
            )
        );
        Expect.IsTrue(
            PatchCompatibility.IsCompatible(
                target,
                Candidate(nameof(PatchFixtureMethods.ExceptionReturnFinalizer)),
                OnTheFlyPatchType.Finalizer
            )
        );
    }

    [Test]
    public static void FinalizerRejectsAReturnTypeThatIsNeitherVoidNorAnException() =>
        Expect.IsFalse(
            PatchCompatibility.IsCompatible(
                Target(nameof(TargetFixture.StaticTarget)),
                Candidate(nameof(PatchFixtureMethods.InvalidFinalizerReturn)),
                OnTheFlyPatchType.Finalizer
            )
        );

    [Test]
    public static void TranspilerAcceptsTheStandardCodeInstructionShapeWithOptionalExtras()
    {
        var target = Target(nameof(TargetFixture.StaticTarget));

        Expect.IsTrue(
            PatchCompatibility.IsCompatible(
                target,
                Candidate(nameof(PatchFixtureMethods.ValidTranspiler)),
                OnTheFlyPatchType.Transpiler
            )
        );
        Expect.IsTrue(
            PatchCompatibility.IsCompatible(
                target,
                Candidate(nameof(PatchFixtureMethods.ValidTranspilerWithExtras)),
                OnTheFlyPatchType.Transpiler
            )
        );
    }

    [Test]
    public static void TranspilerRejectsAWrongReturnTypeOrAnUnexpectedParameterType()
    {
        var target = Target(nameof(TargetFixture.StaticTarget));

        Expect.IsFalse(
            PatchCompatibility.IsCompatible(
                target,
                Candidate(nameof(PatchFixtureMethods.InvalidTranspilerReturnType)),
                OnTheFlyPatchType.Transpiler
            )
        );
        Expect.IsFalse(
            PatchCompatibility.IsCompatible(
                target,
                Candidate(nameof(PatchFixtureMethods.InvalidTranspilerParam)),
                OnTheFlyPatchType.Transpiler
            )
        );
    }

    [Test]
    public static void ReplaceAcceptsAnExactParameterAndReturnTypeMatch() =>
        Expect.IsTrue(
            PatchCompatibility.IsCompatible(
                Target(nameof(TargetFixture.StaticTarget)),
                Candidate(nameof(PatchFixtureMethods.ExactMatchReplacement)),
                OnTheFlyPatchType.Replace
            )
        );

    [Test]
    public static void ReplaceRejectsAMismatchedParameterType() =>
        Expect.IsFalse(
            PatchCompatibility.IsCompatible(
                Target(nameof(TargetFixture.StaticTarget)),
                Candidate(nameof(PatchFixtureMethods.MismatchedParamReplacement)),
                OnTheFlyPatchType.Replace
            )
        );

    [Test]
    public static void ReplaceRejectsAMismatchedReturnType() =>
        Expect.IsFalse(
            PatchCompatibility.IsCompatible(
                Target(nameof(TargetFixture.StaticTarget)),
                Candidate(nameof(PatchFixtureMethods.MismatchedReturnReplacement)),
                OnTheFlyPatchType.Replace
            )
        );

    [Test]
    public static void ReplaceRejectsMismatchedStaticness() =>
        Expect.IsFalse(
            PatchCompatibility.IsCompatible(
                Target(nameof(TargetFixture.StaticTarget)),
                Candidate(nameof(PatchFixtureMethods.NotStatic)),
                OnTheFlyPatchType.Replace
            )
        );

    [Test]
    public static void ReplaceAcceptsAnInstanceReplacementForAnInstanceTarget() =>
        Expect.IsTrue(
            PatchCompatibility.IsCompatible(
                Target(nameof(TargetFixture.InstanceTarget)),
                Candidate(nameof(PatchFixtureMethods.InstanceReplacement)),
                OnTheFlyPatchType.Replace
            )
        );
}
