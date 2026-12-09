namespace Markwardt.ControlScript;

/// <summary>
/// What a runtime is composed for.
/// </summary>
internal sealed record RuntimeHostOptions
{
    /// <summary>
    /// Gets the runtime name.
    /// </summary>
    public string RuntimeName { get; init; } = "default";

    /// <summary>
    /// Gets a value indicating whether windows render only offscreen.
    /// </summary>
    public bool Headless { get; init; }

    /// <summary>
    /// Gets the permissions a headless runtime may grant (<c>--allow</c>).
    /// </summary>
    public IReadOnlyList<string> Allow { get; init; } = [];

    /// <summary>
    /// Gets a replacement for the runtime folders.
    /// </summary>
    public IRuntimeFolders? Folders { get; init; }
}
