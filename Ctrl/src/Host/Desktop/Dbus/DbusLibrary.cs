namespace Markwardt.ControlScript;

/// <summary>
/// The <c>Dbus</c> namespace and the <c>DbusProxy</c> handle.
/// </summary>
/// <param name="accessor">Finds the calling instance.</param>
/// <param name="transport">Sends calls and opens subscriptions.</param>
/// <param name="introspector">Finds the declared types of members.</param>
/// <param name="converter">Converts between script values and bus values.</param>
/// <param name="policy">Decides what needs <c>Shell</c> as well.</param>
internal sealed class DbusLibrary(IInstanceContextAccessor accessor, IDbusTransport transport, IDbusIntrospector introspector, IDbusConverter converter, IDbusPolicy policy) : IBuiltinLibrary
{
    private readonly string propertiesInterface = "org.freedesktop.DBus.Properties";

    private string Bus(BoundArguments arguments, int index)
        => arguments.Member(index, BuiltinEnumerations.Find("MessageBus")!).Name;

    private async ValueTask<ScriptValue> Guard(Func<ValueTask<ScriptValue>> work)
    {
        try
        {
            return await work();
        }
        catch (DbusException exception)
        {
            throw ScriptException.ProcessError(exception.Message, MapValue.Of([new("ErrorName", exception.ErrorName), new("Detail", exception.Detail)]));
        }
        catch (FormatException exception)
        {
            throw ScriptException.ProcessError($"org.freedesktop.DBus.Error.InvalidArgs: {exception.Message}");
        }
    }

    private async ValueTask Authorize(string bus, string? service, string? interfaceName, string? member, string operation, CancellationToken cancellation = default)
    {
        IPermissionGate gate = accessor.Current.Permissions;
        gate.Require("Dbus", operation);
        if (await policy.RequiresShell(bus, service, interfaceName, member, cancellation))
        {
            gate.Require("Shell", $"{operation} on {(bus == "System" ? "the system bus" : service ?? "this service")}");
        }
    }

    private string ValidName(string text, string what)
        => text.Length > 0 && !text.Contains('\0', StringComparison.Ordinal) ? text : throw ScriptException.ValueError($"The {what} must not be empty");

    private string ValidPath(string text)
        => text.IsObjectPath() ? text : throw ScriptException.ValueError($"'{text}' is not a valid D-Bus object path");

    private async ValueTask<DbusMemberInfo?> FindMember(string bus, string service, string path, string interfaceName, string member, Func<DbusInterfaceInfo, IReadOnlyList<DbusMemberInfo>> pick, CancellationToken cancellation)
    {
        try
        {
            IReadOnlyList<DbusInterfaceInfo> interfaces = await introspector.Describe(bus, service, path, cancellation);
            return interfaces.FirstOrDefault(candidate => candidate.Name == interfaceName) is { } found ? pick(found).FirstOrDefault(candidate => candidate.Name == member) : null;
        }
        catch (Exception exception) when (exception is DbusException or FormatException)
        {
            return null;
        }
    }

    private async ValueTask<ScriptValue> Call(string bus, string service, string path, string interfaceName, string member, IReadOnlyList<ScriptValue> arguments, string? signature, CancellationToken cancellation = default)
    {
        await Authorize(bus, service, interfaceName, member, "Calling a D-Bus method", cancellation);
        ValidName(service, "service");
        ValidPath(path);
        ValidName(interfaceName, "interface");
        ValidName(member, "member");
        string declared = signature ?? (await FindMember(bus, service, path, interfaceName, member, found => found.Methods, cancellation))?.Signature ?? (arguments.Count == 0 ? string.Empty : throw ScriptException.ValueError($"Cannot find the declared types of {interfaceName}.{member}; pass the signature argument"));
        IReadOnlyList<DbusValue> typed = converter.ToDbus(arguments, declared);
        IReadOnlyList<DbusValue> reply = await transport.Call(bus, new DbusCall { Destination = service, Path = path, Interface = interfaceName, Member = member, Arguments = typed }, cancellation);
        return converter.ToScript(reply);
    }

    private async ValueTask<ScriptValue> GetProperty(string bus, string service, string path, string interfaceName, string property, CancellationToken cancellation = default)
    {
        await Authorize(bus, service, interfaceName, property, "Reading a D-Bus property", cancellation);
        ValidName(service, "service");
        ValidPath(path);
        IReadOnlyList<DbusValue> reply = await transport.Call(bus, new DbusCall { Destination = service, Path = path, Interface = propertiesInterface, Member = "Get", Arguments = [DbusValue.String(interfaceName), DbusValue.String(property)] }, cancellation);
        return converter.ToScript(reply);
    }

