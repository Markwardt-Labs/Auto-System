namespace Markwardt.ControlScript;

/// <summary>
/// <c>ctrl edit</c>: validated structural edits that change only what is named.
/// </summary>
/// <param name="services">The CLI services.</param>
internal sealed class EditCommand(ICliServices services) : ICommand
{
    /// <inheritdoc />
    public CommandSpec Spec { get; } = new()
    {
        Name = "edit",
        Usage = "edit <file> replace <Target> | insert --after <Target> | insert --before <Target> | delete <Target> | set <Node.Property> <expression> [--force]",
        Summary = "Applies a validated structural edit; new text comes from standard input",
        MinimumPositionals = 2,
        MaximumPositionals = 4,
        Flags =
        [
            new() { Name = "after", TakesValue = true, Description = "insert after this target" },
            new() { Name = "before", TakesValue = true, Description = "insert before this target" },
            new() { Name = "force", Description = "write even when the edit introduces errors" },
        ],
    };

    /// <inheritdoc />
    public async ValueTask<int> Run(CommandInvocation invocation, CancellationToken cancellation = default)
    {
        IReadOnlyList<string> positionals = invocation.Arguments.Positionals;
        string path = invocation.Resolve(positionals[0]);
        EditOperation operation = await Operation(invocation, positionals, cancellation);
        EditResult result = await services.Tooling.Editor.Edit(path, operation, invocation.Arguments.Has("force"), cancellation);
        if (result.Success && result.Diff.Length > 0)
        {
            await services.Tooling.Committer.Commit(new Dictionary<string, string> { [path] = result.Text }, cancellation);
        }

        invocation.Output.WriteLine(services.Tooling.Queries.Render(result, invocation.Format));
        return result.Success ? (int)ExitCode.Success : (int)ExitCode.Failure;
    }

    private async ValueTask<EditOperation> Operation(CommandInvocation invocation, IReadOnlyList<string> positionals, CancellationToken cancellation = default)
    {
        string name = positionals[1].ToLowerInvariant();
        switch (name)
        {
            case "replace":
                Require(positionals, 3, "replace <Target>");
                return new() { Kind = EditKind.Replace, Target = positionals[2], Text = await invocation.Streams.Input.ReadToEndAsync(cancellation) };
            case "delete":
                Require(positionals, 3, "delete <Target>");
                return new() { Kind = EditKind.Delete, Target = positionals[2] };
            case "set":
                Require(positionals, 4, "set <Node.Property> <expression>");
                return new() { Kind = EditKind.Set, Target = positionals[2], Text = positionals[3] };
            case "insert":
                string? after = invocation.Arguments.Value("after");
                string? before = invocation.Arguments.Value("before");
                if (positionals.Count != 2 || (after is null) == (before is null))
                {
                    throw new UsageException("insert needs exactly one of --after <Target> or --before <Target>") { Usage = Spec.Usage };
                }

                return new() { Kind = after is not null ? EditKind.InsertAfter : EditKind.InsertBefore, Target = after ?? before!, Text = await invocation.Streams.Input.ReadToEndAsync(cancellation) };
            default:
                throw new UsageException($"Unknown edit operation '{positionals[1]}'. Operations: replace, insert, delete, set") { Usage = Spec.Usage };
        }
    }

    private void Require(IReadOnlyList<string> positionals, int count, string usage)
    {
        if (positionals.Count != count)
        {
            throw new UsageException($"Usage: ctrl edit <file> {usage}") { Usage = Spec.Usage };
        }
    }
}
