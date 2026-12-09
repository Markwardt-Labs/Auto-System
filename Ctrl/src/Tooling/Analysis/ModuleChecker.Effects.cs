namespace Markwardt.ControlScript;

internal sealed partial class ModuleChecker
{
    private readonly SinkRule[] sinks =
    [
        new("Desktop.TypeText", 0, "text", "text typed into the focused application"),
        new("Dbus.Call", 4, "member", "a D-Bus member name"),
        new("Runtime.Start", 0, "file", "the script file to start"),
        new("FileSystem.WriteText", 0, "path", "a path used for writing"),
        new("FileSystem.AppendText", 0, "path", "a path used for writing"),
        new("FileSystem.WriteBytes", 0, "path", "a path used for writing"),
        new("FileSystem.Copy", 1, "destination", "a path used for writing"),
        new("FileSystem.Move", 1, "destination", "a path used for writing"),
        new("FileSystem.Remove", 0, "path", "a path that is removed"),
        new("FileSystem.CreateDirectory", 0, "path", "a path used for writing"),
        new("FileSystem.MoveToTrash", 0, "path", "a path that is removed"),
        new("Json.WriteFile", 0, "path", "a path used for writing"),
        new("Yaml.WriteFile", 0, "path", "a path used for writing"),
        new("Toml.WriteFile", 0, "path", "a path used for writing"),
        new("Csv.WriteFile", 0, "path", "a path used for writing"),
        new("Xml.WriteFile", 0, "path", "a path used for writing"),
        new("Http.Download", 1, "path", "a path used for writing"),
    ];

    private void Need(string permission, string source, SourceSpan span)
    {
        PermissionNeed need = new() { Permission = permission, Source = source, Span = span };
        module.Needs.Add(need);
        if (currentFunction is not null)
        {
            if (!module.FunctionNeeds.TryGetValue(currentFunction, out List<PermissionNeed>? list))
            {
                module.FunctionNeeds[currentFunction] = list = [];
            }

            list.Add(need);
        }
        else
        {
            module.RootNeeds.Add(need);
        }
    }

    private void NoteCall(Symbol function)
    {
        if (currentFunction is null)
        {
            module.RootCalls.Add(function);
            return;
        }

        if (!module.Calls.TryGetValue(currentFunction, out List<Symbol>? list))
        {
            module.Calls[currentFunction] = list = [];
        }

        list.Add(function);
    }

    private void NoteImpure(string reason)
    {
        if (currentFunction?.Syntax is { } syntax && !services.ImpureFunctions.ContainsKey(syntax))
        {
            services.ImpureFunctions[syntax] = reason;
        }
    }

    private void NoteStateWrite(Symbol state)
    {
        if (state.Kind == SymbolKind.State)
        {
            state.IsWritten = true;
            NoteImpure($"assigns the state '{state.Name}'");
        }
    }

    private (ArgumentSyntax Argument, ExprResult Result)? ArgumentFor(List<(ArgumentSyntax Argument, SigParam? Param)> bound, List<ExprResult> results, int index, string name)
    {
        int positional = 0;
        for (int position = 0; position < bound.Count; position++)
        {
            (ArgumentSyntax argument, SigParam? param) = bound[position];
            if (param?.Name == name || argument.Name == name)
            {
                return (argument, results[position]);
            }

            if (argument.Name is null && argument.Value is not SpreadSyntax && positional++ == index)
            {
                return (argument, results[position]);
            }
        }

        return null;
    }

    private void CheckSinks(ExprResult callee, ExprResult target, string? methodName, List<(ArgumentSyntax Argument, SigParam? Param)> bound, List<ExprResult> results)
    {
        string? qualified = callee.Path;
        if (qualified is "Process.Run" or "Process.Output" or "Process.Start")
        {
            if (ArgumentFor(bound, results, 0, "command") is { } command)
            {
                if (command.Argument.Value is ListExpressionSyntax)
                {
                }
                else if (command.Argument.Value is StringLiteralSyntax text && text.Parts.OfType<InterpolationPartSyntax>().Any())
                {
                    SourceSpan literalSpan = parsed.Extent(command.Argument.Value);
                    string inner = parsed.Slice(literalSpan.Start.Offset + 1, literalSpan.End.Offset - 1);
                    List<DiagnosticFix> literalFixes = [];
                    if (!text.IsRaw && !inner.Contains('\\') && !inner.Contains('`') && parsed.Slice(literalSpan.Start.Offset, literalSpan.Start.Offset + 1) == "\"" && !parsed.Slice(literalSpan.Start.Offset, literalSpan.Start.Offset + 3).Equals("\"\"\"", StringComparison.Ordinal))
                    {
                        literalFixes.Add(Replace("use a command literal", literalSpan, $"`{inner}`"));
                    }

                    Error(
                        codes.ShellInterpolation,
                        "an interpolated string must not be run as a shell command",
                        literalSpan,
                        "text inserted into a shell string can become commands; use a command literal, which quotes values, or a list: `git log -n {count}` or [\"git\", \"log\"]",
                        literalFixes);
                }
                else if (command.Result.Tainted)
                {
                    Warning(codes.UntrustedFlow, "untrusted text is used as a shell command", parsed.Extent(command.Argument.Value), "pass the text as an element of a list or inside a command literal, which quote it");
                }
            }

            return;
        }

        if (qualified is null && methodName is "Query" or "QueryOne" or "Scalar" or "Execute" && target.Type is { Kind: StaticTypeKind.Handle, Name: "Database" } or { Kind: StaticTypeKind.Unknown })
        {
            if (ArgumentFor(bound, results, 0, "sql") is { Argument.Value: StringLiteralSyntax sql } statement && sql.Parts.OfType<InterpolationPartSyntax>().Any())
            {
                Error(codes.SqlInterpolation, "an interpolated string must not be used as SQL", parsed.Extent(statement.Argument.Value), "pass values with the 'parameters' argument, which never splices them into the text; Database.Raw(text) marks text that is deliberately dynamic");
            }

            return;
        }

        foreach (SinkRule sink in sinks.Where(rule => rule.Name == qualified))
        {
            if (ArgumentFor(bound, results, sink.Index, sink.Parameter) is { Result.Tainted: true } argument)
            {
                Warning(codes.UntrustedFlow, $"untrusted text reaches {sink.Description}", parsed.Extent(argument.Argument.Value), "check a path with Path.Within(base, path) and validate other text before using it");
            }
        }

    }

    private sealed record SinkRule(string Name, int Index, string Parameter, string Description);
}
