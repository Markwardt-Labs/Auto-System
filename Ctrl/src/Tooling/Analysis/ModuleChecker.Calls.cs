namespace Markwardt.ControlScript;

internal sealed partial class ModuleChecker
{
    private readonly string[] itemMethods = ["Where", "Select", "SelectMany", "Any", "All", "Find", "FindIndex", "ForEach", "MaximumBy", "MinimumBy", "Sum", "GroupBy", "Sort", "Sorted", "Aggregate"];

    private ExprResult VisitCall(CallExpressionSyntax call, StaticType? expected, ExprResult? piped = null)
    {
        ExprResult target = ExprResult.Unknown;
        ExprResult callee;
        string? methodName = null;
        switch (call.Callee)
        {
            case NameExpressionSyntax name:
                callee = ResolveName(name.Name, name.Span, ReferenceKind.Call);
                break;
            case MemberExpressionSyntax member:
                target = Visit(member.Target);
                methodName = member.Name;
                callee = ResolveMember(target, member.Name, MemberNameSpan(member), false, true);
                if (target.Tainted && !callee.Tainted)
                {
                    callee = callee with { Tainted = true };
                }

                break;
            default:
                callee = Visit(call.Callee);
                break;
        }

        if (call.Callee is NameExpressionSyntax { Name: "Map" } && callee.Function is not null)
        {
            return VisitMapCall(call);
        }

        Signature? signature = SignatureOf(callee);
        FunctionShape? typed = signature is null && callee.Function is null && callee.Record is null && ShapeOf(callee.Type) is { IsAnnotation: true } annotated ? annotated : null;
        if (signature is null && typed is null)
        {
            foreach (ArgumentSyntax named in call.Arguments.Where(argument => argument.Name is not null))
            {
                module.UncertainMembers.Add(new() { Name = named.Name!, Span = ArgumentNameSpan(named) });
            }
        }

        List<(ArgumentSyntax Argument, SigParam? Param)> bound = signature is not null
            ? BindArguments(signature, call.Arguments, call, piped is not null)
            : typed is not null ? BindTypedArguments(typed, call, piped) : [.. call.Arguments.Select(argument => (argument, (SigParam?)null))];
        StaticType itemType = StaticType.Unknown;
        IReadOnlyList<StaticType>? lambdaTypes = null;
        if (callee.Receiver is { Kind: StaticTypeKind.List } list && callee.Method is { } method && itemMethods.Contains(method))
        {
            itemType = list.Element;
            lambdaTypes = method == "Aggregate" ? [StaticType.Unknown, list.Element] : [list.Element, StaticType.Integer];
        }
        else if (target.Type.Kind == StaticTypeKind.List && methodName is not null && itemMethods.Contains(methodName))
        {
            itemType = target.Type.Element;
            lambdaTypes = [target.Type.Element, StaticType.Integer];
        }

        bool suppress = (signature is null && typed is null) || (callee.Function is not null && signature is not null && signature.Parameters.Any(param => param.Type.Kind == StaticTypeKind.Unknown && callee.Function.Parameters.Any(candidate => candidate.Name == param.Name && candidate.TypeName is null)));
        List<ExprResult> results = VisitArguments(bound, itemType, lambdaTypes, suppress);
        return FinishCall(call, callee, target, methodName, bound, results, expected, piped?.Tainted == true);
    }

    private ExprResult VisitMapCall(CallExpressionSyntax call)
    {
        bool tainted = false;
        List<StaticType> values = [];
        foreach (ArgumentSyntax argument in call.Arguments)
        {
            ArgumentContext context = new(StaticType.Unknown, argument.Value is LambdaExpressionSyntax);
            argumentContexts.Add(context);
            ExprResult value = argument.Value is LambdaExpressionSyntax lambda ? VisitLambda(lambda, null) : Visit(argument.Value);
            argumentContexts.RemoveAt(argumentContexts.Count - 1);
            tainted |= value.Tainted;
            values.Add(argument.Value is SpreadSyntax ? StaticType.Unknown : value.Type);
            if (argument.Name is null && argument.Value is not SpreadSyntax)
            {
                Error(codes.BadArguments, "Map takes named entries or a bare name for an entry of the same name", argument.Span, "write Map(name: value), or Map(name) when a variable has that name");
            }
        }

        StaticType element = values.Count > 0 && values.All(type => type.IsKnown && type.Describe() == values[0].Describe()) ? values[0] : StaticType.Unknown;
        return new() { Type = StaticType.MapOf(element), Tainted = tainted };
    }

