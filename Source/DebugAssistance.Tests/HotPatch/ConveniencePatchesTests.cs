using DebugAssistance.HotPatch;
using DevTools.Testing;

namespace DebugAssistance.Tests.HotPatch;

[TestFixture(TestType.MainMenu)]
internal sealed class ConveniencePatchesTests
{
#pragma warning disable CA1065 // Do not raise exceptions in unexpected locations -- the case under test
    private sealed class ThrowingToString
    {
        public override string ToString() => throw new InvalidOperationException("test failure");
    }

#pragma warning disable CA1032, CA1064 // Exception constructors and visibility -- only thrown by these tests
    private sealed class ThrowingToStringException : Exception
    {
        public override string ToString() => throw new InvalidOperationException("test failure");
    }
#pragma warning restore CA1032, CA1064
#pragma warning restore CA1065

    private static int argumentsTargetCalls;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ArgumentsTarget(object? first, object? second, int third)
    {
        _ = first;
        _ = second;
        _ = third;
        argumentsTargetCalls++;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static object? ReturnValueTarget(object? value) => value;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ThrowingTarget(Exception exception) => throw exception;

    private static MethodInfo BuiltIn(string name) =>
        ConveniencePatchScanner
            .Scan([typeof(ConveniencePatchType).Assembly])
            .Single(patch => patch.PatchMethod.Name == name)
            .PatchMethod;

    private static void WithPatch(
        string patchName,
        OnTheFlyPatchType patchType,
        string targetName,
        Action action
    )
    {
        var manager = new HotPatchManager("test.debugassistance.conveniencepatchestests");
        var (patch, error) = manager.Apply(
            AccessTools.Method(typeof(ConveniencePatchesTests), targetName),
            BuiltIn(patchName),
            patchType,
            "fixture.dll",
            1
        );
        Expect.IsTrue(error is null);

        try
        {
            action();
        }
        finally
        {
            _ = manager.Remove(patch!);
        }
    }

    private static void ExpectLogged(string text) =>
        Expect.IsTrue(
            Log.Messages.Any(message => message.text.Contains(text, StringComparison.Ordinal)),
            $"Expected a log message containing: {text}"
        );

    [Test]
    public static void PrintArgumentsLogsEveryArgument() =>
        WithPatch(
            "PrintArguments",
            OnTheFlyPatchType.Prefix,
            nameof(ArgumentsTarget),
            () =>
            {
                ArgumentsTarget("one", null, 3);

                ExpectLogged("ArgumentsTarget called with: one, null, 3");
            }
        );

    [Test]
    public static void PrintReturnValueLogsTheReturnValue() =>
        WithPatch(
            "PrintReturnValue",
            OnTheFlyPatchType.Postfix,
            nameof(ReturnValueTarget),
            () =>
            {
                _ = ReturnValueTarget("result");

                ExpectLogged("ReturnValueTarget returned: result");
            }
        );

    [Test]
    public static void PrintArgumentsDoesNotBreakTheTargetWhenAnArgumentsToStringThrows() =>
        WithPatch(
            "PrintArguments",
            OnTheFlyPatchType.Prefix,
            nameof(ArgumentsTarget),
            () =>
            {
                argumentsTargetCalls = 0;

                ArgumentsTarget("before", new ThrowingToString(), 7);

                Expect.AreEqual(1, argumentsTargetCalls);
                ExpectLogged(
                    "ArgumentsTarget called with: before, <ThrowingToString.ToString() threw InvalidOperationException>, 7"
                );
            }
        );

    [Test]
    public static void PrintReturnValueDoesNotBreakTheTargetWhenTheResultsToStringThrows() =>
        WithPatch(
            "PrintReturnValue",
            OnTheFlyPatchType.Postfix,
            nameof(ReturnValueTarget),
            () =>
            {
                var value = new ThrowingToString();

                // Expect.ReferencesAreEqual calls ToString() on its arguments even when it passes.
                Expect.IsTrue(ReferenceEquals(value, ReturnValueTarget(value)));
                ExpectLogged(
                    "ReturnValueTarget returned: <ThrowingToString.ToString() threw InvalidOperationException>"
                );
            }
        );

    [Test]
    [ErrorsAllowed("ThrowingTarget threw: ")]
    public static void CatchAndLogExceptionSwallowsAnExceptionWhoseToStringThrows() =>
        WithPatch(
            "CatchAndLogException",
            OnTheFlyPatchType.Finalizer,
            nameof(ThrowingTarget),
            () =>
            {
                // DevTools calls ToString() on an exception that escapes a test, so letting this
                // one out would kill the test runner and leave the game running.
                try
                {
                    ThrowingTarget(new ThrowingToStringException());
                }
                catch (Exception ex)
                {
                    Test.Fail($"{ex.GetType().Name} escaped the patched method");
                    return;
                }

                ExpectLogged(
                    "ThrowingTarget threw: <ThrowingToStringException.ToString() threw InvalidOperationException>"
                );
            }
        );

    // A null __originalMethod makes describing the target throw, standing in for any failure
    // outside the formatting of a single value.
    [Test]
    [WarningsAllowed(@"\[DebugAssistance\(\w+\)\] Logging failed: ")]
    public static void NoLoggingPatchThrowsWhenBuildingItsMessageFails()
    {
        object?[] noMethod = [null];

        _ = BuiltIn("CatchAndLogException").Invoke(null, [null, new InvalidOperationException()]);
        _ = BuiltIn("PrintArguments").Invoke(null, [null, Array.Empty<object>()]);
        _ = BuiltIn("PrintReturnValue").Invoke(null, [null, "result"]);
        _ = BuiltIn("LogMethodCall").Invoke(null, noMethod);
        _ = BuiltIn("LogCallWithStackTrace").Invoke(null, noMethod);
    }
}
