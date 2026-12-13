namespace Markwardt.ControlScript;

/// <summary>
/// Everything needed to start an instance of a script file.
/// </summary>
internal sealed record StartRequest
{
    /// <summary>
    /// Gets what is told the identifier of a new instance before any of its code runs, so that what it logs while starting can be followed.
    /// </summary>
    public Action<string>? Beginning { get; init; }

    /// <summary>
    /// Gets the entry file, absolute or relative to <see cref="WorkingDirectory"/>.
    /// </summary>
    public required string File { get; init; }

    /// <summary>
    /// Gets the strings the instance is started with: the global <c>arguments</c> that <c>Main</c> parameters are bound from.
    /// </summary>
    public IReadOnlyList<string> Arguments { get; init; } = [];

    /// <summary>
    /// Gets the instance name, or <see langword="null" /> for the application name or the file name.
    /// </summary>
    public string? Name { get; init; }

    /// <summary>
    /// Gets whether the instance's windows render only to offscreen surfaces, whatever the runtime does by default.
    /// </summary>
    public bool Headless { get; init; }

    /// <summary>
    /// Gets the permissions the instance may never exceed (a parent's effective permissions), or <see langword="null" /> for no ceiling.
    /// </summary>
    public IReadOnlySet<string>? Ceiling { get; init; }

    /// <summary>
    /// Gets the permissions a headless runtime keeps denied unless they are listed here (<c>--allow</c>).
    /// </summary>
    public IReadOnlySet<string>? Allow { get; init; }

    /// <summary>
    /// Gets the instance that starts this one, which stops it when the parent stops unless <see cref="Detached"/>.
    /// </summary>
    public IInstance? Parent { get; init; }

    /// <summary>
    /// Gets whether the instance outlives its parent.
    /// </summary>
    public bool Detached { get; init; }

    /// <summary>
    /// Gets who asked for the instance: <c>cli</c>, <c>script</c> or a free description, shown in listings.
    /// </summary>
    public string StartedBy { get; init; } = "cli";

    /// <summary>
    /// Gets the terminal attached to the instance, or <see langword="null" /> for none.
    /// </summary>
    public IConsole? Console { get; init; }

    /// <summary>
    /// Gets the directory relative paths resolve against, or <see langword="null" /> for the directory of the file.
    /// </summary>
    public string? WorkingDirectory { get; init; }

    /// <summary>
    /// Gets how many times an instance that ends as failed is started again.
    /// </summary>
    public int MaximumRestarts { get; init; }

    /// <summary>
    /// Gets the wait before such a restart.
    /// </summary>
    public TimeSpan RestartDelay { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Gets whether the instance runs for the test runner: <c>Runtime.IsTest</c> is true, <c>Main</c> does not run and <c>on Prepare</c> handlers run first.
    /// </summary>
    public bool IsTest { get; init; }

    /// <summary>
    /// Gets the session of the test the instance runs for, which carries the virtual clock and the folders and enables <c>Automation</c>, or <see langword="null" />.
    /// </summary>
    public ITestSession? Test { get; init; }
}
