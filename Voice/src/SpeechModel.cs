namespace Markwardt.AutoSystem.Voice;

/// <summary>The speech recognition model, which is fetched the first time it is needed.</summary>
internal interface ISpeechModel
{
    /// <summary>Gets the model file, downloading it when it is not there yet.</summary>
    /// <param name="status">Told when a download starts, so the user knows why it takes long.</param>
    /// <param name="cancellation">Cancels the download.</param>
    /// <returns>The path of the model.</returns>
    Task<string> Get(TextWriter status, CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="folder">Where the model is kept.</param>
/// <param name="download">Opens the model on the network.</param>
internal sealed class SpeechModel(string folder, Func<CancellationToken, Task<Stream>>? download = null) : ISpeechModel
{
    /// <inheritdoc />
    public async Task<string> Get(TextWriter status, CancellationToken cancellation = default)
    {
        string path = Path.Combine(folder, "ggml-base.bin");
        if (File.Exists(path))
        {
            return path;
        }

        await status.WriteLineAsync("Downloading the speech model (about 150 MB)...");
        await status.FlushAsync(cancellation);
        Directory.CreateDirectory(folder);
        string partial = path + $".{Environment.ProcessId}.part";
        try
        {
            await using (Stream source = await (download ?? Fetch)(cancellation))
            await using (FileStream target = File.Create(partial))
            {
                await source.CopyToAsync(target, cancellation);
            }

            File.Move(partial, path, true);
        }
        finally
        {
            File.Delete(partial);
        }

        return path;
    }

    private Task<Stream> Fetch(CancellationToken cancellation)
        => WhisperGgmlDownloader.Default.GetGgmlModelAsync(GgmlType.Base, cancellationToken: cancellation);
}
