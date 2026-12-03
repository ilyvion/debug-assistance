using System.Diagnostics;
using DebugAssistance.Web;
using DevTools.Testing;

namespace DebugAssistance.Tests.Web;

[TestFixture(TestType.MainMenu)]
internal sealed class FileBrowserServiceTests
{
    private static string CreateFixtureTree()
    {
        var root = Path.Combine(
            Path.GetTempPath(),
            "DebugAssistanceTests",
            $"FileBrowser_{Guid.NewGuid():N}"
        );
        _ = Directory.CreateDirectory(Path.Combine(root, "Zeta"));
        _ = Directory.CreateDirectory(Path.Combine(root, "Alpha"));
        File.WriteAllText(Path.Combine(root, "b.txt"), "b");
        File.WriteAllText(Path.Combine(root, "a.dll"), "a");
        return root;
    }

    [Test]
    public static void ListWithNoPathReturnsPlatformRoots()
    {
        var result = FileBrowserService.List(null, FileBrowserMode.Files, null);

        Expect.IsTrue(result.CurrentPath is null);
        Expect.IsTrue(result.ParentPath is null);
        // This test suite only ever runs on this project's Linux dev/CI machine, which has
        // exactly one root, "/" — see FileBrowserService.PlatformRoots.
        Expect.AreEqual(1, result.Entries.Count);
        Expect.AreEqual("/", result.Entries[0].Path);
        Expect.IsTrue(result.Entries[0].IsDirectory);
    }

    [Test]
    public static void ListOrdersDirectoriesBeforeFilesEachAlphabetically()
    {
        var root = CreateFixtureTree();

        var result = FileBrowserService.List(root, FileBrowserMode.Files, null);

        Expect.AreEqual(4, result.Entries.Count);
        Expect.AreEqual("Alpha", result.Entries[0].Name);
        Expect.IsTrue(result.Entries[0].IsDirectory);
        Expect.AreEqual("Zeta", result.Entries[1].Name);
        Expect.IsTrue(result.Entries[1].IsDirectory);
        Expect.AreEqual("a.dll", result.Entries[2].Name);
        Expect.IsFalse(result.Entries[2].IsDirectory);
        Expect.AreEqual("b.txt", result.Entries[3].Name);
        Expect.IsFalse(result.Entries[3].IsDirectory);
    }

    [Test]
    public static void ListInDirectoriesModeOmitsFilesEntirely()
    {
        var root = CreateFixtureTree();

        var result = FileBrowserService.List(root, FileBrowserMode.Directories, null);

        Expect.AreEqual(2, result.Entries.Count);
        Expect.IsTrue(result.Entries.All(entry => entry.IsDirectory));
    }

    [Test]
    public static void ListFiltersFilesByExtensionButKeepsEveryDirectory()
    {
        var root = CreateFixtureTree();

        var result = FileBrowserService.List(root, FileBrowserMode.Files, ".dll");

        Expect.AreEqual(3, result.Entries.Count);
        Expect.AreEqual(
            1,
            result.Entries.Count(entry => !entry.IsDirectory && entry.Name == "a.dll")
        );
        Expect.IsFalse(result.Entries.Any(entry => entry.Name == "b.txt"));
    }

    [Test]
    public static void ListReportsSizeAndLastWriteTimeForFilesButNotDirectories()
    {
        var root = CreateFixtureTree();

        var result = FileBrowserService.List(root, FileBrowserMode.Files, null);

        var file = result.Entries.First(entry => entry.Name == "a.dll");
        Expect.GreaterThan(file.Size!.Value, 0L);
        Expect.IsFalse(string.IsNullOrEmpty(file.LastWriteTime));

        var dir = result.Entries.First(entry => entry.Name == "Alpha");
        Expect.IsTrue(dir.Size is null);
        Expect.IsTrue(dir.LastWriteTime is null);
    }

    [Test]
    public static void ListSetsParentPathToTheContainingDirectory()
    {
        var root = CreateFixtureTree();

        var result = FileBrowserService.List(root, FileBrowserMode.Files, null);

        Expect.AreEqual(Directory.GetParent(root)?.FullName, result.ParentPath);
    }

    // Simulates browsing into a directory this mod's process lacks permission to read — a
    // permission-denied entry (or one that vanished mid-session) must degrade to an empty listing
    // rather than throwing and failing the whole request. chmod is Linux-specific, matching this
    // project's dev/test machine.
    [Test]
    public static void ListToleratesADirectoryItCannotRead()
    {
        var root = CreateFixtureTree();
        var locked = Path.Combine(root, "Locked");
        _ = Directory.CreateDirectory(locked);
        RunChmod("000", locked);

        try
        {
            var result = FileBrowserService.List(locked, FileBrowserMode.Files, null);

            Expect.AreEqual(Path.GetFullPath(locked), result.CurrentPath);
            Expect.IsEmpty(result.Entries);
        }
        finally
        {
            RunChmod("755", locked);
        }
    }

    [Test]
    public static void ListThrowsForAPathThatDoesNotExist()
    {
        var root = CreateFixtureTree();
        var missing = Path.Combine(root, "DoesNotExist");

        _ = Expect.Throws<Exception>(() =>
            FileBrowserService.List(missing, FileBrowserMode.Files, null)
        );
    }

    // Typing (or reopening) a full file path — e.g. an assembly path already picked in a prior
    // session — lists that file's containing directory instead of rejecting it as "not a
    // directory".
    [Test]
    public static void ListGivenAFilePathListsItsContainingDirectory()
    {
        var root = CreateFixtureTree();
        var file = Path.Combine(root, "a.dll");

        var result = FileBrowserService.List(file, FileBrowserMode.Files, null);

        Expect.AreEqual(root, result.CurrentPath);
        Expect.IsTrue(result.Entries.Any(entry => entry.Name == "a.dll"));
    }

    [Test]
    public static void ListIncludesAModsShortcutPointingAtTheModsFolder()
    {
        var result = FileBrowserService.List(null, FileBrowserMode.Files, null);

        var shortcut = result.Shortcuts.First(entry => entry.Kind == "Mods");
        Expect.AreEqual(GenFilePaths.ModsFolderPath, shortcut.Path);
    }

    [Test]
    public static void ListOnlyIncludesShortcutsForFoldersThatActuallyExist()
    {
        var result = FileBrowserService.List(null, FileBrowserMode.Files, null);

        Expect.IsTrue(result.Shortcuts.All(entry => Directory.Exists(entry.Path)));
    }

    [Test]
    public static void ListIncludesTheSameShortcutsRegardlessOfCurrentPath()
    {
        var root = CreateFixtureTree();

        var atRoot = FileBrowserService.List(null, FileBrowserMode.Files, null);
        var atSubdir = FileBrowserService.List(root, FileBrowserMode.Files, null);

        Expect.AreEqual(atRoot.Shortcuts.Count, atSubdir.Shortcuts.Count);
        foreach (var shortcut in atRoot.Shortcuts)
        {
            Expect.IsTrue(atSubdir.Shortcuts.Any(entry => entry.Kind == shortcut.Kind));
        }
    }

    private static void RunChmod(string mode, string path)
    {
        var startInfo = new ProcessStartInfo("chmod") { UseShellExecute = false };
        startInfo.ArgumentList.Add(mode);
        startInfo.ArgumentList.Add(path);
        using var process = Process.Start(startInfo).OrThrow();
        process.WaitForExit();
    }
}
