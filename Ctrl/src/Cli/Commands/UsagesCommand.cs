namespace Markwardt.ControlScript;

/// <summary>
/// <c>ctrl usages</c>: lists every place a name is used across a file and its importers.
/// </summary>
/// <param name="services">The CLI services.</param>
internal sealed class UsagesCommand(ICliServices services) : ICommand
{
    /// <inheritdoc />
    public CommandSpec Spec { get; } = new()
    {
        Name = "usages",
        Usage = "usages <file> <Name> [--json]",
        Summary = "Lists every place a name is used, with kind and line",
        MinimumPositionals = 2,
        MaximumPositionals = 2,
    };

    /// <inheritdoc />
    public async ValueTask<int> Run(CommandInvocation invocation, CancellationToken cancellation = default)
    {
        UsageResult usages = await services.Tooling.Usages.Find(invocation.Resolve(invocation.Arguments.Positionals[0]), invocation.Arguments.Positionals[1], cancellation);
        invocation.Output.WriteLine(services.Tooling.Queries.Render(usages, invocation.Format));
        return usages.Found ? (int)ExitCode.Success : (int)ExitCode.Failure;
    }
}
