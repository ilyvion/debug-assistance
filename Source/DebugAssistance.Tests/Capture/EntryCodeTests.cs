using DebugAssistance.Capture;
using DevTools.Testing;

namespace DebugAssistance.Tests.Capture;

[TestFixture(TestType.MainMenu)]
internal sealed class EntryCodeTests
{
    [Test]
    public static void GeneratedCodesHaveTheFixedLengthAndOnlyUseTheAlphabet()
    {
        for (var i = 0; i < 100; i++)
        {
            var code = EntryCode.Generate();

            Expect.AreEqual(EntryCode.Length, code.Length);
            Expect.IsTrue(code.All(c => EntryCode.Alphabet.Contains(c, StringComparison.Ordinal)));
        }
    }

    [Test]
    public static void MatchesIgnoresCaseAndSurroundingWhitespace() =>
        Expect.IsTrue(EntryCode.Matches("K7Q2XM", " k7q2xm\n"));

    [Test]
    public static void MatchesRejectsADifferentCode() =>
        Expect.IsFalse(EntryCode.Matches("K7Q2XM", "K7Q2XN"));
}
