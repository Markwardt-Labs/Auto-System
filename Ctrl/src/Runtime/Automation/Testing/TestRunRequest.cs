namespace Markwardt.ControlScript;

/// <summary>
/// What <see cref="ITestRunner"/> runs.
/// </summary>
internal sealed record TestRunRequest
{
    /// <summary>
    /// Gets the path of the file whose <c>test</c> entities run.
    /// </summary>
    public required string File { get; init; }

    /// <summary>
    /// Gets the filter on test names, or <see langword="null" /> to run every test. A test whose name equals the filter exactly runs alone; otherwise the tests whose name contains it (ignoring case) run, and <c>*</c> in the filter matches any text.
    /// </summary>
    public string? Filter { get; init; }

    /// <summary>
    /// Gets whether tests may reach the real machine instead of failing with <c>PermissionError</c> unless stubbed.
    /// </summary>
    public bool Live { get; init; }

    /// <summary>
    /// Gets the real time one test may take.
    /// </summary>
    public TimeSpan WallTimeout { get; init; } = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Gets the virtual time one test may move its clock.
    /// </summary>
    public TimeSpan VirtualTimeout { get; init; } = TimeSpan.FromHours(24);

    /// <summary>
    /// Gets the folder that receives failure screenshots, or <see langword="null" /> for a folder of the test runner's default location.
    /// </summary>
    public string? ScreenshotDirectory { get; init; }

    /// <summary>
    /// Gets the working directory of the tests, or <see langword="null" /> for the folder of the file.
    /// </summary>
    public string? WorkingDirectory { get; init; }
}
