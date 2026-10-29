using DevTools.Testing;

namespace DebugAssistance.Tests.Core;

[TestFixture(TestType.MainMenu)]
internal sealed class SettingsTests
{
    // Regression guard: the settings window's numeric fields used to show the default values
    // after a restart instead of the saved ones.
    [Test]
    public static void LoadingSettingsRefreshesTheNumericFields()
    {
        var saved = new Settings();
        saved.Port.Value = 4000;
        saved.MaxCapturedEntries.Value = 77;
        saved.ProbeMaxInvocations.Value = 123_456L;
        saved.SearchCacheTtlSeconds.Value = 90;
        saved.SearchCacheMaxEntries.Value = 12;

        var loaded = new Settings();
        _ = loaded.Port.Buffer;
        RoundTrip(saved, loaded);

        Expect.AreEqual(4000, loaded.Port.Value);
        Expect.AreEqual(4000.ToString(CultureInfo.CurrentCulture), loaded.Port.Buffer);
        Expect.AreEqual(77.ToString(CultureInfo.CurrentCulture), loaded.MaxCapturedEntries.Buffer);
        Expect.AreEqual(
            123_456L.ToString(CultureInfo.CurrentCulture),
            loaded.ProbeMaxInvocations.Buffer
        );
        Expect.AreEqual(
            90.ToString(CultureInfo.CurrentCulture),
            loaded.SearchCacheTtlSeconds.Buffer
        );
        Expect.AreEqual(
            12.ToString(CultureInfo.CurrentCulture),
            loaded.SearchCacheMaxEntries.Buffer
        );
    }

    private static void RoundTrip(Settings saveTarget, Settings loadTarget)
    {
        // A MemoryStream's contents stay readable through ToArray after Scribe closes it.
        var memory = new MemoryStream();
        CustomStreamScribeSaver.InitSaving(memory, "root");
        try
        {
            saveTarget.ExposeData();
            Scribe.saver.FinalizeSaving();
        }
        finally
        {
            if (Scribe.mode != LoadSaveMode.Inactive)
            {
                Scribe.ForceStop();
            }
        }

        try
        {
            using (var reader = new StreamReader(new MemoryStream(memory.ToArray())))
            {
                CustomStreamReaderScribeLoader.InitLoading(reader);
            }
            Scribe.loader.curParent = loadTarget;
            loadTarget.ExposeData();
            Scribe.loader.FinalizeLoading();
        }
        finally
        {
            if (Scribe.mode != LoadSaveMode.Inactive)
            {
                Scribe.ForceStop();
            }
        }
    }
}
