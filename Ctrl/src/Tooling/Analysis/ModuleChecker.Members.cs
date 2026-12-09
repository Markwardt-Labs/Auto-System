namespace Markwardt.ControlScript;

internal sealed partial class ModuleChecker
{
    private readonly string[] windowMembers = ["Open", "Close", "Focus", "Minimize", "Maximize", "Restore", "Title", "Width", "Height", "IsOpen", "IsMaximized", "IsMinimized", "Wait", "X", "Y"];
    private readonly string[] recordMethods = ["With", "ToMap", "Clone"];
    private readonly string[] recordStatics = ["Fields", "FromMap", "FromJson"];

    private ExprResult VisitMember(MemberExpressionSyntax member, bool forWrite)
    {
        ExprResult target = Visit(member.Target);
        SourceSpan nameSpan = MemberNameSpan(member);
        ExprResult result = ResolveMember(target, member.Name, nameSpan, forWrite);
        return target.Tainted && !result.Tainted ? result with { Tainted = true } : result;
    }

    private string? OwnerOf(StaticType type)
        => type.Kind switch
        {
            StaticTypeKind.String => "String",
            StaticTypeKind.List => "List",
            StaticTypeKind.Map => "Map",
            StaticTypeKind.Set => "Set",
            StaticTypeKind.Bytes => "Bytes",
            StaticTypeKind.Color => "Color",
            StaticTypeKind.Duration => "Duration",
            StaticTypeKind.Percent => "Percent",
            StaticTypeKind.Range => "Range",
            StaticTypeKind.Error => "Error",
            _ => null,
        };

    private ExprResult ResolveMember(ExprResult target, string name, SourceSpan nameSpan, bool forWrite, bool isCall = false)
    {
        ReferenceKind kind = forWrite ? ReferenceKind.Write : isCall ? ReferenceKind.Call : ReferenceKind.Read;
        if (target.IsNamespace && target.Path is { } path)
        {
            return ResolveNamespaceMember(target, path, name, nameSpan);
        }

        if (target.Enumeration is not null || target.Symbol?.Resolved.Kind == SymbolKind.Enumeration || (target.IsOpaque && target.Path is { } fallback && library.EnumerationMembers(fallback) is not null))
        {
            return ResolveEnumerationMember(target, name, nameSpan);
        }

        if (target.Record is not null || target.Symbol?.Resolved.Kind == SymbolKind.Record)
        {
            if (!recordStatics.Contains(name))
            {
                IReadOnlyList<string> near = recordStatics.Nearest(name);
                Error(codes.UnknownMember, $"a record type has no member '{name}'", nameSpan, DidYouMean(near) ?? "a record type has Fields(), FromMap(map) and FromJson(text)", Suggest(near, nameSpan, name));
            }

            return new() { Type = StaticType.Function };
        }

        if (target.Symbol?.Resolved is { } symbol)
        {
            switch (symbol.Kind)
            {
                case SymbolKind.Namespace:
                    return ResolveModuleMember(symbol, name, nameSpan, kind);
                case SymbolKind.Window:
                    return ResolveWindowMethod(symbol, name, nameSpan) ?? ResolveWindowMember(symbol, name, nameSpan, kind);
                case SymbolKind.Timer:
                    string[] timerMembers = ["Start", "Stop", "IsRunning"];
                    if (!timerMembers.Contains(name))
                    {
                        IReadOnlyList<string> near = timerMembers.Nearest(name);
                        Error(codes.UnknownMember, $"a timer has no member '{name}'", nameSpan, DidYouMean(near) ?? "a timer has Start(), Stop() and IsRunning", Suggest(near, nameSpan, name));
                    }

                    return ExprResult.Unknown;
                case SymbolKind.Function or SymbolKind.Component or SymbolKind.Style or SymbolKind.Theme or SymbolKind.Service or SymbolKind.Tray or SymbolKind.Test:
                    return ExprResult.Unknown;
            }
        }

        return ResolveValueMember(target, name, nameSpan, kind);
    }

