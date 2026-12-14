namespace Markwardt.AutoSystem.Voice;

/// <summary>Turns speech into text on this computer.</summary>
internal interface ITranscriber
{
    /// <summary>Writes down what was said.</summary>
    /// <param name="model">The path of the speech model.</param>
    /// <param name="samples">16 kHz mono samples from -1 to 1.</param>
    /// <param name="cancellation">Cancels the work.</param>
    /// <returns>The text, empty when nothing was understood.</returns>
    Task<string> Transcribe(string model, ReadOnlyMemory<float> samples, CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class Transcriber : ITranscriber
{
    /// <inheritdoc />
    public async Task<string> Transcribe(string model, ReadOnlyMemory<float> samples, CancellationToken cancellation = default)
    {
        using WhisperFactory factory = WhisperFactory.FromPath(model);
        await using WhisperProcessor processor = factory.CreateBuilder().WithLanguage("auto").WithThreads(Math.Max(1, Environment.ProcessorCount / 2)).Build();
        StringBuilder text = new();
        await foreach (SegmentData segment in processor.ProcessAsync(samples, cancellation))
        {
            // The model names what is not speech in brackets, such as [BLANK_AUDIO].
            string part = segment.Text.Trim();
            if (part.Length > 0 && !(part.StartsWith('[') && part.EndsWith(']')) && !(part.StartsWith('(') && part.EndsWith(')')))
            {
                text.Append(part).Append(' ');
            }
        }

        return text.ToString().Trim();
    }
}
