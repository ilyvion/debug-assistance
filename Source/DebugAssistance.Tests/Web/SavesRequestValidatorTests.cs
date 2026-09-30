using DebugAssistance.Web;
using DevTools.Testing;

namespace DebugAssistance.Tests.Web;

[TestFixture(TestType.MainMenu)]
internal sealed class SavesRequestValidatorTests
{
    [Test]
    public static void IsValidFileNameRejectsNull() =>
        Expect.IsFalse(SavesRequestValidator.IsValidFileName(null));

    [Test]
    public static void IsValidFileNameRejectsPathSeparators() =>
        Expect.IsFalse(SavesRequestValidator.IsValidFileName("in/valid"));

    [Test]
    public static void IsValidFileNameAcceptsAnOrdinaryName() =>
        Expect.IsTrue(SavesRequestValidator.IsValidFileName("MyCapturedErrors"));

    [Test]
    public static void ConflictsWithExistingSaveIsFalseWhenOverwriteIsRequested() =>
        Expect.IsFalse(
            SavesRequestValidator.ConflictsWithExistingSave(
                overwrite: true,
                existingFileExists: true
            )
        );

    [Test]
    public static void ConflictsWithExistingSaveIsFalseWhenNoFileExistsYet() =>
        Expect.IsFalse(
            SavesRequestValidator.ConflictsWithExistingSave(
                overwrite: false,
                existingFileExists: false
            )
        );

    [Test]
    public static void ConflictsWithExistingSaveIsTrueWhenNotOverwritingAndTheFileAlreadyExists() =>
        Expect.IsTrue(
            SavesRequestValidator.ConflictsWithExistingSave(
                overwrite: false,
                existingFileExists: true
            )
        );

    [Test]
    public static void IsValidLoadModeAcceptsMergeAndReplace()
    {
        Expect.IsTrue(SavesRequestValidator.IsValidLoadMode("merge"));
        Expect.IsTrue(SavesRequestValidator.IsValidLoadMode("replace"));
    }

    [Test]
    public static void IsValidLoadModeRejectsAnythingElse()
    {
        Expect.IsFalse(SavesRequestValidator.IsValidLoadMode(null));
        Expect.IsFalse(SavesRequestValidator.IsValidLoadMode(""));
        Expect.IsFalse(SavesRequestValidator.IsValidLoadMode("Merge"));
        Expect.IsFalse(SavesRequestValidator.IsValidLoadMode("append"));
    }
}
