namespace Markwardt.ControlScript;

/// <summary>
/// The process environment as the command line sees it.
/// </summary>
internal interface ICommandEnvironment
{
    /// <summary>
    /// Gets the working directory.
    /// </summary>
    string WorkingDirectory { get; }

    /// <summary>
    /// Gets a value indicating whether a display server is reachable, as shown by <c>DISPLAY</c> or <c>WAYLAND_DISPLAY</c>.
    /// </summary>
    bool HasDisplay { get; }

    /// <summary>
    /// Reads an environment variable.
    /// </summary>
    /// <param name="name">The variable name.</param>
    /// <returns>The value, or null when unset or empty.</returns>
    string? Variable(string name);
}

/// <inheritdoc />
internal sealed class ProcessEnvironment : ICommandEnvironment
{
    /// <inheritdoc />
    public string WorkingDirectory => Directory.GetCurrentDirectory();

    /// <inheritdoc />
    public bool HasDisplay => Variable("DISPLAY") is not null || Variable("WAYLAND_DISPLAY") is not null;

    /// <inheritdoc />
    public string? Variable(string name)
        => Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? value : null;
}
