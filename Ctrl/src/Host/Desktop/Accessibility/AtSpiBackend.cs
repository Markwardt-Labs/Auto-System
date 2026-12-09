namespace Markwardt.ControlScript;

/// <summary>
/// The accessibility backend over AT-SPI: finds the accessibility bus through the session bus, then reads and operates the registered applications with D-Bus calls on it.
/// </summary>
/// <param name="transport">Sends the calls.</param>
/// <param name="roles">Maps roles and states.</param>
/// <param name="ownProcessId">The id of this runtime's process, whose windows are hidden from scripts.</param>
internal sealed class AtSpiBackend(IDbusTransport transport, IAtSpiRoles roles, int ownProcessId) : IAccessibilityBackend
{
    private readonly string accessible = "org.a11y.atspi.Accessible";
    private readonly string properties = "org.freedesktop.DBus.Properties";
    private readonly int maximumNodes = 4000;
    private readonly int maximumDepth = 30;
    private readonly SemaphoreSlim gate = new(1, 1);
    private string? bus;

    /// <inheritdoc />
    public string? Reason { get; private set; }

    private async ValueTask<string> Bus(CancellationToken cancellation = default)
    {
        if (bus is not null)
        {
            return bus;
        }

        await gate.WaitAsync(cancellation);
        try
        {
            if (bus is null)
            {
                IReadOnlyList<DbusValue> reply = await transport.Call("Session", new DbusCall { Destination = "org.a11y.Bus", Path = "/org/a11y/bus", Interface = "org.a11y.Bus", Member = "GetAddress", Timeout = TimeSpan.FromSeconds(5) }, cancellation);
                string address = reply.Count > 0 ? (string?)reply[0].Scalar ?? string.Empty : string.Empty;
                bus = address.Length > 0 ? "Address:" + address : throw new DbusException("org.a11y.Bus.NoAddress", "The accessibility bus has no address");
            }

            return bus;
        }
        finally
        {
            gate.Release();
        }
    }

    private async ValueTask<IReadOnlyList<DbusValue>> Call(AccessibleRef element, string iface, string member, IReadOnlyList<DbusValue> arguments, CancellationToken cancellation = default)
    {
        string address = await Bus(cancellation);
        try
        {
            return await transport.Call(address, new DbusCall { Destination = element.Bus, Path = element.Path, Interface = iface, Member = member, Arguments = arguments, Timeout = TimeSpan.FromSeconds(8) }, cancellation);
        }
        catch (DbusException exception) when (exception.ErrorName is "org.freedesktop.DBus.Error.ServiceUnknown" or "org.freedesktop.DBus.Error.UnknownObject" or "org.freedesktop.DBus.Error.NoReply" or "org.freedesktop.DBus.Error.Disconnected" or "org.freedesktop.DBus.Error.UnknownMethod" or "org.freedesktop.DBus.Error.UnknownInterface")
        {
            throw ScriptException.NotFoundError($"The accessible element {element.Path} of {element.Bus} no longer exists ({exception.ErrorName})");
        }
    }

    private async ValueTask<DbusValue> Property(AccessibleRef element, string iface, string name, CancellationToken cancellation = default)
        => (await Call(element, properties, "Get", [DbusValue.String(iface), DbusValue.String(name)], cancellation))[0].Items[0];

    private AccessibleRef Reference(DbusValue pair)
        => new((string)pair.Items[0].Scalar!, (string)pair.Items[1].Scalar!);

    private async ValueTask<IReadOnlyList<AccessibleRef>> ChildRefs(AccessibleRef element, CancellationToken cancellation = default)
    {
        IReadOnlyList<DbusValue> reply = await Call(element, accessible, "GetChildren", [], cancellation);
        return reply.Count > 0 ? [.. reply[0].Items.Select(Reference).Where(child => child.Bus.Length > 0 && child.Path != "/org/a11y/atspi/null")] : [];
    }

