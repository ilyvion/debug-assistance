using System.Security.Cryptography;

namespace DebugAssistance.Capture;

// Short random identifiers for captured errors and probe hits, meant to be read off the web UI and
// typed or said to an AI agent ("the error with code K7Q2XM"). The alphabet leaves out I, O, 0 and
// 1 so a code can't be misread.
internal static class EntryCode
{
    internal const int Length = 6;
    internal const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    private static readonly RandomNumberGenerator Rng = RandomNumberGenerator.Create();

    internal static string Generate()
    {
        var bytes = new byte[Length];
        lock (Rng)
        {
            Rng.GetBytes(bytes);
        }

        var chars = new char[Length];
        for (var i = 0; i < Length; i++)
        {
            chars[i] = Alphabet[bytes[i] % Alphabet.Length];
        }
        return new string(chars);
    }

    internal static bool Matches(string code, string candidate) =>
        string.Equals(code, candidate.Trim(), StringComparison.OrdinalIgnoreCase);
}
