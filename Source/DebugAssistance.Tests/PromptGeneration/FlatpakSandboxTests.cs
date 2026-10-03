using DebugAssistance.PromptGeneration;
using DevTools.Testing;

namespace DebugAssistance.Tests.PromptGeneration;

[TestFixture(TestType.MainMenu)]
internal sealed class FlatpakSandboxTests
{
    [Test]
    public static void LinuxWithFlatpakInfoIsSandboxed() =>
        Expect.IsTrue(FlatpakSandbox.Detect(true, true, null));

    [Test]
    public static void LinuxWithFlatpakIdIsSandboxed() =>
        Expect.IsTrue(FlatpakSandbox.Detect(true, false, "com.valvesoftware.Steam"));

    [Test]
    public static void LinuxWithoutEitherSignIsNotSandboxed() =>
        Expect.IsFalse(FlatpakSandbox.Detect(true, false, ""));

    [Test]
    public static void OtherPlatformsAreNeverSandboxed() =>
        Expect.IsFalse(FlatpakSandbox.Detect(false, true, "com.valvesoftware.Steam"));

    private const string RuntimeDirMount =
        "2369 2177 0:110 /.flatpak/com.valvesoftware.Steam/xdg-run /run/user/1000 "
        + "rw,nosuid,nodev,relatime master:1172 - tmpfs tmpfs rw,mode=700,uid=1000,gid=1000";
    private const string TmpMount =
        "2377 2177 0:110 /.flatpak/com.valvesoftware.Steam/tmp /tmp "
        + "rw,nosuid,nodev,relatime master:1172 - tmpfs tmpfs rw,mode=700,uid=1000,gid=1000";

    [Test]
    public static void HostTmpPathIsTheRuntimeDirsFlatpakTmpDirectory() =>
        Expect.AreEqual(
            "/run/user/1000/.flatpak/com.valvesoftware.Steam/tmp",
            FlatpakSandbox.HostTmpPathFrom([RuntimeDirMount, TmpMount], "/run/user/1000")
        );

    [Test]
    public static void HostTmpPathUnescapesTheMountRoot() =>
        Expect.AreEqual(
            "/run/user/1000/.flatpak/some app/tmp",
            FlatpakSandbox.HostTmpPathFrom(
                [
                    RuntimeDirMount,
                    "2377 2177 0:110 /.flatpak/some\\040app/tmp /tmp rw - tmpfs tmpfs rw",
                ],
                "/run/user/1000/"
            )
        );

    [Test]
    public static void HostTmpPathIsUnknownForAPrivateTmp() =>
        Expect.IsNull(
            FlatpakSandbox.HostTmpPathFrom(
                [RuntimeDirMount, "2377 2177 0:120 / /tmp rw - tmpfs tmpfs rw"],
                "/run/user/1000"
            )
        );

    [Test]
    public static void HostTmpPathIsUnknownWhenTmpIsOnAnotherFilesystem() =>
        Expect.IsNull(
            FlatpakSandbox.HostTmpPathFrom(
                [
                    RuntimeDirMount,
                    "2377 2177 0:120 /.flatpak/com.valvesoftware.Steam/tmp /tmp rw - tmpfs tmpfs rw",
                ],
                "/run/user/1000"
            )
        );

    [Test]
    public static void HostTmpPathIsUnknownWithoutARuntimeDir() =>
        Expect.IsNull(FlatpakSandbox.HostTmpPathFrom([RuntimeDirMount, TmpMount], null));

    [Test]
    public static void PathsUnderTmpAreRecognized()
    {
        Expect.IsTrue(FlatpakSandbox.IsUnderTmp("/tmp"));
        Expect.IsTrue(FlatpakSandbox.IsUnderTmp("/tmp/Project"));
        Expect.IsFalse(FlatpakSandbox.IsUnderTmp("/tmpfoo"));
        Expect.IsFalse(FlatpakSandbox.IsUnderTmp("/var/tmp/Project"));
    }

    [Test]
    public static void TmpNoteNamesTheHostTmpPath() =>
        Expect.IsTrue(
            FlatpakSandbox
                .TmpNote("/run/user/1000/.flatpak/com.valvesoftware.Steam/tmp", 3294)
                .Contains(
                    "`/run/user/1000/.flatpak/com.valvesoftware.Steam/tmp/Some.dll`",
                    StringComparison.Ordinal
                )
        );

    [Test]
    public static void TmpNoteFallsBackToTheProcessRoot()
    {
        var note = FlatpakSandbox.TmpNote(null, 3294);

        Expect.IsTrue(note.Contains("`/proc/<pid>/root/tmp`", StringComparison.Ordinal));
        Expect.IsTrue(note.Contains("`ss -Hltnp 'sport = :3294'`", StringComparison.Ordinal));
    }
}