    private async ValueTask<AccessibleInfo> Describe(AccessibleRef element, CancellationToken cancellation = default)
    {
        string name = (string?)(await Property(element, accessible, "Name", cancellation)).Scalar ?? string.Empty;
        uint role = (uint)(await Call(element, accessible, "GetRole", [], cancellation))[0].Scalar!;
        IReadOnlyList<uint> states = (await Call(element, accessible, "GetState", [], cancellation))[0].Items.Select(item => (uint)item.Scalar!).ToList();
        int x = 0;
        int y = 0;
        int width = 0;
        int height = 0;
        try
        {
            DbusValue extents = (await Call(element, "org.a11y.atspi.Component", "GetExtents", [DbusValue.UInt32(0)], cancellation))[0];
            x = (int)extents.Items[0].Scalar!;
            y = (int)extents.Items[1].Scalar!;
            width = (int)extents.Items[2].Scalar!;
            height = (int)extents.Items[3].Scalar!;
        }
        catch (ScriptException)
        {
        }

        return new AccessibleInfo
        {
            Reference = element,
            Name = name,
            Role = roles.Map(role),
            IsEnabled = roles.HasState(states, 8) || roles.HasState(states, 24),
            IsFocused = roles.HasState(states, 12),
            IsPassword = roles.IsPassword(role),
            X = x,
            Y = y,
            Width = width,
            Height = height,
        };
    }

    private async ValueTask<bool> IsOwn(string application, CancellationToken cancellation = default)
    {
        try
        {
            IReadOnlyList<DbusValue> reply = await transport.Call(await Bus(cancellation), new DbusCall { Destination = "org.freedesktop.DBus", Path = "/org/freedesktop/DBus", Interface = "org.freedesktop.DBus", Member = "GetConnectionUnixProcessID", Arguments = [DbusValue.String(application)] }, cancellation);
            return reply.Count > 0 && (uint)reply[0].Scalar! == (uint)ownProcessId;
        }
        catch (DbusException)
        {
            return false;
        }
    }

    private async ValueTask<List<(AccessibleRef Root, string Name)>> Roots(string? filter, CancellationToken cancellation = default)
    {
        AccessibleRef registry = new("org.a11y.atspi.Registry", "/org/a11y/atspi/accessible/root");
        List<(AccessibleRef, string)> result = [];
        foreach (AccessibleRef application in await ChildRefs(registry, cancellation))
        {
            if (await IsOwn(application.Bus, cancellation))
            {
                continue;
            }

            string name;
            try
            {
                name = (string?)(await Property(application, accessible, "Name", cancellation)).Scalar ?? string.Empty;
            }
            catch (ScriptException)
            {
                continue;
            }

            if (filter is null || name.Contains(filter, StringComparison.OrdinalIgnoreCase))
            {
                result.Add((application, name));
            }
        }

        return result;
    }

    private bool Matches(AccessibleInfo info, AccessibleQuery query)
        => (query.Role is null || info.Role == query.Role) && (query.Name is null || info.Name.Contains(query.Name, StringComparison.OrdinalIgnoreCase));

