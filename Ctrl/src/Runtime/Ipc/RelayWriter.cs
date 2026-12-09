namespace Markwardt.ControlScript;

/// <summary>
/// A text writer that hands everything written to it on as pieces of text, none longer than a protocol message can carry.
/// </summary>
/// <param name="send">Takes each piece, in the order written.</param>
internal sealed class RelayWriter(Action<string> send) : TextWriter
{
    private readonly int maximumPiece = 256 * 1024;

    /// <inheritdoc />
    public override Encoding Encoding => Encoding.UTF8;

    /// <inheritdoc />
    public override void Write(char value)
        => Write(value.ToString());

    /// <inheritdoc />
    public override void Write(string? value)
    {
        for (int start = 0; start < (value?.Length ?? 0); start += maximumPiece)
        {
            send(value!.Substring(start, Math.Min(maximumPiece, value.Length - start)));
        }
    }

    /// <inheritdoc />
    public override void WriteLine(string? value)
        => Write(value + NewLine);

    /// <inheritdoc />
    public override Task WriteLineAsync(ReadOnlyMemory<char> buffer, CancellationToken cancellationToken = default)
    {
        WriteLine(buffer.ToString());
        return Task.CompletedTask;
    }
}
