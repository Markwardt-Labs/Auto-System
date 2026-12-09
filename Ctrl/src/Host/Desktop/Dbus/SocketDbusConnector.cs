namespace Markwardt.ControlScript;

/// <summary>
/// Creates authenticated connections.
/// </summary>
internal interface IDbusConnector
{
    /// <summary>
    /// Connects to a bus, authenticates and says hello.
    /// </summary>
    /// <param name="bus">The bus name, <c>Session</c> or <c>System</c>.</param>
    /// <param name="cancellation">Cancels the connection attempt.</param>
    /// <returns>The connection.</returns>
    /// <exception cref="DbusException">The bus is not configured, not reachable or refused the authentication.</exception>
    ValueTask<IDbusConnection> Connect(string bus, CancellationToken cancellation = default);
}

/// <summary>
/// Connects over Unix sockets with the <c>EXTERNAL</c> authentication.
/// </summary>
/// <param name="locator">Finds the bus addresses.</param>
/// <param name="codec">The message codec.</param>
internal sealed class SocketDbusConnector(IDbusBusLocator locator, IDbusCodec codec) : IDbusConnector
{
    private async ValueTask<Stream> Open(DbusEndpoint endpoint, CancellationToken cancellation = default)
    {
        Socket socket = new(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        try
        {
            string name = endpoint.IsAbstract ? "\0" + endpoint.Path : endpoint.Path;
            await socket.ConnectAsync(new UnixDomainSocketEndPoint(name), cancellation);
            return new NetworkStream(socket, true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    private async ValueTask<string> ReadLine(Stream stream, CancellationToken cancellation = default)
    {
        StringBuilder line = new();
        byte[] one = new byte[1];
        while (line.Length < 4096)
        {
            if (await stream.ReadAsync(one, cancellation) == 0)
            {
                throw new DbusException("org.freedesktop.DBus.Error.NoServer", "The bus closed the connection during authentication");
            }

            if (one[0] == (byte)'\n')
            {
                return line.ToString().TrimEnd('\r');
            }

            line.Append((char)one[0]);
        }

        throw new DbusException("org.freedesktop.DBus.Error.AuthFailed", "The authentication reply is too long");
    }

    private async ValueTask Authenticate(Stream stream, CancellationToken cancellation = default)
    {
        string identity = Convert.ToHexString(Encoding.ASCII.GetBytes(Identity()));
        await stream.WriteAsync(Encoding.ASCII.GetBytes($"\0AUTH EXTERNAL {identity}\r\n"), cancellation);
        string reply = await ReadLine(stream, cancellation);
        if (!reply.StartsWith("OK", StringComparison.Ordinal))
        {
            throw new DbusException("org.freedesktop.DBus.Error.AuthFailed", $"The bus refused the authentication: {reply}");
        }

        await stream.WriteAsync(Encoding.ASCII.GetBytes("BEGIN\r\n"), cancellation);
    }

    private string Identity()
    {
        foreach (string line in File.ReadLines("/proc/self/status"))
        {
            if (line.StartsWith("Uid:", StringComparison.Ordinal))
            {
                return line["Uid:".Length..].Split('\t', ' ', StringSplitOptions.RemoveEmptyEntries)[0];
            }
        }

        return "0";
    }

    /// <inheritdoc />
    public async ValueTask<IDbusConnection> Connect(string bus, CancellationToken cancellation = default)
    {
        IReadOnlyList<DbusEndpoint> endpoints = locator.Endpoints(bus);
        if (endpoints.Count == 0)
        {
            throw new DbusException("org.freedesktop.DBus.Error.NoServer", $"The {bus.ToLowerInvariant()} bus is not configured");
        }

        Exception? last = null;
        foreach (DbusEndpoint endpoint in endpoints)
        {
            Stream? stream = null;
            try
            {
                stream = await Open(endpoint, cancellation);
                await Authenticate(stream, cancellation);
                DbusConnection connection = new(stream, codec);
                await connection.Hello(cancellation);
                return connection;
            }
            catch (Exception exception) when (exception is IOException or SocketException or DbusException)
            {
                last = exception;
                if (stream is not null)
                {
                    await stream.DisposeAsync();
                }
            }
        }

        throw new DbusException("org.freedesktop.DBus.Error.NoServer", $"Cannot connect to the {bus.ToLowerInvariant()} bus: {last?.Message}");
    }
}