    private List<ExprResult> VisitArguments(List<(ArgumentSyntax Argument, SigParam? Param)> bound, StaticType itemType, IReadOnlyList<StaticType>? lambdaTypes, bool suppressShorthand)
    {
        List<ExprResult> results = [];
        foreach ((ArgumentSyntax argument, SigParam? param) in bound)
        {
            StaticType expected = param is null ? StaticType.Unknown : param.IsRest && param.Type.Kind == StaticTypeKind.List ? param.Type.Element : param.Type;
            bool implicitFunction = ExpectsFunction(expected) && argument.Value is not LambdaExpressionSyntax && UsesImplicitParameter(argument.Value);
            FunctionShape? wanted = implicitFunction ? ShapeOf(expected) : null;
            ArgumentContext context = new(wanted is { Parameters: [StaticType first, ..] } ? first : itemType, argument.Value is LambdaExpressionSyntax);
            argumentContexts.Add(context);
            if (suppressShorthand)
            {
                shorthandSuppression++;
            }

            int savedDepth = bindingDepth;
            if (nodeArguments && argument.Value is LambdaExpressionSyntax)
            {
                bindingDepth = 0;
            }

            ExprResult result = argument.Value is LambdaExpressionSyntax lambda ? VisitLambda(lambda, lambdaTypes, expected) : Visit(argument.Value, implicitFunction ? wanted?.Return : expected);
            if (implicitFunction)
            {
                result = result with { Type = StaticType.FunctionOf(new() { Parameters = [StaticType.Unknown], Required = 1, Return = result.Type }) };
            }

            bindingDepth = savedDepth;
            if (suppressShorthand)
            {
                shorthandSuppression--;
            }

            argumentContexts.RemoveAt(argumentContexts.Count - 1);
            if (context.Owned > 1)
            {
                Error(codes.BadImplicitParameter, "an argument can use '_' only once", argument.Span, "write a lambda that names its parameter");
            }

            if (context.Owned > 0 && argumentContexts.Count > 0)
            {
                argumentContexts[^1].DescendantOwned = true;
            }

            if (context.Owned > 0 && context.DescendantOwned)
            {
                Error(codes.BadImplicitParameter, "'_' cannot be nested inside another argument that also uses '_'", argument.Span, "write the inner function as a lambda that names its parameter");
            }

            if (param is not null && expected.IsKnown && argument.Value is not SpreadSyntax)
            {
                CheckAssignable(expected, result.Type, argument.Value, $"the argument '{param.Name}'");
            }

            results.Add(result);
        }

        return results;
    }

