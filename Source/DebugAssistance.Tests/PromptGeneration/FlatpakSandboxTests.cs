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
}
