namespace Markwardt.AutoSystem.Rescue;

/// <summary>What earlier rescue conversations found out and changed, so that the next one need not start from nothing.</summary>
internal interface IRepairNotes
{
    /// <summary>Reads the newest part of the notes.</summary>
    /// <param name="cancellation">Cancels the read.</param>
    /// <returns>The notes, empty when there are none.</returns>
    Task<string> Read(CancellationToken cancellation = default);

    /// <summary>Adds a dated line.</summary>
    /// <param name="text">What happened.</param>
    /// <param name="cancellation">Cancels the write.</param>
    Task Add(string text, CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class RepairNotes(RescuePaths paths, TimeProvider clock) : IRepairNotes
{
    private readonly int limit = 4000;

    /// <inheritdoc />
    public async Task<string> Read(CancellationToken cancellation = default)
    {
        if (!File.Exists(paths.Notes))
        {
            return "";
        }

        string text = (await File.ReadAllTextAsync(paths.Notes, cancellation)).Trim();
        if (text.Length <= limit)
        {
            return text;
        }

        string tail = text[^limit..];
        return tail[(tail.IndexOf('\n') + 1)..];
    }

    /// <inheritdoc />
    public async Task Add(string text, CancellationToken cancellation = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(paths.Notes)!);
        string date = clock.GetUtcNow().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string existing = File.Exists(paths.Notes) ? await File.ReadAllTextAsync(paths.Notes, cancellation) : "";
        string separator = existing.Length == 0 || existing.EndsWith('\n') ? "" : "\n";
        await File.AppendAllTextAsync(paths.Notes, $"{separator}- {date}: {text}\n", cancellation);
    }
}