    private async ValueTask<ScriptValue> SetProperty(string bus, string service, string path, string interfaceName, string property, ScriptValue value, CancellationToken cancellation = default)
    {
        await Authorize(bus, service, interfaceName, property, "Writing a D-Bus property", cancellation);
        ValidName(service, "service");
        ValidPath(path);
        DbusMemberInfo? declared = await FindMember(bus, service, path, interfaceName, property, found => found.Properties, cancellation);
        DbusValue typed = declared is { Signature.Length: > 0 } ? converter.ToDbus(value, declared.Signature) : converter.Infer(value);
        await transport.Call(bus, new DbusCall { Destination = service, Path = path, Interface = propertiesInterface, Member = "Set", Arguments = [DbusValue.String(interfaceName), DbusValue.String(property), DbusValue.Variant(typed)] }, cancellation);
        return NullValue.Instance;
    }

    private async ValueTask<ScriptValue> Subscribe(IInstanceContext context, string bus, string? service, string? path, string? interfaceName, string? member, CancellationToken cancellation = default)
    {
        if (service is null && path is null && interfaceName is null)
        {
            throw ScriptException.ValueError("Dbus.Subscribe needs at least a service, an object path or an interface");
        }

        await Authorize(bus, service, interfaceName, member, "Subscribing to D-Bus signals", cancellation);
        if (path is not null)
        {
            ValidPath(path);
        }

        IDbusSubscription subscription = await transport.Subscribe(bus, new DbusMatch { Sender = service, Path = path, Interface = interfaceName, Member = member }, cancellation);
        context.Resources.Track(subscription);
        Dictionary<string, bool> shellSenders = [];
        return new StreamHandle(
            async token =>
            {
                while (true)
                {
                    DbusMessage? message;
                    try
                    {
                        message = await subscription.Next(token);
                    }
                    catch (DbusException)
                    {
                        return null;
                    }

                    if (message is null)
                    {
                        return null;
                    }

                    if (service is null && message.Sender is { } sender)
                    {
                        if (!shellSenders.TryGetValue(sender, out bool sensitive))
                        {
                            sensitive = await policy.RequiresShell(bus, sender, null, null, token) && !context.Permissions.Has("Shell");
                            shellSenders[sender] = sensitive;
                        }

                        if (sensitive)
                        {
                            continue;
                        }
                    }

                    return DesktopRecords.DbusSignal.Create(
                        [new TextValue(message.Sender ?? string.Empty), new TextValue(message.Path ?? string.Empty), new TextValue(message.Interface ?? string.Empty), new TextValue(message.Member ?? string.Empty), message.Body.Count == 0 ? new ListValue() : ListValue.Of(message.Body.Select(converter.ToScript))],
                        []);
                }
            },
            async () =>
            {
                context.Resources.Release(subscription);
                await subscription.DisposeAsync();
            });
    }

    private ScriptValue Describe(IReadOnlyList<DbusInterfaceInfo> interfaces)
    {
        ScriptValue Members(IReadOnlyList<DbusMemberInfo> members)
            => ListValue.Of(members.Select(member => (ScriptValue)DesktopRecords.DbusMember.Create([new TextValue(member.Name), new TextValue(member.Signature)], [])));

        return ListValue.Of(interfaces.Select(item => (ScriptValue)DesktopRecords.DbusInterface.Create([new TextValue(item.Name), Members(item.Methods), Members(item.Properties), Members(item.Signals)], [])));
    }

    private async ValueTask<ScriptValue> ListServices(string bus, CancellationToken cancellation = default)
    {
        await Authorize(bus, null, null, null, "Listing D-Bus services", cancellation);
        IReadOnlyList<DbusValue> reply = await transport.Call(bus, new DbusCall { Destination = "org.freedesktop.DBus", Path = "/org/freedesktop/DBus", Interface = "org.freedesktop.DBus", Member = "ListNames" }, cancellation);
        List<string> names = [.. (reply.Count > 0 ? reply[0].Items : []).Select(item => (string)item.Scalar!).Where(name => !name.StartsWith(':'))];
        names.Sort(StringComparer.Ordinal);
        return ListValue.Of(names.Select(name => (ScriptValue)new TextValue(name)));
    }

    private ListValue Items(BoundArguments arguments, int index)
        => arguments.IsNull(index) ? new ListValue() : arguments.As<ListValue>(index);

    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        foreach (RecordType record in new[] { DesktopRecords.DbusSignal, DesktopRecords.DbusMember, DesktopRecords.DbusInterface })
        {
            if (registry.FindRecord(record.Name) is null)
            {
                registry.Register(record);
            }
        }

