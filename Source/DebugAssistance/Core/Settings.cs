using ilyvion.Laboratory.UI;

namespace DebugAssistance;

[HotSwappable]
internal class Settings : ModSettings
{
    internal const int DefaultPort = 3294;

    public bool ServerEnabled = true;
    public readonly NumericField<int> Port = new(DefaultPort);
    public bool AiPromptGeneratorEnabled;
    public bool AllowExternalConnections;
    public bool McpServerEnabled;
    public readonly NumericField<int> MaxCapturedEntries = new(Constants.DefaultMaxCapturedEntries);
    public bool ErrorCaptureEnabled = true;
    public bool IgnoreUnityOnlyErrors = true;
    public readonly NumericField<long> ProbeMaxInvocations = new(
        Constants.DefaultProbeMaxInvocations
    );
    public readonly NumericField<int> SearchCacheTtlSeconds = new(
        Constants.DefaultSearchCacheTtlSeconds
    );
    public readonly NumericField<int> SearchCacheMaxEntries = new(
        Constants.DefaultSearchCacheMaxEntries
    );

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref ServerEnabled, "serverEnabled", true);
        Scribe_Values.Look(ref Port.Value, "port", DefaultPort);
        Scribe_Values.Look(ref AiPromptGeneratorEnabled, "aiPromptGeneratorEnabled", false);
        Scribe_Values.Look(ref AllowExternalConnections, "allowExternalConnections", false);
        Scribe_Values.Look(ref McpServerEnabled, "mcpServerEnabled", false);
        Scribe_Values.Look(
            ref MaxCapturedEntries.Value,
            "maxCapturedEntries",
            Constants.DefaultMaxCapturedEntries
        );
        // Scribe key kept as "exceptionCaptureEnabled" so existing players' saved preference carries over.
        Scribe_Values.Look(ref ErrorCaptureEnabled, "exceptionCaptureEnabled", true);
        Scribe_Values.Look(ref IgnoreUnityOnlyErrors, "ignoreUnityOnlyErrors", true);
        Scribe_Values.Look(
            ref ProbeMaxInvocations.Value,
            "probeMaxInvocations",
            Constants.DefaultProbeMaxInvocations
        );
        Scribe_Values.Look(
            ref SearchCacheTtlSeconds.Value,
            "searchCacheTtlSeconds",
            Constants.DefaultSearchCacheTtlSeconds
        );
        Scribe_Values.Look(
            ref SearchCacheMaxEntries.Value,
            "searchCacheMaxEntries",
            Constants.DefaultSearchCacheMaxEntries
        );
    }

    public static void DoSettingsWindowContents(Rect inRect)
    {
        var settings = DebugAssistanceMod.Settings;
        var listing = new Listing_Standard();
        listing.Begin(inRect);
        listing.verticalSpacing = 5f;

        var serverEnabled = settings.ServerEnabled;
        listing.CheckboxLabeled(
            "DebugAssistance.Settings.ServerEnabled".Translate(),
            ref serverEnabled
        );
        if (serverEnabled != settings.ServerEnabled)
        {
            settings.ServerEnabled = serverEnabled;
            settings.Write();
            if (serverEnabled)
            {
                DebugAssistanceMod.WebServer.Start(
                    settings.Port.Value,
                    settings.AllowExternalConnections
                );
            }
            else
            {
                DebugAssistanceMod.WebServer.Stop();
            }
        }

        settings.Port.DrawLabeled(
            listing,
            "DebugAssistance.Settings.Port".Translate(),
            0,
            ushort.MaxValue
        );

        if (listing.ButtonText("DebugAssistance.Settings.RestartServer".Translate()))
        {
            settings.Write();
            DebugAssistanceMod.WebServer.ChangePort(
                settings.Port.Value,
                settings.AllowExternalConnections
            );
        }

        listing.Gap();

        var allowExternalConnections = settings.AllowExternalConnections;
        listing.CheckboxLabeled(
            "DebugAssistance.Settings.AllowExternalConnections".Translate(),
            ref allowExternalConnections,
            "DebugAssistance.Settings.AllowExternalConnectionsTooltip".Translate()
        );
        if (allowExternalConnections != settings.AllowExternalConnections)
        {
            settings.AllowExternalConnections = allowExternalConnections;
            settings.Write();
            if (settings.ServerEnabled)
            {
                DebugAssistanceMod.WebServer.ChangePort(
                    settings.Port.Value,
                    settings.AllowExternalConnections
                );
            }
        }

        listing.Gap();

        listing.CheckboxLabeled(
            "DebugAssistance.Settings.McpServerEnabled".Translate(),
            ref settings.McpServerEnabled,
            "DebugAssistance.Settings.McpServerEnabledTooltip".Translate(settings.Port.Value)
        );

        listing.Gap();

        listing.CheckboxLabeled(
            "DebugAssistance.Settings.AiPromptGeneratorEnabled".Translate(),
            ref settings.AiPromptGeneratorEnabled,
            "DebugAssistance.Settings.AiPromptGeneratorEnabledTooltip".Translate()
        );

        listing.Gap();

        listing.CheckboxLabeled(
            "DebugAssistance.Settings.ErrorCaptureEnabled".Translate(),
            ref settings.ErrorCaptureEnabled,
            "DebugAssistance.Settings.ErrorCaptureEnabledTooltip".Translate()
        );

        listing.Gap();

        listing.CheckboxLabeled(
            "DebugAssistance.Settings.IgnoreUnityOnlyErrors".Translate(),
            ref settings.IgnoreUnityOnlyErrors,
            "DebugAssistance.Settings.IgnoreUnityOnlyErrorsTooltip".Translate()
        );

        listing.Gap();

        settings.MaxCapturedEntries.DrawLabeled(
            listing,
            "DebugAssistance.Settings.MaxCapturedEntries".Translate(),
            1,
            1_000_000
        );

        listing.Gap();

        settings.ProbeMaxInvocations.DrawLabeled(
            listing,
            "DebugAssistance.Settings.ProbeMaxInvocations".Translate(),
            1,
            10_000_000
        );

        listing.Gap();

        settings.SearchCacheTtlSeconds.DrawLabeled(
            listing,
            "DebugAssistance.Settings.SearchCacheTtlSeconds".Translate(),
            1,
            3600
        );

        settings.SearchCacheMaxEntries.DrawLabeled(
            listing,
            "DebugAssistance.Settings.SearchCacheMaxEntries".Translate(),
            1,
            1000
        );

        listing.End();
    }
}
