using DebugAssistance.Capture;
using DebugAssistance.HotPatch;
using DebugAssistance.Probes;
using DebugAssistance.Web;

[assembly: InternalsVisibleTo("DebugAssistance.Tests")]

namespace DebugAssistance;

internal partial class DebugAssistanceMod
{
    internal static CaptureStore CaptureStore { get; } = new();

    internal static HotPatchManager HotPatchManager { get; } = new();

    // Declared before ProbeManager so its default constructor (which reads this property) sees it
    // already initialized.
    internal static ProbeHitStore ProbeHitStore { get; } = new();

    internal static ProbeManager ProbeManager { get; } = new();

    internal static LiveAssemblyLoader LiveAssemblyLoader { get; } = new();

    internal static DiscoveredPatchExclusions DiscoveredPatchExclusions { get; } = new();

    internal static AssemblyWatcher AssemblyWatcher { get; } =
        new(
            FileStamp.Read,
            LiveAssemblyLoader.GetLoadedStamp,
            HotPatchEndpoints.SyncLoad,
            AutoReloadMessage.Post,
            startTimer: true
        );

    internal static ConveniencePatchRegistry ConveniencePatchRegistry { get; } = new();

    internal static DebugAssistanceWebServer WebServer { get; private set; } = null!;

    internal static RecentLogBuffer RecentLog { get; } = new();

    private static readonly RawCaptureRingBuffer RawCaptureRingBuffer = new();

    internal const string MonospaceFontKey = "monospace_14";

    partial void Construct()
    {
        new Harmony(PackageId).PatchAll(Assembly.GetExecutingAssembly());
        StackTraceCapturePatch.Initialize(RawCaptureRingBuffer);
        LogCaptureHook.Initialize(CaptureStore, RawCaptureRingBuffer);
        LogMessageEnqueueCapturePatch.Initialize(CaptureStore, RawCaptureRingBuffer, RecentLog);
        ConveniencePatchRegistry.Rescan();

        WebServer = new DebugAssistanceWebServer(Content);
        if (Settings.ServerEnabled)
        {
            WebServer.Start(Settings.Port, Settings.AllowExternalConnections);
        }

        CustomFontManager.EnableFeature();
        CustomFontManager.Instance.AddFont(
            MonospaceFontKey,
            14,
            "Cascadia Mono",
            "Consolas",
            "DejaVu Sans Mono",
            "SF Mono",
            "Courier New"
        );
    }
}

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct)]
internal sealed class HotSwappableAttribute : Attribute { }
