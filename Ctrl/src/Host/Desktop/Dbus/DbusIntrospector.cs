namespace Markwardt.ControlScript;

/// <summary>
/// Reads what an object offers, so arguments can be converted to the declared types.
/// </summary>
internal interface IDbusIntrospector
{
    /// <summary>
    /// Fetches the introspection XML of an object.
    /// </summary>
    /// <param name="bus">The bus name.</param>
    /// <param name="service">The service name.</param>
    /// <param name="path">The object path.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>The raw XML text.</returns>
    ValueTask<string> Xml(string bus, string service, string path, CancellationToken cancellation = default);

    /// <summary>
    /// Describes the interfaces of an object, from a cache that expires after a short time.
    /// </summary>
    /// <param name="bus">The bus name.</param>
    /// <param name="service">The service name.</param>
    /// <param name="path">The object path.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>The interfaces.</returns>
    ValueTask<IReadOnlyList<DbusInterfaceInfo>> Describe(string bus, string service, string path, CancellationToken cancellation = default);

    /// <summary>
    /// Parses introspection XML.
    /// </summary>
    /// <param name="xml">The XML text.</param>
    /// <returns>The interfaces.</returns>
    /// <exception cref="FormatException">The text is not introspection XML.</exception>
    IReadOnlyList<DbusInterfaceInfo> Parse(string xml);
}

/// <inheritdoc />
/// <param name="transport">Sends the introspection calls.</param>
/// <param name="clock">Expires cached descriptions.</param>
internal sealed class DbusIntrospector(IDbusTransport transport, IClock clock) : IDbusIntrospector
{
    private readonly ConcurrentDictionary<string, (TimeSpan Time, IReadOnlyList<DbusInterfaceInfo> Interfaces)> cache = new();
    private readonly TimeSpan lifetime = TimeSpan.FromSeconds(20);

    private string Signature(XElement element, string wanted, string implied)
        => string.Concat(element.Elements("arg").Where(argument => ((string?)argument.Attribute("direction") ?? implied) == wanted).Select(argument => (string?)argument.Attribute("type") ?? string.Empty));

    private IReadOnlyList<DbusMemberInfo> Members(XElement element, string kind, string direction)
        => [.. element.Elements(kind).Select(member => new DbusMemberInfo
        {
            Name = (string?)member.Attribute("name") ?? string.Empty,
            Signature = kind == "property" ? (string?)member.Attribute("type") ?? string.Empty : Signature(member, direction, kind == "signal" ? "out" : "in"),
            OutSignature = kind == "method" ? Signature(member, "out", "in") : string.Empty,
            Access = kind == "property" ? (string?)member.Attribute("access") ?? string.Empty : string.Empty,
        })];

    /// <inheritdoc />
    public async ValueTask<string> Xml(string bus, string service, string path, CancellationToken cancellation = default)
    {
        IReadOnlyList<DbusValue> reply = await transport.Call(bus, new DbusCall { Destination = service, Path = path, Interface = "org.freedesktop.DBus.Introspectable", Member = "Introspect" }, cancellation);
        return reply.Count == 1 && reply[0].Signature == "s" ? (string?)reply[0].Scalar ?? string.Empty : throw new DbusException("org.freedesktop.DBus.Error.InvalidSignature", "Introspect did not return text");
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<DbusInterfaceInfo>> Describe(string bus, string service, string path, CancellationToken cancellation = default)
    {
        string key = $"{bus}\n{service}\n{path}";
        if (cache.TryGetValue(key, out (TimeSpan Time, IReadOnlyList<DbusInterfaceInfo> Interfaces) hit) && clock.Monotonic - hit.Time < lifetime)
        {
            return hit.Interfaces;
        }

        IReadOnlyList<DbusInterfaceInfo> parsed = Parse(await Xml(bus, service, path, cancellation));
        cache[key] = (clock.Monotonic, parsed);
        return parsed;
    }

    /// <inheritdoc />
    public IReadOnlyList<DbusInterfaceInfo> Parse(string xml)
    {
        XDocument document;
        try
        {
            using StringReader text = new(xml);
            using System.Xml.XmlReader reader = System.Xml.XmlReader.Create(text, new System.Xml.XmlReaderSettings { DtdProcessing = System.Xml.DtdProcessing.Ignore, XmlResolver = null });
            document = XDocument.Load(reader);
        }
        catch (System.Xml.XmlException exception)
        {
            throw new FormatException($"The introspection data is not valid XML: {exception.Message}");
        }

        if (document.Root is not { Name.LocalName: "node" } root)
        {
            throw new FormatException("The introspection data has no node element");
        }

        return [.. root.Elements("interface").Select(element => new DbusInterfaceInfo
        {
            Name = (string?)element.Attribute("name") ?? string.Empty,
            Methods = Members(element, "method", "in"),
            Properties = Members(element, "property", "in"),
            Signals = Members(element, "signal", "out"),
        })];
    }
}
