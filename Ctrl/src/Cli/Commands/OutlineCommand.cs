namespace Markwardt.ControlScript;

/// <summary>
/// <c>ctrl outline</c>: lists the structure of a file without its bodies.
/// </summary>
/// <param name="services">The CLI services.</param>
internal sealed class OutlineCommand(ICliServices services) : ICommand
{
    /// <inheritdoc />
    public CommandSpec Spec { get; } = new()
    {
        Name = "outline",
        Usage = "outline <file> [--json]",
        Summary = "Lists the entities of a file with kinds, signatures, doc comments and line ranges",
        MinimumPositionals = 1,
        MaximumPositionals = 1,
    };

    /// <inheritdoc />
    public async ValueTask<int> Run(CommandInvocation invocation, CancellationToken cancellation = default)
    {
        OutlineResult outline = await services.Tooling.Outliner.Outline(invocation.Resolve(invocation.Arguments.Positionals[0]), null, cancellation);
        invocation.Output.WriteLine(services.Tooling.Queries.Render(outline, invocation.Format));
        return outline.Diagnostics.Count == 0 ? (int)ExitCode.Success : (int)ExitCode.Failure;
    }
}
