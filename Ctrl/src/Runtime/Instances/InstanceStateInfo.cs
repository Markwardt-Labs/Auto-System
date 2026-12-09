namespace Markwardt.ControlScript;

/// <summary>
/// One state of a running instance as <c>ctrl inspect --state</c> prints it.
/// </summary>
internal sealed record InstanceStateInfo
{
    /// <summary>
    /// Gets the state name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the value as one line of text, or the mask for a <c>secret</c> state.
    /// </summary>
    public required string Value { get; init; }

    /// <summary>
    /// Gets whether the state is <c>secret</c>.
    /// </summary>
    public bool IsSecret { get; init; }
}
