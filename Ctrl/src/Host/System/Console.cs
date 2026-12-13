namespace Markwardt.ControlScript;

/// <summary>
/// The terminal that started a script with <c>ctrl &lt;file&gt;</c> or <c>ctrl run --attach</c>.
/// </summary>
internal interface IConsole
{
    /// <summary>
    /// Gets whether a terminal is attached.
    /// </summary>
    bool IsAttached { get; }

    /// <summary>
    /// Reads the next line of standard input.
    /// </summary>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>The line without its line ending, or <see langword="null" /> at the end of input or when no terminal is attached.</returns>
    ValueTask<string?> ReadLine(CancellationToken cancellation = default);

    /// <summary>
    /// Reads the rest of standard input.
    /// </summary>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>The text, empty when no terminal is attached.</returns>
    ValueTask<string> ReadAll(CancellationToken cancellation = default);

    /// <summary>
    /// Writes a line to standard error.
    /// </summary>
    /// <param name="text">The text without a line ending.</param>
    /// <param name="cancellation">Cancels the write.</param>
    /// <returns>A task completing when the line is written.</returns>
    ValueTask WriteError(string text, CancellationToken cancellation = default);
}

/// <summary>
/// The console of an instance that has no terminal: input is empty and error output is dropped.
/// </summary>
internal sealed class NullConsole : IConsole
{
    /// <inheritdoc />
    public bool IsAttached => false;

    /// <inheritdoc />
    public ValueTask<string?> ReadLine(CancellationToken cancellation = default)
        => ValueTask.FromResult<string?>(null);

    /// <inheritdoc />
    public ValueTask<string> ReadAll(CancellationToken cancellation = default)
        => ValueTask.FromResult(string.Empty);

    /// <inheritdoc />
    public ValueTask WriteError(string text, CancellationToken cancellation = default)
        => ValueTask.CompletedTask;
}
