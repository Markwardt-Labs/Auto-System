namespace Markwardt.ControlScript;

/// <summary>
/// <c>ctrl rename</c>: renames a declaration in a file and in every file that imports it.
/// </summary>
/// <param name="services">The CLI services.</param>
internal sealed class RenameCommand(ICliServices services) : ICommand
{
    /// <inheritdoc />
    public CommandSpec Spec { get; } = new()
    {
        Name = "rename",
        Usage = "rename [--dry-run] <file> <Old> <New>",
        Summary = "Renames an entity, state, function, field, member, node or parameter across importing files",
        MinimumPositionals = 3,
        MaximumPositionals = 3,
        Flags = [new() { Name = "dry-run", Description = "print the diff instead of writing" }],
    };

    /// <inheritdoc />
    public async ValueTask<int> Run(CommandInvocation invocation, CancellationToken cancellation = default)
    {
        IReadOnlyList<string> arguments = invocation.Arguments.Positionals;
        bool dryRun = invocation.Arguments.Has("dry-run");
        RenameResult result = (await services.Tooling.Renamer.Rename(invocation.Resolve(arguments[0]), arguments[1], arguments[2], cancellation)) with { DryRun = dryRun };
        if (result.Success && !dryRun)
        {
            await services.Tooling.Committer.Commit(result.Files, cancellation);
        }

        invocation.Output.WriteLine(services.Tooling.Queries.Render(result, invocation.Format));
        return result.Success ? (int)ExitCode.Success : (int)ExitCode.Failure;
    }
}
