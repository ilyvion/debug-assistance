using DebugAssistance.PromptGeneration;
using RimTestRedux;

namespace DebugAssistance.Tests.PromptGeneration;

[TestSuite]
internal static class FlatpakSandboxTests
{
    [Test]
    public static void LinuxWithFlatpakInfoIsSandboxed() =>
        Assert.That(FlatpakSandbox.Detect(true, true, null)).Is.True();

    [Test]
    public static void LinuxWithFlatpakIdIsSandboxed() =>
        Assert.That(FlatpakSandbox.Detect(true, false, "com.valvesoftware.Steam")).Is.True();

    [Test]
    public static void LinuxWithoutEitherSignIsNotSandboxed() =>
        Assert.That(FlatpakSandbox.Detect(true, false, "")).Is.False();

    [Test]
    public static void OtherPlatformsAreNeverSandboxed() =>
        Assert.That(FlatpakSandbox.Detect(false, true, "com.valvesoftware.Steam")).Is.False();
}
