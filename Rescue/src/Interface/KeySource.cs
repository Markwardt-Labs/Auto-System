namespace Markwardt.AutoSystem.Rescue;

/// <summary>The keyboard and size of the terminal the app runs in.</summary>
internal interface IKeySource
{
    /// <summary>Gets the number of columns.</summary>
    int Width { get; }

    /// <summary>Takes the next key that was pressed, without waiting for one.</summary>
    ConsoleKeyInfo? Poll();
}

/// <inheritdoc />
internal sealed class KeySource : IKeySource
{
    /// <inheritdoc />
    public int Width => Console.WindowWidth > 0 ? Console.WindowWidth : 80;

    /// <inheritdoc />
    public ConsoleKeyInfo? Poll()
        => Console.KeyAvailable ? Console.ReadKey(true) : null;
}
