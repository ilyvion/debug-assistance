using DebugAssistance.Capture;
using RimTestRedux;

namespace DebugAssistance.Tests.Capture;

[TestSuite]
internal static class EntryCodeTests
{
    [Test]
    public static void GeneratedCodesHaveTheFixedLengthAndOnlyUseTheAlphabet()
    {
        for (var i = 0; i < 100; i++)
        {
            var code = EntryCode.Generate();

            Assert.That(code.Length).Is.EqualTo(EntryCode.Length);
            Assert
                .That(code.All(c => EntryCode.Alphabet.Contains(c, StringComparison.Ordinal)))
                .Is.True();
        }
    }

    [Test]
    public static void MatchesIgnoresCaseAndSurroundingWhitespace() =>
        Assert.That(EntryCode.Matches("K7Q2XM", " k7q2xm\n")).Is.True();

    [Test]
    public static void MatchesRejectsADifferentCode() =>
        Assert.That(EntryCode.Matches("K7Q2XM", "K7Q2XN")).Is.False();
}
