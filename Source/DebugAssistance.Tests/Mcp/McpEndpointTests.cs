using DebugAssistance.Mcp;
using RimTestRedux;

namespace DebugAssistance.Tests.Mcp;

[TestSuite]
internal static class McpEndpointTests
{
    [Test]
    public static void ARequestWithoutAnOriginIsAllowed() =>
        Assert.That(McpEndpoint.IsOriginAllowed(null, allowExternalConnections: false)).Is.True();

    [Test]
    public static void ALocalOriginIsAllowed()
    {
        Assert
            .That(
                McpEndpoint.IsOriginAllowed(
                    "http://localhost:5173",
                    allowExternalConnections: false
                )
            )
            .Is.True();
        Assert
            .That(
                McpEndpoint.IsOriginAllowed(
                    "http://127.0.0.1:3294",
                    allowExternalConnections: false
                )
            )
            .Is.True();
    }

    [Test]
    public static void AnyOtherOriginIsRejected()
    {
        Assert
            .That(
                McpEndpoint.IsOriginAllowed("https://example.com", allowExternalConnections: false)
            )
            .Is.False();
        Assert
            .That(McpEndpoint.IsOriginAllowed("null", allowExternalConnections: false))
            .Is.False();
    }

    [Test]
    public static void AnyOriginIsAllowedWhenExternalConnectionsAre() =>
        Assert
            .That(
                McpEndpoint.IsOriginAllowed("https://example.com", allowExternalConnections: true)
            )
            .Is.True();
}
