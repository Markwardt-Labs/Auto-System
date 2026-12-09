namespace Markwardt.ControlScript;

/// <summary>
/// <c>ctrl shutdown</c>: stops all instances and the runtime.
/// </summary>
/// <param name="services">The CLI services.</param>
internal sealed class ShutdownCommand(ICliServices services) : ICommand
{
    private readonly TimeSpan wait = TimeSpan.FromSeconds(15);

    /// <inheritdoc />
    public CommandSpec Spec { get; } = new() { Name = "shutdown", Usage = "shutdown", Summary = "Stops all instances and the runtime", MaximumPositionals = 0 };

    /// <inheritdoc />
    public async ValueTask<int> Run(CommandInvocation invocation, CancellationToken cancellation = default)
    {
        await using IIpcClient? client = await services.Runtime.Optional(invocation, cancellation);
        if (client is null)
        {
            invocation.Output.WriteLine(invocation.Format == OutputFormat.Json ? new JsonObject { ["running"] = false }.ToJsonString() : $"the runtime '{invocation.Options.Runtime}' is not running");
            return (int)ExitCode.Success;
        }

        await client.Call("shutdown", null, cancellation);
        Task finished = await Task.WhenAny(client.Closed, Task.Delay(wait, cancellation));
        invocation.Output.WriteLine(invocation.Format == OutputFormat.Json ? new JsonObject { ["running"] = false }.ToJsonString() : finished == client.Closed ? "stopped" : "stopping");
        return (int)ExitCode.Success;
    }
}
