using System.Net;
using System.Text;
using DebugAssistance.Web;
using ilyvion.Laboratory.Extensions;

namespace DebugAssistance.Mcp;

// /mcp: the MCP Streamable HTTP transport, without server-initiated streams -- every POSTed
// JSON-RPC request is answered with a single application/json response, and GET (which would open
// such a stream) is refused with 405 as the transport allows. Only served while
// Settings.McpServerEnabled is on.
internal static class McpEndpoint
{
    private static readonly McpServer Server = new(
        McpTools.All,
        typeof(McpEndpoint).Assembly.GetName().Version?.ToString() ?? "0"
    );

    internal static bool Handle(HttpListenerContext ctx, bool allowExternalConnections)
    {
        if (!DebugAssistanceMod.Settings.McpServerEnabled)
        {
            return ctx.Response.WriteJsonError(
                404,
                "DebugAssistance's MCP server is turned off in its mod settings"
            );
        }

        // Guards against DNS rebinding: a web page in the player's browser can reach localhost too,
        // but its requests carry its own Origin.
        if (!IsOriginAllowed(ctx.Request.Headers["Origin"], allowExternalConnections))
        {
            return ctx.Response.WriteJsonError(403, "Origin not allowed");
        }

        if (ctx.Request.HttpMethod != "POST")
        {
            ctx.Response.AddHeader("Allow", "POST");
            return ctx.Response.WriteJsonError(405, "Only POST is supported");
        }

        string body;
        using (var reader = new StreamReader(ctx.Request.InputStream, Encoding.UTF8))
        {
            body = reader.ReadToEnd();
        }

        if (Server.HandleBody(body) is not { } response)
        {
            ctx.Response.StatusCode = 202;
            return true;
        }

        var data = Encoding.UTF8.GetBytes(response);
        ctx.Response.ContentType = "application/json";
        ctx.Response.ContentEncoding = Encoding.UTF8;
        ctx.Response.WriteBytes(data);
        return true;
    }

    // No Origin header (a non-browser client such as an AI agent) is always allowed; a browser
    // origin only when it is the local machine, unless external connections are allowed anyway.
    internal static bool IsOriginAllowed(string? origin, bool allowExternalConnections) =>
        origin is null
        || allowExternalConnections
        || (
            Uri.TryCreate(origin, UriKind.Absolute, out var uri)
            && (
                uri.IsLoopback
                || string.Equals(uri.Host, "localhost", StringComparison.OrdinalIgnoreCase)
            )
        );
}
