namespace Markwardt.ControlScript;

/// <summary>
/// <c>ctrl daemon</c>: starts the runtime, detached unless <c>--foreground</c> is given.
/// </summary>
/// <param name="services">The CLI services.</param>
/// <param name="version">The runtime version.</param>
internal sealed class DaemonCommand(ICliServices services, string version) : ICommand
{
    /// <inheritdoc />
    public CommandSpec Spec { get; } = new()
    {
        Name = "daemon",
        Usage = "daemon [--foreground] [--headless]",
        Summary = "Starts the runtime; --headless renders windows only offscreen",
        MaximumPositionals = 0,
        Flags =
        [
            new() { Name = "foreground", Description = "run in this process instead of detaching" },
            new() { Name = "headless", Description = "render windows only offscreen" },
        ],
    };

    /// <inheritdoc />
    public async ValueTask<int> Run(CommandInvocation invocation, CancellationToken cancellation = default)
    {
        string runtime = invocation.Options.Runtime;
        if (!services.Locations.IsValidName(runtime))
        {
            throw new UsageException($"'{runtime}' is not a valid runtime name; use lowercase letters, digits and '-', at most 32 characters") { Usage = Spec.Usage };
        }

        bool headless = invocation.Arguments.Has("headless");
        if (!invocation.Arguments.Has("foreground"))
        {
            await using (IIpcClient? running = await services.Runtime.Optional(invocation, cancellation))
            {
                if (running is not null)
                {
                    invocation.Output.WriteLine($"the runtime '{runtime}' is already running");
                    return (int)ExitCode.Success;
                }
            }

            await using IIpcClient started = await services.Connector.Connect(runtime, new RuntimeStart { Headless = headless }, cancellation);
            invocation.Output.WriteLine($"started the runtime '{runtime}'{(headless ? " (headless)" : string.Empty)}");
            return (int)ExitCode.Success;
        }

        using CancellationTokenSource stopping = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        using PosixSignalRegistration interrupt = PosixSignalRegistration.Create(PosixSignal.SIGINT, context => Stop(context, stopping));
        using PosixSignalRegistration terminate = PosixSignalRegistration.Create(PosixSignal.SIGTERM, context => Stop(context, stopping));
        using PosixSignalRegistration hangup = PosixSignalRegistration.Create(PosixSignal.SIGHUP, context => Stop(context, stopping));
        IRuntimeDaemon daemon = new RuntimeDaemon(services.Hosts, services.Locations, invocation.Error, version);
        return await daemon.Run(new RuntimeHostOptions { RuntimeName = runtime, Headless = headless }, stopping.Token);
    }

    private void Stop(PosixSignalContext context, CancellationTokenSource stopping)
    {
        context.Cancel = true;
        stopping.Cancel();
    }
}
