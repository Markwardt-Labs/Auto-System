namespace Markwardt.ControlScript;

/// <summary>
/// Finds the socket addresses of the session and system buses.
/// </summary>
internal interface IDbusBusLocator
{
    /// <summary>
    /// Lists the Unix socket endpoints to try for a bus, in order.
    /// </summary>
    /// <param name="bus">The bus name: <c>Session</c>, <c>System</c> or <c>Address:</c> followed by a bus address.</param>
    /// <returns>The endpoints, empty when the bus is not configured.</returns>
    IReadOnlyList<DbusEndpoint> Endpoints(string bus);
}

/// <summary>
/// Reads the bus addresses from environment variables, as the D-Bus specification describes, and falls back to the standard sockets.
/// </summary>
/// <param name="environment">Reads an environment variable, or returns <see langword="null" />.</param>
internal sealed class DbusBusLocator(Func<string, string?> environment) : IDbusBusLocator
{
    private IReadOnlyList<DbusEndpoint> Parse(string addresses)
    {
        List<DbusEndpoint> result = [];
        foreach (string address in addresses.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            int colon = address.IndexOf(':', StringComparison.Ordinal);
            if (colon < 0 || address[..colon] != "unix")
            {
                continue;
            }

            Dictionary<string, string> pairs = [];
            foreach (string pair in address[(colon + 1)..].Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                int equals = pair.IndexOf('=', StringComparison.Ordinal);
                if (equals > 0)
                {
                    pairs[pair[..equals]] = Unescape(pair[(equals + 1)..]);
                }
            }

            if (pairs.TryGetValue("path", out string? path))
            {
                result.Add(new DbusEndpoint { Path = path });
            }
            else if (pairs.TryGetValue("abstract", out string? name))
            {
                result.Add(new DbusEndpoint { Path = name, IsAbstract = true });
            }
            else if (pairs.TryGetValue("runtime", out string? runtime) && runtime == "yes" && environment("XDG_RUNTIME_DIR") is { Length: > 0 } directory)
            {
                result.Add(new DbusEndpoint { Path = System.IO.Path.Combine(directory, "bus") });
            }
        }

        return result;
    }

    private string Unescape(string text)
    {
        StringBuilder builder = new();
        for (int index = 0; index < text.Length; index++)
        {
            if (text[index] == '%' && index + 2 < text.Length && int.TryParse(text.AsSpan(index + 1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int code))
            {
                builder.Append((char)code);
                index += 2;
            }
            else
            {
                builder.Append(text[index]);
            }
        }

        return builder.ToString();
    }

    /// <inheritdoc />
    public IReadOnlyList<DbusEndpoint> Endpoints(string bus)
    {
        if (bus.StartsWith("Address:", StringComparison.Ordinal))
        {
            return Parse(bus["Address:".Length..]);
        }

        if (bus == "System")
        {
            string? configured = environment("DBUS_SYSTEM_BUS_ADDRESS");
            return string.IsNullOrWhiteSpace(configured) ? [new DbusEndpoint { Path = "/var/run/dbus/system_bus_socket" }] : Parse(configured);
        }

        string? session = environment("DBUS_SESSION_BUS_ADDRESS");
        if (!string.IsNullOrWhiteSpace(session))
        {
            return Parse(session);
        }

        return environment("XDG_RUNTIME_DIR") is { Length: > 0 } runtime ? [new DbusEndpoint { Path = System.IO.Path.Combine(runtime, "bus") }] : [];
    }
}
