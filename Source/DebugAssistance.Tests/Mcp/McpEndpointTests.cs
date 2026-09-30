using DebugAssistance.Mcp;
using DevTools.Testing;

namespace DebugAssistance.Tests.Mcp;

[TestFixture(TestType.MainMenu)]
internal sealed class McpEndpointTests
{
    [Test]
    public static void ARequestWithoutAnOriginIsAllowed() =>
        Expect.IsTrue(McpEndpoint.IsOriginAllowed(null, allowExternalConnections: false));

    [Test]
    public static void ALocalOriginIsAllowed()
    {
        Expect.IsTrue(
            McpEndpoint.IsOriginAllowed("http://localhost:5173", allowExternalConnections: false)
        );
        Expect.IsTrue(
            McpEndpoint.IsOriginAllowed("http://127.0.0.1:3294", allowExternalConnections: false)
        );
    }

    [Test]
    public static void AnyOtherOriginIsRejected()
    {
        Expect.IsFalse(
            McpEndpoint.IsOriginAllowed("https://example.com", allowExternalConnections: false)
        );
        Expect.IsFalse(McpEndpoint.IsOriginAllowed("null", allowExternalConnections: false));
    }

    [Test]
    public static void AnyOriginIsAllowedWhenExternalConnectionsAre() =>
        Expect.IsTrue(
            McpEndpoint.IsOriginAllowed("https://example.com", allowExternalConnections: true)
        );
}
