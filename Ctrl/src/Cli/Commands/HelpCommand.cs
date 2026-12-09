namespace Markwardt.ControlScript;

/// <summary>
/// <c>ctrl help</c>: lists the commands, or describes one.
/// </summary>
/// <param name="commands">Gives the registered commands.</param>
/// <param name="parser">The argument parser.</param>
internal sealed class HelpCommand(Func<IReadOnlyList<ICommand>> commands, IArgumentParser parser) : ICommand
{
    /// <inheritdoc />
    public CommandSpec Spec { get; } = new() { Name = "help", Usage = "help [command]", Summary = "Lists the commands or describes one", MaximumPositionals = 1 };

    /// <inheritdoc />
    public ValueTask<int> Run(CommandInvocation invocation, CancellationToken cancellation = default)
    {
        IReadOnlyList<ICommand> all = commands();
        if (invocation.Arguments.Positionals.Count == 1)
        {
            ICommand? found = all.FirstOrDefault(command => command.Spec.Name == invocation.Arguments.Positionals[0]);
            if (found is null)
            {
                invocation.Error.WriteLine($"unknown command '{invocation.Arguments.Positionals[0]}'");
                return ValueTask.FromResult((int)ExitCode.Usage);
            }

            invocation.Output.WriteLine($"ctrl {found.Spec.Usage}");
            invocation.Output.WriteLine(found.Spec.Summary);
            foreach (FlagSpec flag in found.Spec.Flags.Concat(parser.GlobalFlags))
            {
                invocation.Output.WriteLine($"  --{flag.Name}{(flag.TakesValue ? " <value>" : string.Empty)}  {flag.Description}");
            }

            return ValueTask.FromResult((int)ExitCode.Success);
        }

        invocation.Output.Write(Overview(all));
        return ValueTask.FromResult((int)ExitCode.Success);
    }

    /// <summary>
    /// Builds the general usage text.
    /// </summary>
    /// <param name="all">The commands to list.</param>
    /// <returns>The text, ending in a newline.</returns>
    public string Overview(IReadOnlyList<ICommand> all)
    {
        StringBuilder builder = new();
        builder.Append("Usage: ctrl <command> [arguments]\n       ctrl [flags] <file.ctrl> [script arguments]\n\nCommands:\n");
        int width = all.Select(command => command.Spec.Name.Length).DefaultIfEmpty(0).Max();
        foreach (ICommand command in all.OrderBy(command => command.Spec.Name, StringComparer.Ordinal))
        {
            builder.Append("  ").Append(command.Spec.Name.PadRight(width)).Append("  ").Append(command.Spec.Summary).Append('\n');
        }

        builder.Append("\nFlags for every command: --runtime <name>, --format human|compact|json, --json, --shared-storage\n");
        return builder.ToString();
    }
}
