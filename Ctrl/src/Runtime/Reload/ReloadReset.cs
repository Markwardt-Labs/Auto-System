namespace Markwardt.ControlScript;

/// <summary>
/// A state that a reload reset to its initializer.
/// </summary>
internal sealed record ReloadReset
{
    /// <summary>
    /// Gets the state name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets why the old value could not be kept.
    /// </summary>
    public required string Reason { get; init; }
}
