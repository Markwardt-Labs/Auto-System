namespace Markwardt.ControlScript;

/// <summary>
/// An interface of an introspected object.
/// </summary>
internal sealed record DbusInterfaceInfo
{
    /// <summary>
    /// Gets the interface name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the methods.
    /// </summary>
    public IReadOnlyList<DbusMemberInfo> Methods { get; init; } = [];

    /// <summary>
    /// Gets the properties.
    /// </summary>
    public IReadOnlyList<DbusMemberInfo> Properties { get; init; } = [];

    /// <summary>
    /// Gets the signals.
    /// </summary>
    public IReadOnlyList<DbusMemberInfo> Signals { get; init; } = [];
}
