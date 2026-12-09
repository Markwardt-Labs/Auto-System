namespace Markwardt.ControlScript;

/// <summary>
/// Parses the flags and positional arguments of a command against its spec.
/// </summary>
internal interface IArgumentParser
{
    /// <summary>
    /// Gets the flags every command accepts.
    /// </summary>
    IReadOnlyList<FlagSpec> GlobalFlags { get; }

    /// <summary>
    /// Parses the arguments of a command.
    /// </summary>
    /// <param name="spec">The command shape.</param>
    /// <param name="arguments">The arguments after the command name.</param>
    /// <returns>The parsed command.</returns>
    /// <exception cref="UsageException">A flag is unknown or lacks its value, or the positional count does not fit.</exception>
    ParsedCommand Parse(CommandSpec spec, IReadOnlyList<string> arguments);
}

/// <inheritdoc />
internal sealed class ArgumentParser : IArgumentParser
{
    /// <inheritdoc />
    public IReadOnlyList<FlagSpec> GlobalFlags { get; } =
    [
        new() { Name = "runtime", TakesValue = true, Description = "the runtime to talk to (default: default)" },
        new() { Name = "format", TakesValue = true, Description = "human, compact or json" },
        new() { Name = "json", Description = "same as --format json" },
        new() { Name = "shared-storage", Description = "use the default runtime's application storage" },
    ];

    /// <inheritdoc />
    public ParsedCommand Parse(CommandSpec spec, IReadOnlyList<string> arguments)
    {
        List<string> positionals = [];
        Dictionary<string, List<string>> flags = new(StringComparer.Ordinal);
        List<string> rest = [];
        for (int index = 0; index < arguments.Count; index++)
        {
            string argument = arguments[index];
            if (spec.PassThroughAfterFirst && positionals.Count >= 1)
            {
                rest.Add(argument);
                continue;
            }

            if (argument == "--")
            {
                for (int remaining = index + 1; remaining < arguments.Count; remaining++)
                {
                    Place(spec, arguments[remaining], positionals, rest);
                }

                break;
            }

            if (IsFlag(argument))
            {
                FlagSpec flag = Find(spec, argument) ?? throw new UsageException($"Unknown flag '{argument}'") { Usage = spec.Usage };
                string? inline = null;
                if (argument.StartsWith("--", StringComparison.Ordinal) && argument.Contains('=', StringComparison.Ordinal))
                {
                    inline = argument[(argument.IndexOf('=', StringComparison.Ordinal) + 1)..];
                }

                string value = string.Empty;
                if (flag.TakesValue)
                {
                    if (inline is not null)
                    {
                        value = inline;
                    }
                    else if (index + 1 < arguments.Count)
                    {
                        value = arguments[++index];
                    }
                    else
                    {
                        throw new UsageException($"The flag '--{flag.Name}' needs a value") { Usage = spec.Usage };
                    }
                }
                else if (inline is not null)
                {
                    throw new UsageException($"The flag '--{flag.Name}' takes no value") { Usage = spec.Usage };
                }

                if (!flags.TryGetValue(flag.Name, out List<string>? values))
                {
                    values = [];
                    flags[flag.Name] = values;
                }
                else if (!flag.Repeatable && flag.TakesValue)
                {
                    values.Clear();
                }

                if (flag.TakesValue)
                {
                    values.Add(value);
                }

                continue;
            }

            Place(spec, argument, positionals, rest);
        }

        if (positionals.Count < spec.MinimumPositionals || (spec.MaximumPositionals is { } maximum && positionals.Count > maximum))
        {
            throw new UsageException(positionals.Count < spec.MinimumPositionals ? "Missing arguments" : "Too many arguments") { Usage = spec.Usage };
        }

        return new()
        {
            Positionals = positionals,
            Flags = flags.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<string>)pair.Value, StringComparer.Ordinal),
            Rest = rest,
        };
    }

    private void Place(CommandSpec spec, string argument, List<string> positionals, List<string> rest)
    {
        if (spec.PassThroughAfterFirst && positionals.Count >= 1)
        {
            rest.Add(argument);
        }
        else
        {
            positionals.Add(argument);
        }
    }

    private bool IsFlag(string argument)
        => argument.Length > 1 && argument[0] == '-' && !(char.IsDigit(argument[1]) || (argument[1] == '.' && argument.Length > 2 && char.IsDigit(argument[2])));

    private FlagSpec? Find(CommandSpec spec, string argument)
    {
        if (argument.StartsWith("--", StringComparison.Ordinal))
        {
            string name = argument[2..];
            int equals = name.IndexOf('=', StringComparison.Ordinal);
            name = equals >= 0 ? name[..equals] : name;
            return spec.Flags.Concat(GlobalFlags).FirstOrDefault(flag => flag.Name == name);
        }

        return argument.Length == 2 ? spec.Flags.Concat(GlobalFlags).FirstOrDefault(flag => flag.Short == argument[1]) : null;
    }
}
