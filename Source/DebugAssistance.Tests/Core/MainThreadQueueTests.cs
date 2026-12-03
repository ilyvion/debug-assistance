using DevTools.Testing;

namespace DebugAssistance.Tests.Core;

[TestFixture(TestType.MainMenu)]
internal sealed class MainThreadQueueTests
{
    [Test]
    [ErrorsAllowed(@"^\[Debug Assistance\] A queued main-thread action failed: ")]
    public static void AFailingActionIsLoggedAndDoesNotStopTheOnesQueuedAfterIt()
    {
        var laterActionRan = false;
        MainThreadQueue.Enqueue(() =>
            throw new InvalidOperationException("test queued action failure")
        );
        MainThreadQueue.Enqueue(() => laterActionRan = true);

        MainThreadQueue.Drain();

        Expect.IsTrue(laterActionRan);
        Expect.IsTrue(
            Log.Messages.Any(message =>
                message.text.StartsWith(
                    "[Debug Assistance] A queued main-thread action failed: System.InvalidOperationException: test queued action failure",
                    StringComparison.Ordinal
                )
            )
        );
    }
}
