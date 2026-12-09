namespace Markwardt.ControlScript;

/// <summary>
/// The bounds that keep building a window finite. Building runs without yielding, so neither a stop request nor the
/// <c>MaximumMemory</c> check can interrupt a component that contains itself; only these limits end it.
/// </summary>
internal sealed record BuildLimits
{
    /// <summary>
    /// Gets the key in <see cref="Exception.Data"/> that marks the error of a limit. Such an error is not contained in a
    /// placeholder where it happens but ends the whole build, because every sibling still to be built would fail too.
    /// </summary>
    public static string Marker { get; } = "ctrl.buildLimit";

    /// <summary>
    /// Gets how many components may be nested inside one another.
    /// </summary>
    public int MaximumComponentDepth { get; init; } = 200;

    /// <summary>
    /// Gets how many widgets and component usages one window may hold at a time.
    /// </summary>
    public int MaximumElements { get; init; } = 20_000;

    /// <summary>
    /// Creates the error of a limit.
    /// </summary>
    /// <param name="message">What was exceeded and how to fix it.</param>
    /// <returns>The marked error.</returns>
    public ScriptException Exceeded(string message)
    {
        ScriptException exception = ScriptException.StackError(message);
        exception.Data[Marker] = true;
        return exception;
    }
}
