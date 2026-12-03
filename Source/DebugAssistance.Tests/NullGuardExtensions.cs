namespace DebugAssistance.Tests;

internal static class NullGuardExtensions
{
    // Fails the test with the expression that was null. Stands in for `!`, which net481's
    // unannotated framework APIs report as unnecessary and net10's annotated ones require.
    public static T OrThrow<T>(
        this T? value,
        [CallerArgumentExpression(nameof(value))] string? expression = null
    )
        where T : class => value ?? throw new InvalidOperationException($"{expression} is null");
}
