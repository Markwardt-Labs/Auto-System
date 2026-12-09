namespace Markwardt.ControlScript;

/// <summary>
/// How to start a runtime when none is running.
/// </summary>
internal sealed record RuntimeStart
{
    /// <summary>
    /// Gets a value indicating whether the runtime renders windows only offscreen.
    /// </summary>
    public bool Headless { get; init; }

    /// <summary>
    /// Gets the permissions a headless runtime is allowed to grant (<c>--allow</c>).
    /// </summary>
    public IReadOnlyList<string> Allow { get; init; } = [];
}
