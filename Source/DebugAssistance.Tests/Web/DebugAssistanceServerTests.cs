using System.Net;
using System.Net.Sockets;
using DebugAssistance.Web;
using DevTools.Testing;

namespace DebugAssistance.Tests.Web;

[TestFixture(TestType.MainMenu)]
internal sealed class DebugAssistanceServerTests
{
    private static int FindFreeTcpPort()
    {
#if v1_7_OR_GREATER
        using
#endif
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        var port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        return port;
    }

    // Any exception escaping the server thread crashes the process on 1.7, so a port conflict has
    // to surface on the thread that calls Listen() instead.
    [Test]
    public static void ListenThrowsOnCallerThreadWhenPortIsAlreadyInUse()
    {
        var port = FindFreeTcpPort();
        using var occupant = new HttpListener();
        occupant.Prefixes.Add($"http://localhost:{port}/");
        occupant.Start();

        using var server = new DebugAssistanceServer(
            port,
            Path.GetTempPath(),
            allowExternalConnections: false
        );

        _ = Expect.Throws<HttpListenerException>(server.Listen);
    }

    // Regression test for a startup crash: the port-conflict message was translated on the server
    // thread from the mod constructor, before any language was loaded, which threw out of that
    // thread and took the process down.
    [Test]
    [ErrorsAllowed(@"^\[Debug Assistance\] DebugAssistance could not start its web server on port")]
    public static void WebServerStartLogsInsteadOfThrowingWhenPortIsAlreadyInUse()
    {
        var port = FindFreeTcpPort();
        using var occupant = new HttpListener();
        occupant.Prefixes.Add($"http://localhost:{port}/");
        occupant.Start();

        using var webServer = new DebugAssistanceWebServer(DebugAssistanceMod.Instance.Content);

        Expect.DoesNotThrow(() => webServer.Start(port, allowExternalConnections: false));
    }

    // Regression test for a bug where Stop() closed the HttpListener out from under the accept
    // loop's blocking GetContext() call, which threw an exception nothing caught, crashing the
    // process. Start()/HandleRequests() now races a pending accept against a stop signal instead
    // of relying on that exception, so Stop() should unblock the accept loop cleanly.
    [Test]
    public static void StopUnblocksAcceptLoopWithoutThrowing()
    {
        var port = FindFreeTcpPort();
        var server = new DebugAssistanceServer(
            port,
            Path.GetTempPath(),
            allowExternalConnections: false
        );
        server.Listen();
        Exception? threadException = null;

        var thread = new Thread(() =>
        {
            try
            {
                server.Run();
            }
            catch (Exception e)
            {
                threadException = e;
            }
        });
        thread.Start();

        // Give the accept loop time to reach its blocking wait before Stop() interrupts it.
        Thread.Sleep(200);

        server.Stop();

        if (!thread.Join(TimeSpan.FromSeconds(5)))
        {
            throw new TimeoutException(
                "Server thread did not exit within 5 seconds of Stop() being called"
            );
        }

        server.Dispose();

        if (threadException is not null)
        {
            throw threadException;
        }
    }

    [Test]
    public static void IsConnectionAllowedAcceptsLoopbackWhenExternalConnectionsDisallowed()
    {
        Expect.AreEqual(
            true,
            DebugAssistanceServer.IsConnectionAllowed(
                IPAddress.Loopback,
                allowExternalConnections: false
            )
        );
        Expect.AreEqual(
            true,
            DebugAssistanceServer.IsConnectionAllowed(
                IPAddress.IPv6Loopback,
                allowExternalConnections: false
            )
        );
    }

    [Test]
    public static void IsConnectionAllowedRejectsNonLoopbackWhenExternalConnectionsDisallowed() =>
        Expect.AreEqual(
            false,
            DebugAssistanceServer.IsConnectionAllowed(
                IPAddress.Parse("192.168.1.42"),
                allowExternalConnections: false
            )
        );

    [Test]
    public static void IsConnectionAllowedAcceptsNonLoopbackWhenExternalConnectionsAllowed() =>
        Expect.AreEqual(
            true,
            DebugAssistanceServer.IsConnectionAllowed(
                IPAddress.Parse("192.168.1.42"),
                allowExternalConnections: true
            )
        );
}
