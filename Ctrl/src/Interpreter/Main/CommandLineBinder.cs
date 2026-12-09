namespace Markwardt.ControlScript;

/// <summary>
/// Binds the command line arguments of an instance to the parameters of <c>Main</c>.
/// </summary>
internal interface ICommandLineBinder
{
    /// <summary>
    /// Binds arguments: positional values in order, <c>--name value</c> and <c>--name=value</c> options (hyphenated from camelCase), boolean flags <c>--x</c> and <c>--no-x</c>, a rest parameter for the remaining positional values and repeated options for <c>List&lt;T&gt;</c> parameters. Text converts to the annotated type.
    /// </summary>
    /// <param name="main">The <c>Main</c> function.</param>
    /// <param name="arguments">The arguments.</param>
    /// <param name="programName">The name shown in the usage line.</param>
    /// <returns>The binding: values, help, or a usage error.</returns>
    CommandLineBinding Bind(ScriptFunction main, IReadOnlyList<string> arguments, string programName);
}

/// <summary>
/// The default binder.
/// </summary>
/// <param name="evaluator">Renders default values in the usage text.</param>
internal sealed class CommandLineBinder(IEvaluator evaluator) : ICommandLineBinder
{
    /// <inheritdoc />
    public CommandLineBinding Bind(ScriptFunction main, IReadOnlyList<string> arguments, string programName)
    {
        IReadOnlyList<ScriptParameter> parameters = main.Parameters;
        string usage = BuildUsage(main, programName);
        try
        {
            ScriptValue?[]? values = BindValues(parameters, arguments, out bool help);
            return help ? new CommandLineBinding { IsHelp = true, UsageText = usage } : new CommandLineBinding { Values = values, UsageText = usage };
        }
        catch (CommandLineException failure)
        {
            return new CommandLineBinding { Error = failure.Message, UsageText = usage };
        }
    }

    private string OptionName(string parameterName)
    {
        StringBuilder builder = new();
        for (int index = 0; index < parameterName.Length; index++)
        {
            char character = parameterName[index];
            bool boundary = index > 0 && char.IsUpper(character) && (char.IsLower(parameterName[index - 1]) || (index + 1 < parameterName.Length && char.IsLower(parameterName[index + 1])));
            if (boundary)
            {
                builder.Append('-');
            }

            builder.Append(char.ToLowerInvariant(character));
        }

        return builder.ToString();
    }

    private bool IsBoolean(ScriptParameter parameter)
        => (parameter.Type is { Kind: ScriptTypeKind.Nullable } nullable ? nullable.Element : parameter.Type)?.Kind == ScriptTypeKind.Boolean;

    private bool IsListOption(ScriptParameter parameter)
        => parameter.IsRest || parameter.Type?.Kind == ScriptTypeKind.List;

    private ScriptValue Convert(ScriptType? type, string text, string label)
    {
        if (type is null)
        {
            return new StringValue(text);
        }

        switch (type.Kind)
        {
            case ScriptTypeKind.Any or ScriptTypeKind.String:
                return new StringValue(text);
            case ScriptTypeKind.Nullable:
                return Convert(type.Element, text, label);
            case ScriptTypeKind.Boolean or ScriptTypeKind.Integer or ScriptTypeKind.Float or ScriptTypeKind.Number or ScriptTypeKind.Duration or ScriptTypeKind.Color or ScriptTypeKind.Enumeration or ScriptTypeKind.Union:
                try
                {
                    return type.FromExternal(new StringValue(text));
                }
                catch (ScriptException exception)
                {
                    string detail = type.Kind == ScriptTypeKind.Enumeration ? exception.Message : $"expected {type.Describe()}";
                    throw new CommandLineException($"Invalid value '{text}' for {label}: {detail}");
                }

            default:
                throw new CommandLineException($"{label} has the type {type.Describe()}, which cannot be given on the command line");
        }
    }

