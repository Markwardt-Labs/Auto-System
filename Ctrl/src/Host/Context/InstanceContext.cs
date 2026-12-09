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
    /// Gets the permission gate of the instance.
    /// </summary>
    IPermissionGate Permissions { get; }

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
}

/// <summary>
/// The default instance context, a plain bundle of the instance's services.
/// </summary>
/// <param name="name">The instance identifier.</param>
/// <param name="workingDirectory">The working directory.</param>
/// <param name="permissions">The permission gate.</param>
/// <param name="environment">The environment.</param>
/// <param name="children">The child process scope.</param>
/// <param name="resources">The resource scope.</param>
/// <param name="console">The terminal, or <see langword="null" /> for none.</param>
internal sealed class InstanceContext(string name, string workingDirectory, IPermissionGate permissions, IInstanceEnvironment environment, IChildProcessScope children, IResourceScope resources, IConsole? console = null) : IInstanceContext
{
    /// <inheritdoc />
    public string Name { get; } = name;

    /// <inheritdoc />
    public string WorkingDirectory { get; } = workingDirectory;

    /// <inheritdoc />
    public IPermissionGate Permissions { get; } = permissions;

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
}