    private ExprResult FinishCall(CallExpressionSyntax call, ExprResult callee, ExprResult target, string? methodName, List<(ArgumentSyntax Argument, SigParam? Param)> bound, List<ExprResult> results, StaticType? expected, bool pipedTaint = false)
    {
        string? qualified = callee.Path;
        Symbol? function = callee.Symbol?.Resolved is { Kind: SymbolKind.Function } resolved ? resolved : null;
        bool windowSuspends = callee.WindowMethod is { } windowMethod && suspendingWindowMethods.Contains(windowMethod);
        bool suspends = callee.Function?.Suspends == true || windowSuspends || (qualified is not null && library.Suspends(qualified));
        string description = qualified ?? (callee.Window is { } owner ? $"{owner.Name}.{callee.WindowMethod}" : methodName) ?? "this call";
        if (function is not null)
        {
            NoteCall(function);
            if (function.Syntax is { } syntax && services.ImpureFunctions.TryGetValue(syntax, out string? reason))
            {
                if (bindingDepth > 0)
                {
                    Error(codes.ImpureBinding, $"a binding must not call '{function.Name}', which {reason}", call.Span, "bindings must be synchronous and free of side effects; call it from a handler or an effect");
                }

                NoteImpure(reason);
            }
        }

        if (qualified == "Task.Start" || suspends)
        {
            string reason = qualified == "Task.Start" ? "starts a task" : $"suspends ({description})";
            if (bindingDepth > 0)
            {
                Error(codes.ImpureBinding, qualified == "Task.Start" ? "a binding must not start a task" : $"a binding must not call '{description}', which suspends", call.Span, "bindings must be synchronous and free of side effects; call it from a handler or an effect");
            }

            NoteImpure(reason);
        }

        if (qualified is not null)
        {
            string[] permissions = callee.Function?.Permission is { } declared ? [declared] : [.. library.PermissionsFor(qualified)];
            foreach (string permission in permissions)
            {
                Need(permission, qualified, call.Span);
            }
        }

        if (methodName is "Click" or "Toggle" or "Select" or "Focus" or "SetText" && target.Type is { Kind: StaticTypeKind.Handle, Name: "AccessibleElement" })
        {
            Need("ControlInput", "AccessibleElement." + methodName, call.Span);
        }

        CheckSinks(callee, target, methodName, bound, results);
        bool tainted = results.Any(result => result.Tainted) || callee.Tainted || pipedTaint;
        if (qualified is not null && library.ReturnsUntrusted(qualified) || (methodName is "Query" or "QueryOne" or "Scalar" && target.Type is { Kind: StaticTypeKind.Handle, Name: "Database" }))
        {
            tainted = true;
        }
        else if (qualified is "Json.Parse" or "Path.Within" or "Yaml.Parse" or "Toml.Parse" or "Csv.Parse" or "Xml.Parse")
        {
            tainted = false;
        }
        else if (function is not null)
        {
            tainted = function.IsTainted || (function.Syntax is { } syntax && services.TaintedFunctions.GetValueOrDefault(syntax));
        }

        StaticType type = CallResultType(callee, function);
        if (type.Kind is StaticTypeKind.Integer or StaticTypeKind.Float or StaticTypeKind.Boolean or StaticTypeKind.Duration)
        {
            tainted = false;
        }

        return new() { Type = type, Tainted = tainted };
    }

    private StaticType CallResultType(ExprResult callee, Symbol? function)
    {
        if (function is not null)
        {
            return function.Type;
        }

        if (callee.Symbol?.Resolved is { Kind: SymbolKind.Record } record)
        {
            return StaticType.RecordOf(record.Name, record);
        }

        if (callee.WindowMethod == "Open")
        {
            return StaticType.HandleOf("Window");
        }

        if (callee.Record is { } registered)
        {
            return StaticType.RecordOf(registered.Name);
        }

        if (callee.Receiver is { } receiver && callee.Method is { } method)
        {
            return MethodResultType(receiver, method);
        }

        if (callee.Path is { } path)
        {
            return QualifiedResultType(path);
        }

        return ShapeOf(callee.Type)?.Return ?? StaticType.Unknown;
    }

    private StaticType QualifiedResultType(string path)
    {
        StaticType Record(string name)
            => StaticType.RecordOf(name);

        return path switch
        {
            "ToString" or "TypeOf" or "Dump" => StaticType.String,
            "Range" => StaticType.Range,
            "Set" => StaticType.Set,
            "Error" => StaticType.Error,
            "Database.Open" or "Database.OpenInMemory" => StaticType.HandleOf("Database"),
            "Process.Start" => StaticType.HandleOf("Process"),
            "Terminal.Open" => StaticType.HandleOf("TerminalSession"),
            "Task.Start" => StaticType.HandleOf("Task"),
            "Runtime.Start" => StaticType.HandleOf("Instance"),
            "Accessibility.Find" => StaticType.HandleOf("AccessibleElement").OrNull(),
            "Process.Run" => Record("ProcessResult"),
            "Process.Output" or "FileSystem.ReadText" or "Json.Serialize" or "Uuid.New" or "Hash.Compute" or "Path.Combine" or "Path.FileName" or "Path.Directory" or "Path.Absolute" or "Path.Relative" or "Path.Stem" or "Path.Extension" or "Path.Expand" or "Path.Within" => StaticType.String,
            "Http.Get" or "Http.Post" or "Http.Send" => Record("HttpResponse"),
            "Time.Now" or "Time.Parts" => Record("TimeParts"),
            "Url.Parse" => Record("UrlParts"),
            "System.Disks" => StaticType.ListOf(Record("DiskInformation")),
            "FileSystem.ListDirectory" => StaticType.ListOf(Record("DirectoryEntry")),
            "FileSystem.ReadLines" => StaticType.ListOf(StaticType.String),
            "Desktop.Windows" => StaticType.ListOf(Record("DesktopWindow")),
            "Desktop.Displays" => StaticType.ListOf(Record("DisplayInformation")),
            "Desktop.Applications" => StaticType.ListOf(Record("ApplicationInformation")),
            "System.Memory" => Record("MemoryInformation"),
            "System.Information" => Record("SystemInformation"),
            "System.Processes" => StaticType.ListOf(Record("ProcessInformation")),
            _ when path.StartsWith("Format.", StringComparison.Ordinal) => StaticType.String,
            _ => StaticType.Unknown,
        };
    }

