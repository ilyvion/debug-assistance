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

    // Unbounded recursion would overflow the stack and kill the game, so the Log hook below throws
    // once it has been called this often.
    private const int LogCallLimit = 20;

    private static int logCalls;
    private static Action? onLogCall;

    private static void LogHook()
    {
        if (++logCalls > LogCallLimit)
        {
            throw new InvalidOperationException("The logging patch called itself");
        }
        onLogCall?.Invoke();
    }

    // Counts the calls to a Verse.Log method, and runs callback during each of them.
    private static void WithLogHook(string logMethodName, Action? callback, Action action)
    {
        var harmony = new Harmony("test.debugassistance.conveniencepatchestests.loghook");
        var target = AccessTools.Method(typeof(Log), logMethodName, [typeof(string)]);
        var hook = AccessTools.Method(typeof(ConveniencePatchesTests), nameof(LogHook));
        _ = harmony.Patch(
            target,
            prefix: new HarmonyMethod(hook) { priority = HarmonyLib.Priority.First }
        );
        try
        {
            logCalls = 0;
            onLogCall = callback;
            action();
        }
        finally
        {
            onLogCall = null;
            harmony.Unpatch(target, hook);
        }
    }

    private static void ExpectLogsOncePerCall(
        string patchName,
        OnTheFlyPatchType patchType,
        string targetName,
        string logMethodName,
        Action callTarget
    ) =>
        WithPatch(
            patchName,
            patchType,
            targetName,
            () =>
                WithLogHook(
                    logMethodName,
                    callTarget,
                    () =>
                    {
                        callTarget();
                        Expect.AreEqual(1, logCalls);

                        // The patch must log again once the first call is done.
                        callTarget();
                        Expect.AreEqual(2, logCalls);
                    }
                )
        );

    [Test]
    public static void PrintArgumentsDoesNotRecurseWhenLoggingCallsTheTarget() =>
        ExpectLogsOncePerCall(
            "PrintArguments",
            OnTheFlyPatchType.Prefix,
            nameof(ArgumentsTarget),
            nameof(Log.Message),
            () => ArgumentsTarget(null, null, 0)
        );

    [Test]
    public static void LogMethodCallDoesNotRecurseWhenLoggingCallsTheTarget() =>
        ExpectLogsOncePerCall(
            "LogMethodCall",
            OnTheFlyPatchType.Prefix,
            nameof(ArgumentsTarget),
            nameof(Log.Message),
            () => ArgumentsTarget(null, null, 0)
        );

    [Test]
    public static void LogCallWithStackTraceDoesNotRecurseWhenLoggingCallsTheTarget() =>
        ExpectLogsOncePerCall(
            "LogCallWithStackTrace",
            OnTheFlyPatchType.Prefix,
            nameof(ArgumentsTarget),
            nameof(Log.Message),
            () => ArgumentsTarget(null, null, 0)
        );

    [Test]
    public static void PrintReturnValueDoesNotRecurseWhenLoggingCallsTheTarget() =>
        ExpectLogsOncePerCall(
            "PrintReturnValue",
            OnTheFlyPatchType.Postfix,
            nameof(ReturnValueTarget),
            nameof(Log.Message),
            () => _ = ReturnValueTarget("result")
        );

    // The nested call's exception is swallowed without being logged; if it escaped, it would be
    // reported as a logging failure, whose warning fails this test.
    [Test]
    [ErrorsAllowed("ThrowingTarget threw: ")]
    public static void CatchAndLogExceptionDoesNotRecurseWhenLoggingCallsTheTarget() =>
        ExpectLogsOncePerCall(
            "CatchAndLogException",
            OnTheFlyPatchType.Finalizer,
            nameof(ThrowingTarget),
            nameof(Log.Error),
            () => ThrowingTarget(new InvalidOperationException("test failure"))
        );

    [Test]
    public static void LoggingPrefixesCanBeAppliedToLogMessageItself()
    {
        foreach (var name in new[] { "PrintArguments", "LogMethodCall", "LogCallWithStackTrace" })
        {
            var manager = new HotPatchManager("test.debugassistance.conveniencepatchestests");
            var (patch, error) = manager.Apply(
                AccessTools.Method(typeof(Log), nameof(Log.Message), [typeof(string)]),
                BuiltIn(name),
                OnTheFlyPatchType.Prefix,
                "fixture.dll",
                1
            );
            Expect.IsTrue(error is null, error);
            if (patch is null)
            {
                return;
            }

            try
            {
                WithLogHook(
                    nameof(Log.Message),
                    null,
                    () =>
                    {
                        Log.Message($"original message for {name}");

                        // The call above and the one the patch makes to log it.
                        Expect.AreEqual(2, logCalls);
                    }
                );
            }
            finally
            {
                _ = manager.Remove(patch);
            }

            ExpectLogged($"original message for {name}");
            ExpectLogged($"[DebugAssistance({name})]");
        }
    }
}
