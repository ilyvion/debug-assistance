using DebugAssistance.HotPatch;
using RimTestRedux;

namespace DebugAssistance.Tests.HotPatch;

[TestSuite]
internal static class AssemblyWatcherTests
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
        Assert.That(harness.ReloadCount).Is.EqualTo(0);

        harness.Poll(1);
        Assert.That(harness.ReloadCount).Is.EqualTo(1);
    }

    [Test]
    public static void DoesNotReloadWhileTheFileMatchesTheLoadedGeneration()
    {
        using var harness = new Harness();

        harness.Poll(10);

        Assert.That(harness.ReloadCount).Is.EqualTo(0);
    }

    [Test]
    public static void AFileThatKeepsChangingRestartsTheWait()
    {
        using var harness = new Harness { Current = Rebuilt };
        harness.Poll(AssemblyWatcher.StablePollsRequired);

        harness.Current = RebuiltAgain;
        harness.Poll(AssemblyWatcher.StablePollsRequired);
        Assert.That(harness.ReloadCount).Is.EqualTo(0);

        harness.Poll(1);
        Assert.That(harness.ReloadCount).Is.EqualTo(1);
    }

    [Test]
    public static void AMissingFileIsNeverReloaded()
    {
        using var harness = new Harness { Current = null };

        harness.Poll(10);

        Assert.That(harness.ReloadCount).Is.EqualTo(0);
    }

    [Test]
    public static void ASuccessfulReloadIsRecordedAndNotified()
    {
        using var harness = new Harness { Current = Rebuilt };

        harness.Poll(AssemblyWatcher.StablePollsRequired + 1);

        var result = harness.Watcher.LastResult(Path);
        Assert.That(result is not null).Is.True();
        Assert.That(result!.Error is null).Is.True();
        Assert.That(result.Loaded?.Generation).Is.EqualTo(2);
        Assert.That(result.Path).Is.EqualTo(Path);
        Assert.ThatCollection(harness.Notified).Has.Count(1);
        Assert.That(ReferenceEquals(harness.Notified[0], result)).Is.True();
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
        Assert.That(failure?.Error).Is.EqualTo("not an assembly");
        Assert.That(failure?.Loaded is null).Is.True();

        harness.Poll(10);
        Assert.That(harness.ReloadCount).Is.EqualTo(1);

        harness.FailWith = null;
        harness.Current = RebuiltAgain;
        harness.Poll(AssemblyWatcher.StablePollsRequired + 1);
        Assert.That(harness.ReloadCount).Is.EqualTo(2);
        Assert.That(harness.Watcher.LastResult(Path)?.Error is null).Is.True();
    }

    [Test]
    public static void EachReloadGetsAHigherSequence()
    {
        using var harness = new Harness { Current = Rebuilt };
        harness.Poll(AssemblyWatcher.StablePollsRequired + 1);
        var first = harness.Watcher.LastResult(Path)!.Sequence;

        harness.Current = RebuiltAgain;
        harness.Poll(AssemblyWatcher.StablePollsRequired + 1);

        Assert.That(harness.Watcher.LastResult(Path)!.Sequence).Is.GreaterThan(first);
    }

    [Test]
    public static void AnUnwatchedPathIsNotReloadedAndHasNoResult()
    {
        using var harness = new Harness { Current = Rebuilt };

        harness.Watcher.Unwatch(Path);
        harness.Poll(10);

        Assert.That(harness.Watcher.IsWatching(Path)).Is.False();
        Assert.That(harness.ReloadCount).Is.EqualTo(0);
        Assert.That(harness.Watcher.LastResult(Path) is null).Is.True();
    }
}