    private StaticType MethodResultType(StaticType receiver, string method)
    {
        switch (receiver.Kind)
        {
            case StaticTypeKind.String:
                return method switch
                {
                    "Trim" or "TrimStart" or "TrimEnd" or "ToUpperCase" or "ToLowerCase" or "Replace" or "Repeat" or "PadStart" or "PadEnd" => StaticType.String,
                    "Split" or "Lines" or "Characters" or "SplitArguments" => StaticType.ListOf(StaticType.String),
                    "Contains" or "StartsWith" or "EndsWith" => StaticType.Boolean,
                    "IndexOf" => StaticType.Integer,
                    _ => StaticType.Unknown,
                };
            case StaticTypeKind.List:
                return method switch
                {
                    "Where" or "Sorted" or "Reversed" or "Take" or "Skip" or "TakeLast" or "SkipLast" or "Distinct" or "Slice" or "Clone" => receiver,
                    "First" or "Last" or "Find" or "MaximumBy" or "MinimumBy" => receiver.Element.OrNull(),
                    "Select" or "SelectMany" or "Zip" or "Flatten" or "Chunk" => StaticType.ListOf(StaticType.Unknown),
                    "Join" => StaticType.String,
                    "Contains" or "Any" or "All" or "Remove" => StaticType.Boolean,
                    "IndexOf" or "FindIndex" => StaticType.Integer,
                    "ToSet" => StaticType.Set,
                    _ => StaticType.Unknown,
                };
            case StaticTypeKind.Map:
                return method switch
                {
                    "Keys" => StaticType.ListOf(StaticType.String),
                    "Values" => StaticType.ListOf(receiver.Element),
                    "ContainsKey" => StaticType.Boolean,
                    "Get" => receiver.Element.OrNull(),
                    "Where" or "SelectValues" or "Merge" or "PickKeys" or "OmitKeys" or "Clone" => receiver,
                    _ => StaticType.Unknown,
                };
            case StaticTypeKind.Record:
                return method switch
                {
                    "With" or "Clone" => receiver,
                    "ToMap" => StaticType.MapOf(StaticType.Unknown),
                    _ => StaticType.Unknown,
                };
            default:
                return StaticType.Unknown;
        }
    }

    private sealed record SigParam(string Name, StaticType Type, bool Required, bool IsRest, bool NamedOnly, Symbol? Symbol);

    private sealed record Signature(string Name, IReadOnlyList<SigParam> Parameters, bool AcceptsAnyNamed);

    private Signature? SignatureOf(ExprResult callee)
    {
        if (callee.WindowMethod is not null)
        {
            return WindowSignature(callee);
        }

        if (callee.Symbol?.Resolved is { } symbol)
        {
            switch (symbol.Kind)
            {
                case SymbolKind.Function when symbol.Syntax is FunctionDeclarationSyntax function:
                    return FromParameters(symbol, function.Parameters);
                case SymbolKind.Record when symbol.Syntax is RecordSyntax record:
                    return new(symbol.Name, [.. record.Fields.Select(field => new SigParam(field.Name, symbol.Members.GetValueOrDefault(field.Name)?.Type ?? StaticType.Unknown, field.Default is null, false, false, symbol.Members.GetValueOrDefault(field.Name)))], false);
                default:
                    return null;
            }
        }

        if (callee.Record is { } registered)
        {
            return new(registered.Name, [.. registered.Fields.Select(field => new SigParam(field.Name, StaticType.Unknown, field.Default is null, false, false, null))], false);
        }

        if (callee.Function is { } builtin)
        {
            bool afterRest = false;
            List<SigParam> parameters = [];
            foreach (BuiltinParameter parameter in builtin.Parameters)
            {
                if (parameter.IsNamedCollector)
                {
                    continue;
                }

                StaticType type = parameter.TypeName is null ? StaticType.Unknown : ExpectedFor(parameter.TypeName, parameter.Name);
                parameters.Add(new(parameter.Name, parameter.IsRest ? StaticType.ListOf(type) : type, parameter.IsRequired, parameter.IsRest, afterRest || parameter.IsNamedOnly, null));
                afterRest |= parameter.IsRest;
            }

            return new(builtin.QualifiedName, parameters, builtin.AcceptsAnyNamed);
        }

        return null;
    }

