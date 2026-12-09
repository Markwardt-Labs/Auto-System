namespace Markwardt.ControlScript;

/// <summary>
/// Reads newline-terminated messages from a stream with a size limit.
/// </summary>
internal interface IIpcLineReader
{
    /// <summary>
    /// Reads the next message.
    /// </summary>
    /// <param name="cancellation">A token cancelling the read.</param>
    /// <returns>The message bytes without the newline, or null when the stream ended.</returns>
    /// <exception cref="IpcException">The message is longer than the limit.</exception>
    ValueTask<ReadOnlyMemory<byte>?> Read(CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class IpcLineReader(Stream stream, int maximumBytes) : IIpcLineReader
{
    private readonly byte[] buffer = new byte[16 * 1024];
    private readonly MemoryStream line = new();
    private int start;
    private int end;

    /// <inheritdoc />
    public async ValueTask<ReadOnlyMemory<byte>?> Read(CancellationToken cancellation = default)
    {
        while (true)
        {
            if (start < end)
            {
                int index = Array.IndexOf(buffer, (byte)'\n', start, end - start);
                int stop = index >= 0 ? index : end;
                line.Write(buffer, start, stop - start);
                start = index >= 0 ? index + 1 : end;
                if (line.Length > maximumBytes)
                {
                    throw new IpcException(IpcErrorCode.InvalidRequest, $"The message is longer than {maximumBytes} bytes", "ValueError");
                }

                if (index >= 0)
                {
                    byte[] result = line.ToArray();
                    line.SetLength(0);
                    return result;
                }
            }

            int read = await stream.ReadAsync(buffer, cancellation);
            if (read == 0)
            {
                return null;
            }

            start = 0;
            end = read;
        }
    }
}