    private ExprResult ResolveNamespaceMember(ExprResult target, string path, string name, SourceSpan nameSpan)
    {
        string qualified = $"{path}.{name}";
        if (registry.FindFunction(path, name) is { } function)
        {
            return new() { Type = BuiltinFunctionType(function), Function = function, Path = qualified };
        }

        if (registry.FindProperty(path, name) is not null)
        {
            return new() { Type = StaticType.Unknown, Path = qualified };
        }

        if (registry.Namespaces.Any(candidate => candidate.StartsWith(qualified + ".", StringComparison.Ordinal)))
        {
            return new() { Type = StaticType.Unknown, Path = qualified, IsNamespace = true };
        }

        if (registry.FindEnumeration(name) is { } enumeration && path == "System")
        {
            return new() { Type = StaticType.Unknown, Enumeration = enumeration, Path = qualified };
        }

        if (!target.IsOpaque && registry.Namespaces.Contains(path))
        {
            IReadOnlyList<string> near = registry.SuggestMembers(path, name);
            Error(codes.UnknownName, $"'{path}' has no function or property '{name}'", nameSpan, DidYouMean(near) ?? $"see 'ctrl docs {path}' for the members of {path}", Suggest(near, nameSpan, name));
            return ExprResult.Unknown;
        }

        return new() { Type = StaticType.Unknown, Path = qualified, IsNamespace = true, IsOpaque = true };
    }

    private ExprResult ResolveEnumerationMember(ExprResult target, string name, SourceSpan nameSpan)
    {
        string enumerationName = target.Symbol?.Resolved.Name ?? target.Enumeration?.Name ?? target.Path ?? string.Empty;
        StaticType type = StaticType.EnumerationOf(enumerationName, target.Symbol?.Resolved is { Kind: SymbolKind.Enumeration } enumeration ? enumeration : null);
        if (name is "Members" or "Parse")
        {
            return new() { Type = StaticType.Function };
        }

        if (target.Symbol?.Resolved is { Kind: SymbolKind.Enumeration } declared)
        {
            if (declared.Members.TryGetValue(name, out Symbol? member))
            {
                AddReference(member, nameSpan, ReferenceKind.Read);
                return new() { Type = type };
            }
        }
        else if (EnumerationMemberNames(type).Contains(name))
        {
            return new() { Type = type };
        }

        IReadOnlyList<string> members = EnumerationMemberNames(type);
        IReadOnlyList<string> near = members.Append("Members").Append("Parse").Nearest(name);
        Error(codes.UnknownMember, $"{enumerationName} has no member '{name}'", nameSpan, DidYouMean(near) ?? $"the members are {string.Join(", ", members)}", Suggest(near, nameSpan, name));
        return new() { Type = type };
    }

    private ExprResult ResolveModuleMember(Symbol alias, string name, SourceSpan nameSpan, ReferenceKind kind)
    {
        if (alias.Members.TryGetValue(name, out Symbol? export))
        {
            AddReference(export, nameSpan, kind);
            return ResultFor(export);
        }

        ReportMissingMember(alias, name, nameSpan, null);
        return ExprResult.Unknown;
    }

    private ExprResult ResolveWindowMember(Symbol window, string name, SourceSpan nameSpan, ReferenceKind kind)
    {
        if (window.Members.TryGetValue(name, out Symbol? node))
        {
            AddReference(node, nameSpan, kind);
            return new() { Type = StaticType.HandleOf("Node"), Symbol = node };
        }

        if (windowMembers.Contains(name) || widgets.WindowProperties.ContainsKey(name))
        {
            return ExprResult.Unknown;
        }

        List<Symbol> shown = [.. ComponentNodes(window)];
        if (shown.Find(candidate => candidate.Name == name) is { } inner)
        {
            AddReference(inner, nameSpan, kind);
            return new() { Type = StaticType.HandleOf("Node"), Symbol = inner };
        }

        IEnumerable<string> asked = window.Syntax is WindowSyntax { IsHidden: true } ? ["Ask"] : [];
        IReadOnlyList<string> near = window.Members.Keys.Concat(shown.Select(candidate => candidate.Name).Distinct()).Concat(windowMembers).Concat(asked).Concat(widgets.WindowProperties.Keys).Nearest(name);
        Error(codes.UnknownMember, $"window '{window.Name}' has no member or named node '{name}'", nameSpan, DidYouMean(near) ?? "name a node with a Name property to reach it from outside", Suggest(near, nameSpan, name));
        return ExprResult.Unknown;
    }

