namespace Markwardt.AutoSystem;

/// <summary>Remembers whether the user has seen the introduction slides that follow the first setup.</summary>
public interface ITourState
{
    /// <summary>Gets a value indicating whether the slides were shown and closed.</summary>
    bool Seen { get; }

    /// <summary>Records that the slides were shown and closed.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    Task MarkSeen(CancellationToken cancellation = default);
}

/// <inheritdoc />
public sealed class TourState(AutoSystemPaths paths) : ITourState
{
    /// <inheritdoc />
    public bool Seen => File.Exists(paths.TourFile);

    /// <inheritdoc />
    public async Task MarkSeen(CancellationToken cancellation = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(paths.TourFile)!);
        await File.WriteAllTextAsync(paths.TourFile, DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture), cancellation);
    }
}
