namespace Markwardt.ControlScript;

/// <summary>
/// Reads text files for the commands.
/// </summary>
internal interface ITextFiles
{
    /// <summary>
    /// Reads a UTF-8 text file without its byte order mark.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <param name="cancellation">A token cancelling the read.</param>
    /// <returns>The text, or null when the file cannot be read.</returns>
    ValueTask<string?> ReadText(string path, CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class TextFiles : ITextFiles
{
    /// <inheritdoc />
    public async ValueTask<string?> ReadText(string path, CancellationToken cancellation = default)
    {
        try
        {
            return (await File.ReadAllTextAsync(path, new UTF8Encoding(false), cancellation)).TrimStart('﻿');
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
