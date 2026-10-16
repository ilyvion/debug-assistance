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

    // A port that's already taken made listener.Start() throw out of the server thread, which
    // crashed the process on 1.7; Start() now logs a message and returns instead.
    [Test]
    [ErrorsAllowed("DebugAssistance could not start its web server on port")]
    public static void StartReturnsWithoutThrowingWhenPortIsAlreadyInUse()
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
        Exception? threadException = null;

        var thread = new Thread(() =>
        {
            try
            {
                server.Start();
            }
            catch (Exception e)
            {
                threadException = e;
            }
        });
        thread.Start();

        if (!thread.Join(TimeSpan.FromSeconds(5)))
        {
            server.Stop();
            throw new TimeoutException("Server thread did not exit after failing to bind the port");
        }

        if (threadException is not null)
        {
            throw new InvalidOperationException(
                "Start() threw instead of handling the port conflict",
                threadException
            );
        }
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
        Exception? threadException = null;

        var thread = new Thread(() =>
        {
            try
            {
                server.Start();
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
