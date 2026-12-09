namespace Markwardt.ControlScript;

/// <summary>
/// The result of running the tests of one file.
/// </summary>
internal sealed record TestReport
{
    /// <summary>
    /// Gets the absolute path of the file.
    /// </summary>
    public required string File { get; init; }

    /// <summary>
    /// Gets one outcome per test that ran, in declaration order.
    /// </summary>
    public required IReadOnlyList<TestOutcome> Results { get; init; }

    /// <summary>
    /// Gets how long the run took.
    /// </summary>
    public TimeSpan Duration { get; init; }

    /// <summary>
    /// Gets whether every test passed.
    /// </summary>
    public bool Passed => Results.All(result => result.Passed);

    /// <summary>
    /// Gets the number of tests that failed.
    /// </summary>
    public int Failed => Results.Count(result => !result.Passed);
}
