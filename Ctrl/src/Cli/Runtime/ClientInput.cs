namespace Markwardt.ControlScript;

/// <summary>
/// Reads the command's standard input a piece at a time, for the console of the program it runs.
/// </summary>
internal interface IClientInput
{
    /// <summary>
    /// Reads the next piece: whatever a pipe or file has ready, or the next line typed at a terminal. It blocks until there is something.
    /// </summary>
    /// <returns>The text, which may be empty when a character is only partly there, and whether the input ended. Input that cannot be read has ended.</returns>
    (string Text, bool End) Read();
}

/// <summary>
/// The default client input.
/// </summary>
/// <param name="streams">The command's streams.</param>
internal sealed class ClientInput(CommandStreams streams) : IClientInput
{
    private readonly byte[] bytes = new byte[64 * 1024];
    private Decoder? decoder;

    /// <inheritdoc />
    public (string Text, bool End) Read()
    {
        try
        {
            return Next();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ObjectDisposedException or InvalidOperationException)
        {
            // Whoever waits for the input would otherwise wait for good.
            return (string.Empty, true);
        }
    }

    private (string Text, bool End) Next()
    {
        if (streams.InputBytes is not { } stream)
        {
            // A terminal is read by the line: reading a block of characters from one would wait until the block is full.
            string? line = streams.Input.ReadLine();
            return line is null ? (string.Empty, true) : (line + "\n", false);
        }

        decoder ??= streams.InputEncoding.GetDecoder();
        int read = stream.Read(bytes);
        char[] characters = new char[streams.InputEncoding.GetMaxCharCount(read)];
        int count = decoder.GetChars(bytes, 0, read, characters, 0, read == 0);
        return (new string(characters, 0, count), read == 0);
    }
}
