namespace Markwardt.ControlScript;

/// <summary>
/// Everything a host function needs to know about the instance calling it.
/// </summary>
internal interface IInstanceContext
{
    /// <summary>
    /// Gets the instance identifier, recorded as the writer of store changes and log entries.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Gets the directory relative paths resolve against.
    /// </summary>
    string WorkingDirectory { get; }

    /// <summary>
    /// Gets the name that names the instance's own area of the data store.
    /// </summary>
    string ApplicationName { get; }

    /// <summary>
    /// Gets whether the instance runs under a test that may not reach the real machine.
    /// </summary>
    bool IsIsolated { get; }

    /// <summary>
    /// Gets the instance's environment variables.
    /// </summary>
    IInstanceEnvironment Environment { get; }

    /// <summary>
    /// Gets the scope that stops the instance's child processes.
    /// </summary>
    IChildProcessScope Children { get; }

    /// <summary>
    /// Gets the scope that releases the instance's other resources.
    /// </summary>
    IResourceScope Resources { get; }

    /// <summary>
    /// Gets the terminal the instance's <c>Console</c> functions use.
    /// </summary>
    IConsole Console { get; }

    /// <summary>
    /// Ends the instance's hold on the machine: terminates its child processes (killing those that ignore it after two seconds), then releases its other resources.
    /// </summary>
    /// <returns>A task completing when everything is released.</returns>
    ValueTask Stop();

    /// <summary>
    /// Refuses, in an isolated instance, an operation that reaches the real machine, so that a test cannot disturb it by accident.
    /// </summary>
    /// <param name="operation">What the caller is doing, for the message.</param>
    /// <exception cref="ScriptException">A <c>PermissionError</c> in an isolated instance.</exception>
    void RequireMachine(string operation);
}

/// <summary>
/// The default instance context, a plain bundle of the instance's services.
/// </summary>
/// <param name="name">The instance identifier.</param>
/// <param name="workingDirectory">The working directory.</param>
/// <param name="environment">The environment.</param>
/// <param name="children">The child process scope.</param>
/// <param name="resources">The resource scope.</param>
/// <param name="console">The terminal, or <see langword="null" /> for none.</param>
/// <param name="applicationName">The name of the instance's own area of the data store.</param>
/// <param name="isolated">Whether the instance may not reach the real machine.</param>
internal sealed class InstanceContext(string name, string workingDirectory, IInstanceEnvironment environment, IChildProcessScope children, IResourceScope resources, IConsole? console = null, string applicationName = "", bool isolated = false) : IInstanceContext
{
    /// <inheritdoc />
    public string Name { get; } = name;

    /// <inheritdoc />
    public string WorkingDirectory { get; } = workingDirectory;

    /// <inheritdoc />
    public string ApplicationName { get; } = applicationName;

    /// <inheritdoc />
    public bool IsIsolated { get; } = isolated;

    /// <inheritdoc />
    public IInstanceEnvironment Environment { get; } = environment;

    /// <inheritdoc />
    public IChildProcessScope Children { get; } = children;

    /// <inheritdoc />
    public IResourceScope Resources { get; } = resources;

    /// <inheritdoc />
    public IConsole Console { get; } = console ?? new NullConsole();

    /// <inheritdoc />
    public async ValueTask Stop()
    {
        await Children.StopAll();
        await Resources.DisposeAll();
    }

    /// <inheritdoc />
    public void RequireMachine(string operation)
    {
        if (IsIsolated)
        {
            throw ScriptException.PermissionError($"{operation} reaches the real machine, which a test may only do through a stub or with ctrl test --live");
        }
    }
}
