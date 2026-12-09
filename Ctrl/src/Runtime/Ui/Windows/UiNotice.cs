namespace Markwardt.ControlScript;

/// <summary>
/// A notice shown in the notice bar of a window until the user dismisses it.
/// </summary>
internal sealed record UiNotice
{
    /// <summary>
    /// Gets the number that identifies the notice in its window.
    /// </summary>
    public required int Identifier { get; init; }

    /// <summary>
    /// Gets what failed.
    /// </summary>
    public required string Source { get; init; }

    /// <summary>
    /// Gets the message.
    /// </summary>
    public required string Message { get; init; }

    /// <summary>
    /// Gets how many times the same failure happened while the notice was shown.
    /// </summary>
    public int Count { get; init; } = 1;
}