    private ScriptValue?[]? BindValues(IReadOnlyList<ScriptParameter> parameters, IReadOnlyList<string> arguments, out bool help)
    {
        help = false;
        Dictionary<int, List<string>> options = [];
        Dictionary<int, bool> flags = [];
        List<string> positional = [];
        bool onlyPositional = false;
        for (int index = 0; index < arguments.Count; index++)
        {
            string argument = arguments[index];
            if (onlyPositional || !argument.StartsWith("--", StringComparison.Ordinal) || argument.Length == 2)
            {
                if (!onlyPositional && argument == "--")
                {
                    onlyPositional = true;
                    continue;
                }

                positional.Add(argument);
                continue;
            }

            if (argument == "--help")
            {
                help = true;
                return null;
            }

            string name = argument[2..];
            string? inline = null;
            int equals = name.IndexOf('=', StringComparison.Ordinal);
            if (equals >= 0)
            {
                inline = name[(equals + 1)..];
                name = name[..equals];
            }

            int parameterIndex = FindOption(parameters, name);
            bool negated = false;
            if (parameterIndex < 0 && name.StartsWith("no-", StringComparison.Ordinal))
            {
                parameterIndex = FindOption(parameters, name[3..]);
                negated = parameterIndex >= 0 && IsBoolean(parameters[parameterIndex]);
                parameterIndex = negated ? parameterIndex : -1;
            }

            if (parameterIndex < 0)
            {
                throw new CommandLineException($"Unknown option '--{name}'.{Suggest(parameters, name)}");
            }

            ScriptParameter parameter = parameters[parameterIndex];
            if (IsBoolean(parameter) && !parameter.IsRest)
            {
                if (negated && inline is not null)
                {
                    throw new CommandLineException($"The option '--no-{OptionName(parameter.Name)}' takes no value");
                }

                flags[parameterIndex] = negated ? false : inline is null || ((BooleanValue)Convert(parameter.Type, inline, $"--{OptionName(parameter.Name)}")).Value;
                continue;
            }

            string? value = inline ?? (index + 1 < arguments.Count ? arguments[++index] : null);
            if (value is null)
            {
                throw new CommandLineException($"The option '--{OptionName(parameter.Name)}' needs a value");
            }

            if (!IsListOption(parameter) && options.ContainsKey(parameterIndex))
            {
                throw new CommandLineException($"The option '--{OptionName(parameter.Name)}' is given more than once");
            }

            if (!options.TryGetValue(parameterIndex, out List<string>? collected))
            {
                collected = [];
                options[parameterIndex] = collected;
            }

            collected.Add(value);
        }

        return Assign(parameters, options, flags, positional);
    }

    private string Suggest(IReadOnlyList<ScriptParameter> parameters, string name)
    {
        IReadOnlyList<string> near = parameters.Select(parameter => OptionName(parameter.Name)).Nearest(name);
        return near.Count == 0 ? string.Empty : $" Did you mean {string.Join(" or ", near.Select(option => $"'--{option}'"))}?";
    }

    private int FindOption(IReadOnlyList<ScriptParameter> parameters, string name)
        => parameters.ToList().FindIndex(parameter => string.Equals(OptionName(parameter.Name), name, StringComparison.Ordinal));

    private ScriptValue?[] Assign(IReadOnlyList<ScriptParameter> parameters, Dictionary<int, List<string>> options, Dictionary<int, bool> flags, List<string> positional)
    {
        ScriptValue?[] values = new ScriptValue?[parameters.Count];
        Queue<string> queue = new(positional);
        bool beforeRest = true;
        for (int index = 0; index < parameters.Count; index++)
        {
            ScriptParameter parameter = parameters[index];
            string label = $"--{OptionName(parameter.Name)}";
            if (parameter.IsRest)
            {
                beforeRest = false;
                List<ScriptValue> collected = [];
                while (queue.Count > 0)
                {
                    collected.Add(Convert(parameter.ItemType, queue.Dequeue(), $"the argument '{parameter.Name}'"));
                }

                if (options.TryGetValue(index, out List<string>? repeated))
                {
                    collected.AddRange(repeated.Select(text => Convert(parameter.ItemType, text, label)));
                }

                values[index] = ListValue.Of(collected);
                continue;
            }

            if (flags.TryGetValue(index, out bool flag))
            {
                values[index] = BooleanValue.Of(flag);
            }
            else if (options.TryGetValue(index, out List<string>? given))
            {
                values[index] = IsListOption(parameter) ? ListValue.Of(given.Select(text => Convert(parameter.ItemType, text, label))) : Convert(parameter.Type, given[0], label);
            }
            else if (beforeRest && !IsListOption(parameter) && queue.Count > 0)
            {
                values[index] = Convert(parameter.Type, queue.Dequeue(), $"the argument '{parameter.Name}'");
            }
            else if (parameter.IsRequired && !IsListOption(parameter))
            {
                throw new CommandLineException($"Missing the required argument '{parameter.Name}'");
            }
        }

        if (queue.Count > 0)
        {
            throw new CommandLineException($"Unexpected argument '{queue.Peek()}'");
        }

        return values;
    }

