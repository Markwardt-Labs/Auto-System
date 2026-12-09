namespace Markwardt.ControlScript;

/// <summary>
/// The result of running <c>Main</c> with the command line arguments of an instance.
/// </summary>
internal sealed record MainResult
{
    /// <summary>
    /// Gets how <c>Main</c> ended.
    /// </summary>
    public required MainOutcome Outcome { get; init; }

    /// <summary>
    /// Gets the exit code: the returned <c>Integer</c> or <c>ExitCode</c> member, the code given to <c>Exit</c>, 64 for a usage error, or 0.
    /// </summary>
    public int ExitCode { get; init; }

    /// <summary>
    /// Gets the value <c>Main</c> returned when it is not an exit code, which becomes the instance result.
    /// </summary>
    public ScriptValue Result { get; init; } = NullValue.Instance;

    /// <summary>
    /// Gets the generated usage text for <see cref="MainOutcome.Help"/> and <see cref="MainOutcome.UsageError"/>.
    /// </summary>
    public string? UsageText { get; init; }

    /// <summary>
    /// Gets what was wrong with the arguments for <see cref="MainOutcome.UsageError"/>.
    /// </summary>
    public string? ErrorMessage { get; init; }
}
