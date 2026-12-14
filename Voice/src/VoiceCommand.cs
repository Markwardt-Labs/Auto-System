namespace Markwardt.AutoSystem.Voice;

/// <summary>The command line of <c>auto-voice</c>.</summary>
internal interface IVoiceCommand
{
    /// <summary>Records until a line arrives on the input or it ends, then prints what was said.</summary>
    /// <param name="arguments"><c>listen -- recorder arguments...</c></param>
    /// <param name="input">Says when to stop.</param>
    /// <param name="output">Receives the text.</param>
    /// <param name="error">Receives what the user should know meanwhile, and what went wrong.</param>
    /// <param name="cancellation">Gives up.</param>
    /// <returns>The exit code.</returns>
    Task<int> Run(IReadOnlyList<string> arguments, TextReader input, TextWriter output, TextWriter error, CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="recorder">Records the sound.</param>
/// <param name="recording">Reads what was recorded.</param>
/// <param name="model">The speech model.</param>
/// <param name="transcriber">Writes down the speech.</param>
internal sealed class VoiceCommand(IRecorder recorder, IRecording recording, ISpeechModel model, ITranscriber transcriber) : IVoiceCommand
{
    /// <inheritdoc />
    public async Task<int> Run(IReadOnlyList<string> arguments, TextReader input, TextWriter output, TextWriter error, CancellationToken cancellation = default)
    {
        if (arguments is not ["listen", "--", _, ..])
        {
            await error.WriteLineAsync("usage: auto-voice listen -- recorder [arguments...]");
            return 2;
        }

        using CancellationTokenSource fetching = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        Task<string>? path = null;
        try
        {
            Task stop = Task.Run(input.ReadLine, cancellation);
            // The model is fetched while the user speaks.
            path = model.Get(error, fetching.Token);
            float[] samples = recording.Samples(await recorder.Record([.. arguments.Skip(2)], stop, cancellation));
            // Less than a third of a second is a key held by mistake.
            if (samples.Length < 5000)
            {
                await path;
                return 0;
            }

            await output.WriteLineAsync(await transcriber.Transcribe(await path, samples, cancellation));
            return 0;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            await error.WriteLineAsync($"Speech could not be written down: {exception.Message}");
            return 1;
        }
        finally
        {
            // Not left behind when the program ends, or a partly fetched model stays on the disk.
            if (path is { IsCompleted: false })
            {
                await fetching.CancelAsync();
                await path.ContinueWith(_ => { }, TaskScheduler.Default);
            }
        }
    }
}
