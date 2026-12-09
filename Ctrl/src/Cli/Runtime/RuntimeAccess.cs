namespace Markwardt.ControlScript;

/// <summary>
/// Opens connections to the runtime for the commands, applying the rules for starting one.
/// </summary>
internal interface IRuntimeAccess
{
    /// <summary>
    /// Connects to the runtime, starting a detached one when none is listening. The runtime is headless when <c>--headless</c> is given or no display is reachable.
    /// </summary>
    /// <param name="invocation">The running command.</param>
    /// <param name="cancellation">A token cancelling the connect.</param>
    /// <returns>A connected client.</returns>
    ValueTask<IIpcClient> Start(CommandInvocation invocation, CancellationToken cancellation = default);

    /// <summary>
    /// Connects to a runtime that must already be running.
    /// </summary>
    /// <param name="invocation">The running command.</param>
    /// <param name="cancellation">A token cancelling the connect.</param>
    /// <returns>A connected client.</returns>
    /// <exception cref="RuntimeUnreachableException">No runtime of that name is running.</exception>
    ValueTask<IIpcClient> Existing(CommandInvocation invocation, CancellationToken cancellation = default);

    /// <summary>
    /// Connects to a runtime if one is running.
    /// </summary>
    /// <param name="invocation">The running command.</param>
    /// <param name="cancellation">A token cancelling the connect.</param>
    /// <returns>A connected client, or null.</returns>
    ValueTask<IIpcClient?> Optional(CommandInvocation invocation, CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class RuntimeAccess(ICliServices services) : IRuntimeAccess
{
    /// <inheritdoc />
    public async ValueTask<IIpcClient> Start(CommandInvocation invocation, CancellationToken cancellation = default)
    {
        RuntimeStart start = new()
        {
            Headless = invocation.Arguments.Has("headless") || !services.Environment.HasDisplay,
            Allow = [.. invocation.Arguments.Values("allow").SelectMany(value => value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))],
        };
        return await services.Connector.Connect(invocation.Options.Runtime, start, cancellation);
    }

    /// <inheritdoc />
    public async ValueTask<IIpcClient> Existing(CommandInvocation invocation, CancellationToken cancellation = default)
        => await Optional(invocation, cancellation) ?? throw new RuntimeUnreachableException($"No '{invocation.Options.Runtime}' runtime is running; start one with ctrl daemon --runtime {invocation.Options.Runtime}");

    /// <inheritdoc />
    public ValueTask<IIpcClient?> Optional(CommandInvocation invocation, CancellationToken cancellation = default)
        => services.Connector.TryConnect(invocation.Options.Runtime, cancellation);
}
