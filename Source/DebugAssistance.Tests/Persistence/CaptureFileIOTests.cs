using DebugAssistance.Persistence;
using DevTools.Testing;

namespace DebugAssistance.Tests.Persistence;

// Covers only the pure, no-I/O logic in CaptureFileIO — actual Save/Load against a real file,
// GetSavedFilesList, and the mod-mismatch confirmation dialog are UI/game-API bound and not
// unit-testable. The IExposable round trip that Save/Load rely on
// internally (Scribe_Collections.Look(..., LookMode.Deep)) is covered separately, against an
// in-memory stream, by CapturedErrorExposeDataTests.
[TestFixture(TestType.MainMenu)]
internal sealed class CaptureFileIOTests
{
    [Test]
    public static void IsValidFileNameAcceptsAnOrdinaryName() =>
        Expect.IsTrue(CaptureFileIO.IsValidFileName("MyCapturedErrors"));

    [Test]
    public static void IsValidFileNameRejectsPathSeparators() =>
        Expect.IsFalse(CaptureFileIO.IsValidFileName("in/valid"));

    [Test]
    public static void SaveRejectsAnInvalidFileNameBeforeTouchingScribeOrDisk() =>
        Expect.Throws<Exception>(() => CaptureFileIO.Save([], "in/valid"));
}