    private Signature FromParameters(Symbol owner, IReadOnlyList<ParameterSyntax> parameters)
    {
        bool afterRest = false;
        List<SigParam> result = [];
        foreach (ParameterSyntax parameter in parameters)
        {
            Symbol? symbol = owner.Members.GetValueOrDefault(parameter.Name);
            result.Add(new(parameter.Name, symbol?.Type ?? StaticType.Unknown, parameter.Default is null && !parameter.IsRest, parameter.IsRest, afterRest, symbol));
            afterRest |= parameter.IsRest;
        }

        return new(owner.Name, result, false);
    }

    private List<(ArgumentSyntax Argument, SigParam? Param)> BindArguments(Signature signature, IReadOnlyList<ArgumentSyntax> arguments, SyntaxNode call, bool piped = false)
    {
        List<(ArgumentSyntax, SigParam?)> bound = [];
        List<SigParam> positional = [.. signature.Parameters.Where(param => !param.NamedOnly && !param.IsRest)];
        SigParam? rest = signature.Parameters.FirstOrDefault(param => param.IsRest);
        HashSet<string> provided = [];
        bool spread = arguments.Any(argument => argument.Value is SpreadSyntax);
        int index = 0;
        if (piped && positional.Count > 0)
        {
            provided.Add(positional[0].Name);
            index = 1;
        }

        bool reportedExcess = false;
        bool unknownName = false;
        foreach (ArgumentSyntax argument in arguments)
        {
            if (argument.Value is SpreadSyntax)
            {
                bound.Add((argument, null));
                continue;
            }

            SigParam? param = null;
            if (argument.Name is null)
            {
                if (index < positional.Count)
                {
                    param = positional[index++];
                    provided.Add(param.Name);
                }
                else if (rest is not null)
                {
                    param = rest;
                    provided.Add(rest.Name);
                }
                else if (!reportedExcess)
                {
                    reportedExcess = true;
                    Error(codes.BadArguments, $"{signature.Name} takes at most {positional.Count} argument{(positional.Count == 1 ? string.Empty : "s")} but more were given", argument.Span, $"its parameters are {Describe(signature)}");
                }
            }
            else
            {
                SourceSpan nameSpan = ArgumentNameSpan(argument);
                param = signature.Parameters.FirstOrDefault(candidate => candidate.Name == argument.Name && !candidate.IsRest);
                if (param is null)
                {
                    if (!signature.AcceptsAnyNamed)
                    {
                        unknownName = true;
                        IReadOnlyList<string> near = signature.Parameters.Where(candidate => !candidate.IsRest).Select(candidate => candidate.Name).Nearest(argument.Name);
                        bool isField = signature.Parameters.Count > 0 && char.IsUpper(signature.Parameters[0].Name[0]);
                        Error(
                            isField ? codes.UnknownField : codes.BadArguments,
                            isField ? $"'{argument.Name}' is not a field of {signature.Name}" : $"{signature.Name} has no parameter '{argument.Name}'",
                            nameSpan,
                            DidYouMean(near) ?? $"its parameters are {Describe(signature)}",
                            Suggest(near, nameSpan, argument.Name));
                    }
                }
                else if (!provided.Add(param.Name))
                {
                    Error(codes.BadArguments, $"the argument '{argument.Name}' is given twice", nameSpan);
                }
                else if (param.Symbol is not null)
                {
                    AddReference(param.Symbol, nameSpan, ReferenceKind.Read);
                }
            }

            bound.Add((argument, param));
        }

        if (!spread && !unknownName)
        {
            foreach (SigParam missing in signature.Parameters.Where(param => param.Required && !provided.Contains(param.Name)))
            {
                Error(codes.BadArguments, $"{signature.Name} is missing the argument '{missing.Name}'", call.Span, $"its parameters are {Describe(signature)}");
            }
        }

        return bound;
    }

    private string Describe(Signature signature)
        => string.Join(", ", signature.Parameters.Select(param => (param.IsRest ? "..." : string.Empty) + param.Name + (param.Required ? string.Empty : " = ...")));
}
