using DebugAssistance.HotPatch;
using DevTools.Testing;

namespace DebugAssistance.Tests.HotPatch;

[TestFixture(TestType.MainMenu)]
internal sealed class PatchIdentityTests
{
#pragma warning disable IDE0060 // Remove unused parameter -- only the signatures matter here
    private static class Overloads
    {
        internal static void Method(int value) { }

        internal static void Method(string value) { }

        internal static void Method(ref int value) { }

        internal static void Method(List<string> values) { }
    }
#pragma warning restore IDE0060

    private static MethodInfo Overload(params Type[] parameterTypes) =>
        AccessTools.Method(typeof(Overloads), nameof(Overloads.Method), parameterTypes);

    [Test]
    public static void MethodKeyDistinguishesOverloadsByParameterTypeAndByRef()
    {
        var keys = new[]
        {
            PatchIdentity.MethodKey(Overload(typeof(int))),
            PatchIdentity.MethodKey(Overload(typeof(string))),
            PatchIdentity.MethodKey(Overload(typeof(int).MakeByRefType())),
            PatchIdentity.MethodKey(Overload(typeof(List<string>))),
        };

        Expect.AreEqual(4, keys.Distinct().Count());
    }

    // Type.FullName would embed "Version=..." for the generic argument; the key must not.
    [Test]
    public static void MethodKeyFormatsGenericParameterTypesWithoutAssemblyQualifiedNames()
    {
        var key = PatchIdentity.MethodKey(Overload(typeof(List<string>)));

        Expect.IsFalse(key.Contains("Version=", StringComparison.Ordinal));
        Expect.IsTrue(
            key.Contains("System.Collections.Generic.List<string>", StringComparison.Ordinal)
        );
    }

    [Test]
    public static void FindEquivalentResolvesTheSameOverloadInTheGivenAssembly()
    {
        var method = Overload(typeof(int).MakeByRefType());

        var equivalent = PatchIdentity.FindEquivalent(typeof(Overloads).Assembly, method);

        Expect.IsTrue(equivalent == method);
    }

    [Test]
    public static void FindEquivalentReturnsNullWhenTheAssemblyDoesNotDeclareTheType()
    {
        var equivalent = PatchIdentity.FindEquivalent(
            typeof(object).Assembly,
            Overload(typeof(int))
        );

        Expect.IsTrue(equivalent is null);
    }

    [Test]
    public static void IdentitiesAreEqualForTheSameTargetPatchMethodAndPatchType()
    {
        var target = Overload(typeof(int));
        var patchMethod = Overload(typeof(string));

        var first = PatchIdentity.Of(target, patchMethod, OnTheFlyPatchType.Prefix);
        var second = PatchIdentity.Of(target, patchMethod, OnTheFlyPatchType.Prefix);
        var otherType = PatchIdentity.Of(target, patchMethod, OnTheFlyPatchType.Postfix);

        Expect.IsTrue(first == second);
        Expect.IsFalse(first == otherType);
    }
}
