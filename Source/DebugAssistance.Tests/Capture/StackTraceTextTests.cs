#if v1_7_OR_GREATER
using System.Diagnostics;
using DebugAssistance.Capture;
using DevTools.Testing;

namespace DebugAssistance.Tests.Capture;

[TestFixture(TestType.MainMenu)]
internal sealed class StackTraceTextTests
{
    [Test]
    public static void RendersExactlyOneLinePerFrame()
    {
        var frames = new StackTrace(0, fNeedFileInfo: true).GetFrames()[..1];

        var lines = StackTraceText
            .Render(new StackTrace(frames))
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries);

        Expect.AreEqual(1, lines.Length);
        Expect.IsTrue(
            lines[0].Contains(nameof(RendersExactlyOneLinePerFrame), StringComparison.Ordinal)
        );
    }
}
#endif