    private string DescribeDefault(ExpressionSyntax expression)
        => expression switch
        {
            LiteralSyntax literal when literal is not StringLiteralSyntax { Parts.Count: > 1 } && literal is not CommandLiteralSyntax => SafeLiteral(literal),
            EnumerationShorthandSyntax shorthand => "." + shorthand.Name,
            NameExpressionSyntax name => name.Name,
            _ => "computed",
        };

    private string SafeLiteral(LiteralSyntax literal)
    {
        try
        {
            return evaluator.EvaluateLiteral(literal).Describe();
        }
        catch (ScriptException)
        {
            return "computed";
        }
    }

    private string BuildUsage(ScriptFunction main, string programName)
    {
        IReadOnlyList<ScriptParameter> parameters = main.Parameters;
        List<string> lines = (main.Documentation ?? string.Empty).Split('\n').Select(line => line.Trim()).ToList();
        Dictionary<string, string> described = [];
        List<string> summary = [];
        foreach (string line in lines)
        {
            int colon = line.IndexOf(':', StringComparison.Ordinal);
            string? head = colon > 0 ? line[..colon].Trim() : null;
            if (head is not null && parameters.Any(parameter => parameter.Name == head))
            {
                described[head] = line[(colon + 1)..].Trim();
            }
            else if (line.Length > 0 || summary.Count > 0)
            {
                summary.Add(line);
            }
        }

        StringBuilder usage = new();
        if (summary.Count > 0)
        {
            usage.AppendLine(string.Join('\n', summary).Trim()).AppendLine();
        }

        List<string> positionals = [];
        bool beforeRest = true;
        foreach (ScriptParameter parameter in parameters)
        {
            if (parameter.IsRest)
            {
                positionals.Add($"[{parameter.Name}...]");
                beforeRest = false;
            }
            else if (beforeRest && !IsListOption(parameter) && parameter.IsRequired)
            {
                positionals.Add($"<{parameter.Name}>");
            }
        }

        usage.Append("Usage: ").Append(programName).Append(positionals.Count > 0 ? " " + string.Join(' ', positionals) : string.Empty).AppendLine(" [options]").AppendLine();
        usage.AppendLine("Parameters:");
        List<(string Label, string Text)> rows = [];
        foreach (ScriptParameter parameter in parameters)
        {
            string option = $"--{OptionName(parameter.Name)}";
            string label = parameter.IsRest ? $"{parameter.Name}..." : parameter.IsRequired && !IsListOption(parameter) ? $"<{parameter.Name}>" : IsBoolean(parameter) ? $"{option} / --no-{OptionName(parameter.Name)}" : $"{option} <{parameter.Name}>";
            string type = parameter.Type?.Describe() ?? "String";
            string meta = parameter.Default is null ? type : $"{type}, default {DescribeDefault(parameter.Default)}";
            string text = described.TryGetValue(parameter.Name, out string? description) ? $"{description} ({meta})" : meta;
            rows.Add((label, text));
        }

        rows.Add(("--help", "Show this usage text"));
        int width = rows.Max(row => row.Label.Length);
        foreach ((string label, string text) in rows)
        {
            usage.Append("  ").Append(label.PadRight(width)).Append("  ").AppendLine(text);
        }

        return usage.ToString().TrimEnd();
    }
}