    private IEnumerable<Symbol> ComponentNodes(Symbol window)
    {
        HashSet<Symbol> visited = [];
        Queue<Symbol> pending = new(window.Uses);
        while (pending.TryDequeue(out Symbol? component))
        {
            if (!visited.Add(component))
            {
                continue;
            }

            foreach (Symbol node in component.Members.Values.Where(member => member.Kind == SymbolKind.Node))
            {
                yield return node;
            }

            foreach (Symbol used in component.Uses)
            {
                pending.Enqueue(used);
            }
        }
    }

    private ExprResult ResolveValueMember(ExprResult target, string name, SourceSpan nameSpan, ReferenceKind kind)
    {
        StaticType type = target.Type.IsNullable ? target.Type.WithoutNull() : target.Type;
        if (type is { Kind: StaticTypeKind.Handle, Name: "Window" })
        {
            if (name is "Close" or "Wait")
            {
                return new() { Type = StaticType.Function, WindowMethod = name };
            }

            if (name == "Ask" && target.Path == "thisWindow")
            {
                Error(codes.UnknownMember, "a window handle has no 'Ask'", nameSpan, "call Ask on a hidden window entity, such as Confirm.Ask(); a handle has Wait()");
            }
        }

        switch (type.Kind)
        {
            case StaticTypeKind.Record:
                return ResolveRecordMember(type, name, nameSpan, kind);
            case StaticTypeKind.Unknown or StaticTypeKind.Union or StaticTypeKind.Handle or StaticTypeKind.Enumeration or StaticTypeKind.Function or StaticTypeKind.Command or StaticTypeKind.Null or StaticTypeKind.Boolean or StaticTypeKind.Integer or StaticTypeKind.Float:
                if (type.Kind is StaticTypeKind.Unknown or StaticTypeKind.Union)
                {
                    module.UncertainMembers.Add(new() { Name = name, Span = nameSpan });
                }

                return ExprResult.Unknown;
        }

        string? owner = OwnerOf(type);
        if (owner is null)
        {
            return ExprResult.Unknown;
        }

        if (registry.FindInstanceProperty(owner, name) is not null)
        {
            return new() { Type = name == "Length" ? StaticType.Integer : StaticType.Unknown };
        }

        if (registry.FindMethod(owner, name) is { } method)
        {
            return new() { Type = StaticType.Function, Function = method, Receiver = type, Method = name, Path = $"{owner}.{name}" };
        }

        if (type.Kind == StaticTypeKind.Map)
        {
            return new() { Type = type.Element.OrNull() };
        }

        if (registry.Functions.Any(function => function.IsMethod && function.Owner == owner))
        {
            IReadOnlyList<string> near = registry.SuggestInstanceMembers(owner, name);
            Error(codes.UnknownMember, $"{owner} has no member '{name}'", nameSpan, DidYouMean(near) ?? $"see 'ctrl docs {owner}' for its members", Suggest(near, nameSpan, name));
        }

        return ExprResult.Unknown;
    }

    private ExprResult ResolveRecordMember(StaticType type, string name, SourceSpan nameSpan, ReferenceKind kind)
    {
        if (recordMethods.Contains(name))
        {
            return new() { Type = StaticType.Function, Receiver = type, Method = name, Path = "Record." + name };
        }

        if (DeclarationOf(type) is { Kind: SymbolKind.Record } declared)
        {
            if (declared.Members.TryGetValue(name, out Symbol? field))
            {
                AddReference(field, nameSpan, kind);
                return new() { Type = field.Type };
            }

            IReadOnlyList<string> near = declared.Members.Keys.Concat(recordMethods).Nearest(name);
            Error(codes.UnknownField, $"'{name}' is not a field of {type.Name}", nameSpan, DidYouMean(near) ?? $"the fields are {string.Join(", ", declared.Members.Keys)}", Suggest(near, nameSpan, name));
            return ExprResult.Unknown;
        }

        if (registry.FindRecord(type.Name) is { Fields.Count: > 0 } registered)
        {
            if (registered.IndexOf(name) >= 0)
            {
                return ExprResult.Unknown;
            }

            IReadOnlyList<string> near = registered.Fields.Select(field => field.Name).Concat(recordMethods).Nearest(name);
            Error(codes.UnknownField, $"'{name}' is not a field of {type.Name}", nameSpan, DidYouMean(near) ?? $"the fields are {string.Join(", ", registered.Fields.Select(field => field.Name))}", Suggest(near, nameSpan, name));
        }

        return ExprResult.Unknown;
    }
}
