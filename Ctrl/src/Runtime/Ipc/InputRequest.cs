namespace Markwardt.ControlScript;

/// <summary>
/// A synthetic input action addressed to a window of an instance.
/// </summary>
internal sealed record InputRequest
{
    /// <summary>
    /// Gets the instance id or name.
    /// </summary>
    public required string Instance { get; init; }

    /// <summary>
    /// Gets the window name, or null for the current window.
    /// </summary>
    public string? Window { get; init; }

    /// <summary>
    /// Gets the action to perform.
    /// </summary>
    public required UiInputAction Action { get; init; }
}
