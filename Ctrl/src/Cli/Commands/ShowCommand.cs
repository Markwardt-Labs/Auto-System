namespace Markwardt.ControlScript;

/// <summary>
/// <c>ctrl show</c>: prints one entity, function, test or named node with its doc comment.
/// </summary>
/// <param name="services">The CLI services.</param>
internal sealed class ShowCommand(ICliServices services) : ICommand
{
    /// <inheritdoc />
    public CommandSpec Spec { get; } = new()
    {
        Name = "show",
        Usage = "show <file> <Name> [--with-usages]",
        Summary = "Prints one entity, function, test or named node subtree",
        MinimumPositionals = 2,
        MaximumPositionals = 2,
        Flags = [new() { Name = "with-usages", Description = "add the lines that use the name" }],
    };

    /// <inheritdoc />
    public async ValueTask<int> Run(CommandInvocation invocation, CancellationToken cancellation = default)
    {
        ShowResult shown = await services.Tooling.Shower.Show(invocation.Resolve(invocation.Arguments.Positionals[0]), invocation.Arguments.Positionals[1], invocation.Arguments.Has("with-usages"), cancellation);
        invocation.Output.WriteLine(services.Tooling.Queries.Render(shown, invocation.Format));
        return shown.Found ? (int)ExitCode.Success : (int)ExitCode.Failure;
    }
}
