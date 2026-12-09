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

/// <summary>
/// A console over a pair of text streams, such as the standard streams of the attached terminal.
/// </summary>
/// <param name="input">Standard input.</param>
/// <param name="error">Standard error.</param>
internal sealed class StreamConsole(TextReader input, TextWriter error) : IConsole
{
    private readonly SemaphoreSlim gate = new(1, 1);

    /// <inheritdoc />
    public bool IsAttached => true;

    /// <inheritdoc />
    public async ValueTask<string?> ReadLine(CancellationToken cancellation = default)
    {
        await gate.WaitAsync(cancellation);
        try
        {
            return await input.ReadLineAsync(cancellation);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <inheritdoc />
    public async ValueTask<string> ReadAll(CancellationToken cancellation = default)
    {
        await gate.WaitAsync(cancellation);
        try
        {
            return await input.ReadToEndAsync(cancellation);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <inheritdoc />
    public async ValueTask WriteError(string text, CancellationToken cancellation = default)
    {
        await gate.WaitAsync(cancellation);
        try
        {
            await error.WriteLineAsync(text.AsMemory(), cancellation);
            await error.FlushAsync(cancellation);
        }
        finally
        {
            gate.Release();
        }
    }
}