    /// <inheritdoc />
    public async ValueTask<bool> Probe(CancellationToken cancellation = default)
    {
        try
        {
            await ChildRefs(new AccessibleRef("org.a11y.atspi.Registry", "/org/a11y/atspi/accessible/root"), cancellation);
            return true;
        }
        catch (Exception exception) when (exception is DbusException or ScriptException)
        {
            Reason = exception is DbusException dbus ? $"the accessibility bus is not reachable ({dbus.Message})" : "the accessibility registry does not answer";
            return false;
        }
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<string>> Applications(CancellationToken cancellation = default)
        => [.. (await Roots(null, cancellation)).Select(root => root.Name).Where(name => name.Length > 0)];

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<AccessibleInfo>> Find(AccessibleQuery query, CancellationToken cancellation = default)
    {
        List<AccessibleRef> frontier = query.Root is null ? [.. (await Roots(query.Application, cancellation)).Select(root => root.Root)] : [query.Root];
        List<AccessibleInfo> found = [];
        HashSet<AccessibleRef> seen = [.. frontier];
        int visited = 0;
        bool skipRoot = query.Root is not null;
        for (int depth = 0; depth <= maximumDepth && frontier.Count > 0 && visited < maximumNodes; depth++)
        {
            List<AccessibleRef> next = [];
            foreach (AccessibleRef element in frontier)
            {
                visited++;
                if (!(skipRoot && depth == 0))
                {
                    AccessibleInfo info;
                    try
                    {
                        info = await Describe(element, cancellation);
                    }
                    catch (ScriptException)
                    {
                        continue;
                    }

                    if (Matches(info, query))
                    {
                        found.Add(info);
                        if (!query.All)
                        {
                            return found;
                        }
                    }
                }

                try
                {
                    foreach (AccessibleRef child in await ChildRefs(element, cancellation))
                    {
                        if (seen.Add(child))
                        {
                            next.Add(child);
                        }
                    }
                }
                catch (ScriptException)
                {
                }
            }

            frontier = next;
        }

        return found;
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<AccessibleInfo>> Children(AccessibleRef element, CancellationToken cancellation = default)
    {
        List<AccessibleInfo> children = [];
        foreach (AccessibleRef child in await ChildRefs(element, cancellation))
        {
            try
            {
                children.Add(await Describe(child, cancellation));
            }
            catch (ScriptException)
            {
            }
        }

        return children;
    }

    /// <inheritdoc />
    public async ValueTask<AccessibleInfo?> Parent(AccessibleRef element, CancellationToken cancellation = default)
    {
        DbusValue parent = await Property(element, accessible, "Parent", cancellation);
        AccessibleRef reference = Reference(parent);
        return reference.Path == "/org/a11y/atspi/null" || reference.Bus.Length == 0 || reference.Path == "/org/a11y/atspi/accessible/root" ? null : await Describe(reference, cancellation);
    }

    /// <inheritdoc />
    public async ValueTask<string> Text(AccessibleRef element, CancellationToken cancellation = default)
    {
        uint role = (uint)(await Call(element, accessible, "GetRole", [], cancellation))[0].Scalar!;
        if (roles.IsPassword(role))
        {
            return string.Empty;
        }

        try
        {
            int count = (int)(await Property(element, "org.a11y.atspi.Text", "CharacterCount", cancellation)).Scalar!;
            return count == 0 ? string.Empty : (string?)(await Call(element, "org.a11y.atspi.Text", "GetText", [DbusValue.Int32(0), DbusValue.Int32(count)], cancellation))[0].Scalar ?? string.Empty;
        }
        catch (ScriptException)
        {
            return string.Empty;
        }
    }

    /// <inheritdoc />
    public async ValueTask<double?> Value(AccessibleRef element, CancellationToken cancellation = default)
    {
        try
        {
            return (double)(await Property(element, "org.a11y.atspi.Value", "CurrentValue", cancellation)).Scalar!;
        }
        catch (ScriptException)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public async ValueTask Click(AccessibleRef element, CancellationToken cancellation = default)
    {
        bool done = (bool)(await Call(element, "org.a11y.atspi.Action", "DoAction", [DbusValue.Int32(0)], cancellation))[0].Scalar!;
        if (!done)
        {
            throw ScriptException.ProcessError("The element refused its default action");
        }
    }

    /// <inheritdoc />
    public ValueTask Toggle(AccessibleRef element, CancellationToken cancellation = default)
        => Click(element, cancellation);

    /// <inheritdoc />
    public async ValueTask Select(AccessibleRef element, CancellationToken cancellation = default)
    {
        AccessibleInfo? parent = await Parent(element, cancellation);
        if (parent is null)
        {
            throw ScriptException.ValueError("An application root cannot be selected");
        }

        int index = (int)(await Call(element, accessible, "GetIndexInParent", [], cancellation))[0].Scalar!;
        bool done = (bool)(await Call(parent.Reference, "org.a11y.atspi.Selection", "SelectChild", [DbusValue.Int32(index)], cancellation))[0].Scalar!;
        if (!done)
        {
            throw ScriptException.ProcessError("The parent refused the selection");
        }
    }

    /// <inheritdoc />
    public async ValueTask Focus(AccessibleRef element, CancellationToken cancellation = default)
    {
        bool done = (bool)(await Call(element, "org.a11y.atspi.Component", "GrabFocus", [], cancellation))[0].Scalar!;
        if (!done)
        {
            throw ScriptException.ProcessError("The element refused the focus");
        }
    }

    /// <inheritdoc />
    public async ValueTask SetText(AccessibleRef element, string text, CancellationToken cancellation = default)
    {
        uint role = (uint)(await Call(element, accessible, "GetRole", [], cancellation))[0].Scalar!;
        if (roles.IsPassword(role))
        {
            throw ScriptException.PermissionError("Password fields refuse SetText");
        }

        bool done = (bool)(await Call(element, "org.a11y.atspi.EditableText", "SetTextContents", [DbusValue.String(text)], cancellation))[0].Scalar!;
        if (!done)
        {
            throw ScriptException.ProcessError("The element refused the new text");
        }
    }
}
