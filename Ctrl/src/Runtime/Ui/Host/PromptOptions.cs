namespace Markwardt.ControlScript;

/// <summary>
/// The settings of a text prompt.
/// </summary>
internal sealed record PromptOptions
{
    /// <summary>
    /// Gets the question.
    /// </summary>
    public required string Text { get; init; }

    /// <summary>
    /// Gets the title, or <see langword="null" />.
    /// </summary>
    public string? Title { get; init; }

    /// <summary>
    /// Gets the initial text.
    /// </summary>
    public string Initial { get; init; } = string.Empty;

    /// <summary>
    /// Gets the owning window, or <see langword="null" />.
    /// </summary>
    public IPlatformWindow? Parent { get; init; }
}
