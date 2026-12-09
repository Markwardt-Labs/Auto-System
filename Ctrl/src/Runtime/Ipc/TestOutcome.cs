namespace Markwardt.ControlScript;

/// <summary>
/// The result of one <c>test</c> entity.
/// </summary>
internal sealed record TestOutcome
{
    /// <summary>
    /// Gets the test name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets a value indicating whether the test passed.
    /// </summary>
    public required bool Passed { get; init; }

    /// <summary>
    /// Gets the assertion message of a failure.
    /// </summary>
    public string? Message { get; init; }

    /// <summary>
    /// Gets the kind of the error that failed the test, such as <c>AssertionError</c>, or <see langword="null" />.
    /// </summary>
    public string? Kind { get; init; }

    /// <summary>
    /// Gets the location of a failure as <c>file:line</c>.
    /// </summary>
    public string? Location { get; init; }

    /// <summary>
    /// Gets the path of the failure screenshot, if one was taken.
    /// </summary>
    public string? Screenshot { get; init; }

    /// <summary>
    /// Gets the paths of the failure screenshots, one per window that was open.
    /// </summary>
    public IReadOnlyList<string> Screenshots { get; init; } = [];

    /// <summary>
    /// Gets how long the test took in real time.
    /// </summary>
    public TimeSpan Duration { get; init; }
}
