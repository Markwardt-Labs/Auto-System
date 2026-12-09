namespace Markwardt.ControlScript;

/// <summary>
/// One parameter of a function that a stub replaces, as far as the stub needs to know it.
/// </summary>
internal sealed record StubParameter
{
    /// <summary>
    /// Gets the parameter name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets whether the parameter collects the remaining positional arguments (<c>...name</c>).
    /// </summary>
    public bool IsRest { get; init; }

    /// <summary>
    /// Gets whether the parameter collects arbitrary named arguments (<c>**name</c>), which a stub does not receive.
    /// </summary>
    public bool IsCollector { get; init; }
}
