using DebugAssistance.HotPatch;
using DevTools.Testing;

namespace DebugAssistance.Tests.HotPatch;

[TestFixture(TestType.MainMenu)]
internal sealed class AssemblyWatcherTests
{
    private const string Path = "/fixture/AssemblyWatcherTests.dll";

    private static readonly FileStamp Loaded = new(new DateTime(2026, 1, 1, 0, 0, 0), 100);
    private static readonly FileStamp Rebuilt = new(new DateTime(2026, 1, 1, 0, 1, 0), 120);
    private static readonly FileStamp RebuiltAgain = new(new DateTime(2026, 1, 1, 0, 2, 0), 140);

    // A watcher over one fake file whose current stamp the test sets through `Current`, with a
    // reload that either succeeds (and records the reloaded stamp as the loaded one, like
    // LiveAssemblyLoader.Load does) or throws `FailWith`.
    private sealed class Harness : IDisposable
    {
        internal FileStamp? Current = Loaded;
        internal FileStamp? LoadedStamp = Loaded;
        internal Exception? FailWith;
        internal int ReloadCount;
        internal readonly List<AutoReloadResult> Notified = [];
        internal readonly AssemblyWatcher Watcher;

        internal Harness()
        {
            Watcher = new AssemblyWatcher(
                _ => Current,
                _ => LoadedStamp,
                _ =>
                {
                    ReloadCount++;
                    if (FailWith is { } ex)
                    {
                        throw ex;
                    }
                    LoadedStamp = Current;
                    return (
                        new LoadedAssembly(typeof(AssemblyWatcherTests).Assembly, ReloadCount + 1),
                        new SyncResult([], [], [], [], [])
                    );
                },
                Notified.Add,
                startTimer: false
            );
            Watcher.Watch(Path);
        }

        public void Dispose() => Watcher.Dispose();

        internal void Poll(int times)
        {
            for (var i = 0; i < times; i++)
            {
                Watcher.Poll();
            }
        }
    }

    [Test]
    public static void ReloadsOnlyOnceAChangedFileHasStayedTheSameForTheRequiredPolls()
    {
        using var harness = new Harness { Current = Rebuilt };

        harness.Poll(AssemblyWatcher.StablePollsRequired);
        Expect.AreEqual(0, harness.ReloadCount);

        harness.Poll(1);
        Expect.AreEqual(1, harness.ReloadCount);
    }

    [Test]
    public static void DoesNotReloadWhileTheFileMatchesTheLoadedGeneration()
    {
        using var harness = new Harness();

        harness.Poll(10);

        Expect.AreEqual(0, harness.ReloadCount);
    }

    [Test]
    public static void AFileThatKeepsChangingRestartsTheWait()
    {
        using var harness = new Harness { Current = Rebuilt };
        harness.Poll(AssemblyWatcher.StablePollsRequired);

        harness.Current = RebuiltAgain;
        harness.Poll(AssemblyWatcher.StablePollsRequired);
        Expect.AreEqual(0, harness.ReloadCount);

        harness.Poll(1);
        Expect.AreEqual(1, harness.ReloadCount);
    }

    [Test]
    public static void AMissingFileIsNeverReloaded()
    {
        using var harness = new Harness { Current = null };

        harness.Poll(10);

        Expect.AreEqual(0, harness.ReloadCount);
    }

    [Test]
    public static void ASuccessfulReloadIsRecordedAndNotified()
    {
        using var harness = new Harness { Current = Rebuilt };

        harness.Poll(AssemblyWatcher.StablePollsRequired + 1);

        var result = harness.Watcher.LastResult(Path);
        Expect.IsTrue(result is not null);
        if (result is null)
        {
            return;
        }
        Expect.IsTrue(result.Error is null);
        Expect.AreEqual(2, result.Loaded?.Generation);
        Expect.AreEqual(Path, result.Path);
        Expect.AreEqual(1, harness.Notified.Count);
        Expect.IsTrue(ReferenceEquals(harness.Notified[0], result));
    }

    [Test]
    public static void AFailedReloadIsRecordedAndNotRetriedUntilTheFileChangesAgain()
    {
        using var harness = new Harness
        {
            Current = Rebuilt,
            FailWith = new BadImageFormatException("not an assembly"),
        };

        harness.Poll(AssemblyWatcher.StablePollsRequired + 1);
        var failure = harness.Watcher.LastResult(Path);
        Expect.AreEqual("not an assembly", failure?.Error);
        Expect.IsTrue(failure?.Loaded is null);

        harness.Poll(10);
        Expect.AreEqual(1, harness.ReloadCount);

        harness.FailWith = null;
        harness.Current = RebuiltAgain;
        harness.Poll(AssemblyWatcher.StablePollsRequired + 1);
        Expect.AreEqual(2, harness.ReloadCount);
        Expect.IsTrue(harness.Watcher.LastResult(Path)?.Error is null);
    }

    [Test]
    [ErrorsAllowed(
        @"^\[Debug Assistance\] Automatically reloading /fixture/AssemblyWatcherTests\.dll failed: "
    )]
    public static void AnUnexpectedReloadFailureIsLoggedAndRecorded()
    {
        using var harness = new Harness
        {
            Current = Rebuilt,
            FailWith = new InvalidOperationException("test reload failure"),
        };

        harness.Poll(AssemblyWatcher.StablePollsRequired + 1);

        Expect.AreEqual("test reload failure", harness.Watcher.LastResult(Path)?.Error);
        Expect.IsTrue(
            Log.Messages.Any(message =>
                message.text.StartsWith(
                    $"[Debug Assistance] Automatically reloading {Path} failed: ",
                    StringComparison.Ordinal
                )
            )
        );
    }

    [Test]
    public static void EachReloadGetsAHigherSequence()
    {
        using var harness = new Harness { Current = Rebuilt };
        harness.Poll(AssemblyWatcher.StablePollsRequired + 1);
        var first = harness.Watcher.LastResult(Path)!.Sequence;

        harness.Current = RebuiltAgain;
        harness.Poll(AssemblyWatcher.StablePollsRequired + 1);

        Expect.GreaterThan(harness.Watcher.LastResult(Path)!.Sequence, first);
    }

    [Test]
    public static void AnUnwatchedPathIsNotReloadedAndHasNoResult()
    {
        using var harness = new Harness { Current = Rebuilt };

        harness.Watcher.Unwatch(Path);
        harness.Poll(10);

        Expect.IsFalse(harness.Watcher.IsWatching(Path));
        Expect.AreEqual(0, harness.ReloadCount);
        Expect.IsTrue(harness.Watcher.LastResult(Path) is null);
    }
}
