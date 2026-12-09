namespace Markwardt.ControlScript;

/// <summary>
/// The <c>DbusProxy</c> handle: remembers the bus, service, object and interface of repeated calls.
/// </summary>
/// <param name="bus">The bus name, <c>Session</c> or <c>System</c>.</param>
/// <param name="service">The service name.</param>
/// <param name="objectPath">The object path.</param>
/// <param name="interfaceName">The interface.</param>
internal sealed class DbusProxyValue(string bus, string service, string objectPath, string interfaceName) : HandleValue
{
    /// <summary>
    /// Gets the bus name.
    /// </summary>
    public string Bus { get; } = bus;

    /// <summary>
    /// Gets the service name.
    /// </summary>
    public string Service { get; } = service;

    /// <summary>
    /// Gets the object path.
    /// </summary>
    public string ObjectPath { get; } = objectPath;

    /// <summary>
    /// Gets the interface.
    /// </summary>
    public string Interface { get; } = interfaceName;

    /// <inheritdoc />
    public override string TypeName => "DbusProxy";
}
