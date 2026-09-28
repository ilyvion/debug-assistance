namespace DebugAssistance;

[HotSwappable]
internal class Settings : ModSettings
{
    internal const int DefaultPort = 3294;

    public bool ServerEnabled = true;
    public int Port = DefaultPort;
    public bool AiPromptGeneratorEnabled;
    public bool AllowExternalConnections;
    public bool McpServerEnabled;
    public int MaxCapturedEntries = Constants.DefaultMaxCapturedEntries;
    public bool ErrorCaptureEnabled = true;
    public bool IgnoreUnityOnlyErrors = true;
    public long ProbeMaxInvocations = Constants.DefaultProbeMaxInvocations;
    public int SearchCacheTtlSeconds = Constants.DefaultSearchCacheTtlSeconds;
    public int SearchCacheMaxEntries = Constants.DefaultSearchCacheMaxEntries;

    private static string _portBuffer = DefaultPort.ToString(CultureInfo.InvariantCulture);
    private static string _maxCapturedEntriesBuffer = Constants.DefaultMaxCapturedEntries.ToString(
        CultureInfo.InvariantCulture
    );
    private static string _probeMaxInvocationsBuffer =
        Constants.DefaultProbeMaxInvocations.ToString(CultureInfo.InvariantCulture);
    private static string _searchCacheTtlSecondsBuffer =
        Constants.DefaultSearchCacheTtlSeconds.ToString(CultureInfo.InvariantCulture);
    private static string _searchCacheMaxEntriesBuffer =
        Constants.DefaultSearchCacheMaxEntries.ToString(CultureInfo.InvariantCulture);

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref ServerEnabled, "serverEnabled", true);
        Scribe_Values.Look(ref Port, "port", DefaultPort);
        Scribe_Values.Look(ref AiPromptGeneratorEnabled, "aiPromptGeneratorEnabled", false);
        Scribe_Values.Look(ref AllowExternalConnections, "allowExternalConnections", false);
        Scribe_Values.Look(ref McpServerEnabled, "mcpServerEnabled", false);
        Scribe_Values.Look(
            ref MaxCapturedEntries,
            "maxCapturedEntries",
            Constants.DefaultMaxCapturedEntries
        );
        // Scribe key kept as "exceptionCaptureEnabled" so existing players' saved preference carries over.
        Scribe_Values.Look(ref ErrorCaptureEnabled, "exceptionCaptureEnabled", true);
        Scribe_Values.Look(ref IgnoreUnityOnlyErrors, "ignoreUnityOnlyErrors", true);
        Scribe_Values.Look(
            ref ProbeMaxInvocations,
            "probeMaxInvocations",
            Constants.DefaultProbeMaxInvocations
        );
        Scribe_Values.Look(
            ref SearchCacheTtlSeconds,
            "searchCacheTtlSeconds",
            Constants.DefaultSearchCacheTtlSeconds
        );
        Scribe_Values.Look(
            ref SearchCacheMaxEntries,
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
                    settings.Port,
                    settings.AllowExternalConnections
                );
            }
            else
            {
                DebugAssistanceMod.WebServer.Stop();
            }
        }

        listing.TextFieldNumericLabeled(
            "DebugAssistance.Settings.Port".Translate(),
            ref settings.Port,
            ref _portBuffer,
            0,
            ushort.MaxValue
        );

        if (listing.ButtonText("DebugAssistance.Settings.RestartServer".Translate()))
        {
            settings.Write();
            DebugAssistanceMod.WebServer.ChangePort(
                settings.Port,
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
                    settings.Port,
                    settings.AllowExternalConnections
                );
            }
        }

        listing.Gap();

        listing.CheckboxLabeled(
            "DebugAssistance.Settings.McpServerEnabled".Translate(),
            ref settings.McpServerEnabled,
            "DebugAssistance.Settings.McpServerEnabledTooltip".Translate(settings.Port)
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

        listing.TextFieldNumericLabeled(
            "DebugAssistance.Settings.MaxCapturedEntries".Translate(),
            ref settings.MaxCapturedEntries,
            ref _maxCapturedEntriesBuffer,
            1,
            1_000_000
        );

        listing.Gap();

        listing.TextFieldNumericLabeled(
            "DebugAssistance.Settings.ProbeMaxInvocations".Translate(),
            ref settings.ProbeMaxInvocations,
            ref _probeMaxInvocationsBuffer,
            1,
            10_000_000
        );

        listing.Gap();

        listing.TextFieldNumericLabeled(
            "DebugAssistance.Settings.SearchCacheTtlSeconds".Translate(),
            ref settings.SearchCacheTtlSeconds,
            ref _searchCacheTtlSecondsBuffer,
            1,
            3600
        );

        listing.TextFieldNumericLabeled(
            "DebugAssistance.Settings.SearchCacheMaxEntries".Translate(),
            ref settings.SearchCacheMaxEntries,
            ref _searchCacheMaxEntriesBuffer,
            1,
            1000
        );

        listing.End();
    }
}
