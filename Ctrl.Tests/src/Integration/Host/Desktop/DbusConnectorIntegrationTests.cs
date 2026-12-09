namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Integration")]
public sealed class DbusConnectorIntegrationTests : IDisposable
{
    private readonly TemporaryFolder folder = new();
    private readonly List<Socket> listeners = [];
    private readonly DbusCodec codec = new();

    public void Dispose()
    {
        foreach (Socket listener in listeners)
        {
            listener.Dispose();
        }

        folder.Dispose();
    }

    private string Listen(string name, Func<Socket, Task> serve)
    {
        string path = folder.Combine(name);
        Socket listener = new(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        listener.Bind(new UnixDomainSocketEndPoint(path));
        listener.Listen(4);
        listeners.Add(listener);
        _ = Task.Run(async () =>
        {
            try
            {
                while (true)
                {
                    Socket connection = await listener.AcceptAsync();
                    _ = Task.Run(async () =>
                    {
                        try
                        {
                            await serve(connection);
                        }
                        finally
                        {
                            connection.Dispose();
                        }
                    });
                }
            }
            catch (Exception exception) when (exception is ObjectDisposedException or SocketException)
            {
            }
        });
        return path;
    }

    private async Task<string> ReadLine(Socket socket, StringBuilder? raw = null)
    {
        StringBuilder line = new();
        byte[] one = new byte[1];
        while (await socket.ReceiveAsync(one) == 1)
        {
            raw?.Append((char)one[0]);
            if (one[0] == '\n')
            {
                break;
            }

            line.Append((char)one[0]);
        }

        return line.ToString();
    }

    private async Task<DbusMessage> Read(Socket socket)
    {
        byte[] prefix = new byte[16];
        await ReceiveAll(socket, prefix);
        byte[] message = new byte[codec.MessageLength(prefix)];
        prefix.CopyTo(message, 0);
        await ReceiveAll(socket, message.AsMemory(16));
        return codec.Decode(message);
    }

    private async Task ReceiveAll(Socket socket, Memory<byte> buffer)
    {
        int total = 0;
        while (total < buffer.Length)
        {
            int read = await socket.ReceiveAsync(buffer[total..]);
            if (read == 0)
            {
                throw new EndOfStreamException();
            }

            total += read;
        }
    }

    private async Task Bus(Socket socket, List<string> seen)
    {
        byte[] nul = new byte[1];
        await ReceiveAll(socket, nul);
        StringBuilder raw = new();
        seen.Add(await ReadLine(socket, raw));
        await socket.SendAsync(Encoding.ASCII.GetBytes("OK 0123456789abcdef\r\n"));
        seen.Add(await ReadLine(socket));
        DbusMessage hello = await Read(socket);
        await socket.SendAsync(codec.Encode(new DbusMessage { Kind = DbusMessageKind.MethodReturn, Serial = 1, ReplySerial = hello.Serial, Body = [DbusValue.String(":1.77")] }));
        while (true)
        {
            DbusMessage call = await Read(socket);
            await socket.SendAsync(codec.Encode(new DbusMessage { Kind = DbusMessageKind.MethodReturn, Serial = 2, ReplySerial = call.Serial, Body = [DbusValue.String("pong")] }));
        }
    }

    private DbusBusLocator Locator(string address)
        => new(name => name == "DBUS_SESSION_BUS_ADDRESS" ? address : null);

    [Fact]
    public async Task ConnectAuthenticatesWithExternalAndSaysHello()
    {
        List<string> seen = [];
        string path = Listen("bus1", socket => Bus(socket, seen));
        await using IDbusConnection connection = await new SocketDbusConnector(Locator($"unix:path={path}"), codec).Connect("Session");
        Assert.Equal(":1.77", connection.UniqueName);
        Assert.StartsWith("AUTH EXTERNAL ", seen[0].TrimEnd('\r'), StringComparison.Ordinal);
        string uid = File.ReadLines("/proc/self/status").First(line => line.StartsWith("Uid:", StringComparison.Ordinal)).Split('\t', ' ', StringSplitOptions.RemoveEmptyEntries)[1];
        Assert.Equal(Convert.ToHexString(Encoding.ASCII.GetBytes(uid)), seen[0].TrimEnd('\r')["AUTH EXTERNAL ".Length..]);
        Assert.Equal("BEGIN", seen[1].TrimEnd('\r'));
    }

    [Fact]
    public async Task ACallRoundTripsThroughTheSocket()
    {
        string path = Listen("bus2", socket => Bus(socket, []));
        await using IDbusConnection connection = await new SocketDbusConnector(Locator($"unix:path={path}"), codec).Connect("Session");
        DbusMessage reply = await connection.Call(new DbusCall { Destination = "a.b", Path = "/", Interface = "i.f", Member = "Ping" });
        Assert.Equal("pong", reply.Body[0].Scalar);
    }

    [Fact]
    public async Task ARefusedAuthenticationIsAuthFailed()
    {
        string path = Listen("refuse", async socket =>
        {
            byte[] nul = new byte[1];
            await ReceiveAll(socket, nul);
            await ReadLine(socket);
            await socket.SendAsync(Encoding.ASCII.GetBytes("REJECTED EXTERNAL\r\n"));
        });
        DbusException error = await Assert.ThrowsAsync<DbusException>(async () => await new SocketDbusConnector(Locator($"unix:path={path}"), codec).Connect("Session"));
        Assert.Contains("AuthFailed", error.Message + string.Empty, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AServerThatClosesDuringAuthenticationIsNoServer()
    {
        string path = Listen("hangup", socket => Task.CompletedTask);
        DbusException error = await Assert.ThrowsAsync<DbusException>(async () => await new SocketDbusConnector(Locator($"unix:path={path}"), codec).Connect("Session"));
        Assert.Equal("org.freedesktop.DBus.Error.NoServer", error.ErrorName);
    }

    [Fact]
    public async Task TheNextEndpointIsTriedWhenTheFirstFails()
    {
        string path = Listen("bus3", socket => Bus(socket, []));
        await using IDbusConnection connection = await new SocketDbusConnector(Locator($"unix:path=/nonexistent/first;unix:path={path}"), codec).Connect("Session");
        Assert.Equal(":1.77", connection.UniqueName);
    }

    [Fact]
    public async Task AllEndpointsFailingIsNoServerNamingTheBus()
    {
        DbusException error = await Assert.ThrowsAsync<DbusException>(async () => await new SocketDbusConnector(Locator("unix:path=/nonexistent/a;unix:path=/nonexistent/b"), codec).Connect("Session"));
        Assert.Equal("org.freedesktop.DBus.Error.NoServer", error.ErrorName);
        Assert.Contains("session bus", error.Detail);
    }

    [Fact]
    public async Task ASystemBusWithoutConfigurationUsesTheStandardSocketAndFailsCleanlyWhenItIsAbsent()
    {
        if (File.Exists("/var/run/dbus/system_bus_socket"))
        {
            return;
        }

        DbusException error = await Assert.ThrowsAsync<DbusException>(async () => await new SocketDbusConnector(new DbusBusLocator(_ => null), codec).Connect("System"));
        Assert.Equal("org.freedesktop.DBus.Error.NoServer", error.ErrorName);
    }
}