        string owner = "Dbus";
        registry.FunctionTaskSlot(owner, "Call(bus: MessageBus, service, objectPath, interface, member, arguments = [], signature = null)", "Calls a method and returns its result.", async (arguments, cancellation) =>
            await Guard(async () => await Call(Bus(arguments, 0), arguments.Text(1), arguments.Text(2), arguments.Text(3), arguments.Text(4), Items(arguments, 5).Items, arguments.OptionalText(6), cancellation)), true, "Dbus");
        registry.FunctionTaskSlot(owner, "GetProperty(bus: MessageBus, service, objectPath, interface, property)", "Reads a property.", async (arguments, cancellation) =>
            await Guard(async () => await GetProperty(Bus(arguments, 0), arguments.Text(1), arguments.Text(2), arguments.Text(3), arguments.Text(4), cancellation)), true, "Dbus");
        registry.FunctionTaskSlot(owner, "SetProperty(bus: MessageBus, service, objectPath, interface, property, value)", "Writes a property.", async (arguments, cancellation) =>
            await Guard(async () => await SetProperty(Bus(arguments, 0), arguments.Text(1), arguments.Text(2), arguments.Text(3), arguments.Text(4), arguments[5], cancellation)), true, "Dbus");
        registry.FunctionTaskSlot(owner, "Subscribe(bus: MessageBus, service = null, objectPath = null, interface = null, member = null)", "A Stream of DbusSignal records.", async (arguments, cancellation) =>
            await Guard(async () => await Subscribe(accessor.Current, Bus(arguments, 0), arguments.OptionalText(1), arguments.OptionalText(2), arguments.OptionalText(3), arguments.OptionalText(4), cancellation)), true, "Dbus");
        registry.FunctionTaskSlot(owner, "ListServices(bus: MessageBus)", "Names of the services on the bus.", async (arguments, cancellation) =>
            await Guard(async () => await ListServices(Bus(arguments, 0), cancellation)), true, "Dbus");
        registry.FunctionTaskSlot(owner, "Describe(bus: MessageBus, service, objectPath)", "The interfaces of an object as DbusInterface records.", async (arguments, cancellation) =>
            await Guard(async () =>
            {
                string bus = Bus(arguments, 0);
                await Authorize(bus, arguments.Text(1), null, null, "Describing a D-Bus object", cancellation);
                return Describe(await introspector.Describe(bus, arguments.Text(1), ValidPath(arguments.Text(2)), cancellation));
            }), true, "Dbus");
        registry.FunctionTaskSlot(owner, "Introspect(bus: MessageBus, service, objectPath)", "The introspection XML of an object.", async (arguments, cancellation) =>
            await Guard(async () =>
            {
                string bus = Bus(arguments, 0);
                await Authorize(bus, arguments.Text(1), null, null, "Introspecting a D-Bus object", cancellation);
                return new TextValue(await introspector.Xml(bus, arguments.Text(1), ValidPath(arguments.Text(2)), cancellation));
            }), true, "Dbus");
        registry.FunctionSlot(owner, "Proxy(bus: MessageBus, service, objectPath, interface)", "A DbusProxy that remembers the four coordinates.", arguments =>
        {
            accessor.Current.Permissions.Require("Dbus", "Creating a D-Bus proxy");
            return new DbusProxyValue(Bus(arguments, 0), ValidName(arguments.Text(1), "service"), ValidPath(arguments.Text(2)), ValidName(arguments.Text(3), "interface"));
        }, "Dbus");
        registry.MethodTaskSlot("DbusProxy", "Call(member, arguments = [])", "Calls a method of the proxy's interface.", async (arguments, cancellation) =>
        {
            DbusProxyValue proxy = arguments.Self<DbusProxyValue>();
            return await Guard(async () => await Call(proxy.Bus, proxy.Service, proxy.ObjectPath, proxy.Interface, arguments.Text(0), Items(arguments, 1).Items, null, cancellation));
        });
        registry.MethodTaskSlot("DbusProxy", "GetProperty(property)", "Reads a property of the proxy's interface.", async (arguments, cancellation) =>
        {
            DbusProxyValue proxy = arguments.Self<DbusProxyValue>();
            return await Guard(async () => await GetProperty(proxy.Bus, proxy.Service, proxy.ObjectPath, proxy.Interface, arguments.Text(0), cancellation));
        });
        registry.MethodTaskSlot("DbusProxy", "SetProperty(property, value)", "Writes a property of the proxy's interface.", async (arguments, cancellation) =>
        {
            DbusProxyValue proxy = arguments.Self<DbusProxyValue>();
            return await Guard(async () => await SetProperty(proxy.Bus, proxy.Service, proxy.ObjectPath, proxy.Interface, arguments.Text(0), arguments[1], cancellation));
        });
        registry.MethodTaskSlot("DbusProxy", "Subscribe(member = null)", "A Stream of the DbusSignal records of the proxy's object and interface.", async (arguments, cancellation) =>
        {
            DbusProxyValue proxy = arguments.Self<DbusProxyValue>();
            return await Guard(async () => await Subscribe(accessor.Current, proxy.Bus, proxy.Service, proxy.ObjectPath, proxy.Interface, arguments.OptionalText(0), cancellation));
        });
        registry.Property("DbusProxy", "Service", "The service name.", value => new TextValue(((DbusProxyValue)value).Service));
        registry.Property("DbusProxy", "ObjectPath", "The object path.", value => new TextValue(((DbusProxyValue)value).ObjectPath));
        registry.Property("DbusProxy", "Interface", "The interface name.", value => new TextValue(((DbusProxyValue)value).Interface));
    }
}
