namespace Markwardt.ControlScript;

internal sealed partial class ModuleChecker
{
    private StaticType TypeFromSyntax(TypeSyntax type)
        => type switch
        {
            NamedTypeSyntax named => TypeFromNamed(named),
            UnionTypeSyntax union => StaticType.Union(union.Members.Select(TypeFromSyntax)),
            FunctionTypeSyntax function => TypeFromFunction(function),
            GroupTypeSyntax group => group.IsNullable ? TypeFromSyntax(group.Inner).OrNull() : TypeFromSyntax(group.Inner),
            _ => StaticType.Unknown,
        };

    private StaticType TypeFromFunction(FunctionTypeSyntax function)
    {
        StaticType type = StaticType.FunctionOf(new()
        {
            Parameters = [.. function.Parameters.Select(TypeFromSyntax)],
            Return = function.ReturnType is null ? StaticType.Unknown : TypeFromSyntax(function.ReturnType),
        });
        return function.IsNullable ? type.OrNull() : type;
    }

    private StaticType TypeFromNamed(NamedTypeSyntax named)
    {
        StaticType baseType = ResolveTypeName(named.Name, TextSpan(named.Span.Start.Offset, named.Name.Length));
        if (named.Argument is { } argument)
        {
            StaticType element = TypeFromSyntax(argument);
            baseType = baseType.Kind switch
            {
                StaticTypeKind.List => StaticType.ListOf(element),
                StaticTypeKind.Map => StaticType.MapOf(element),
                _ => baseType,
            };
        }

        return named.IsNullable ? baseType.OrNull() : baseType;
    }

    private StaticType ResolveTypeName(string name, SourceSpan span)
    {
        if (library.Primitive(name) is { } primitive)
        {
            return primitive;
        }

        if (name.Contains('.', StringComparison.Ordinal))
        {
            QualifiedResolution qualified = ResolveDeclared(name, span.Start.Offset, null);
            if (qualified.Symbol is { } member)
            {
                AddReference(member, qualified.Span, ReferenceKind.Read);
                return DeclaredType(member);
            }

            return StaticType.Unknown;
        }

        if (scope.Lookup(name) is { } symbol)
        {
            AddReference(symbol, span, ReferenceKind.Read);
            return DeclaredType(symbol);
        }

        if (registry.FindEnumeration(name) is not null)
        {
            return StaticType.EnumerationOf(name);
        }

        if (registry.FindRecord(name) is not null)
        {
            return StaticType.RecordOf(name);
        }

        if (library.IsType(name) || library.EnumerationMembers(name) is not null || widgets.Find(name) is not null)
        {
            return library.EnumerationMembers(name) is not null ? StaticType.EnumerationOf(name) : StaticType.HandleOf(name);
        }

        IReadOnlyList<string> near = NearestOrRenamed(name, TypeCandidates());
        Error(codes.UnknownName, $"unknown type '{name}'", span, DidYouMean(near), Suggest(near, span, name));
        return StaticType.Unknown;
    }

    private StaticType DeclaredType(Symbol symbol)
    {
        Symbol resolved = symbol.Resolved;
        return resolved.Kind switch
        {
            SymbolKind.Record => StaticType.RecordOf(resolved.Name, resolved),
            SymbolKind.Enumeration => StaticType.EnumerationOf(resolved.Name, resolved),
            _ => StaticType.Unknown,
        };
    }

    private IEnumerable<string> TypeCandidates()
        => VisibleNames().Where(name => name.Length > 0 && char.IsUpper(name[0])).Concat(registry.Enumerations.Select(item => item.Name)).Concat(registry.Records.Select(item => item.Name)).Concat(services.Protected.TypeNames);

    private bool IsEnumerationType(StaticType type)
        => type.Kind == StaticTypeKind.Enumeration;

    private Symbol? DeclarationOf(StaticType type)
        => type.Declaration ?? scope.Lookup(type.Name)?.Resolved;

    private IReadOnlyList<string> EnumerationMemberNames(StaticType type)
    {
        string enumeration = type.Name;
        if (DeclarationOf(type) is { Kind: SymbolKind.Enumeration } declared)
        {
            return [.. declared.Members.Keys];
        }

        if (registry.FindEnumeration(enumeration) is { } registered)
        {
            return [.. registered.Members.Select(member => member.Name)];
        }

        return library.EnumerationMembers(enumeration) ?? [];
    }

    private ExprResult ResultFor(Symbol symbol)
    {
        Symbol resolved = symbol.Resolved;
        StaticType type = resolved.Kind switch
        {
            SymbolKind.Function => DeclaredFunctionType(resolved),
            SymbolKind.Record or SymbolKind.Enumeration or SymbolKind.Namespace or SymbolKind.Component or SymbolKind.Style or SymbolKind.Theme => StaticType.Unknown,
            _ => resolved.Type,
        };
        return new() { Type = type, Symbol = symbol, Tainted = resolved.IsTainted };
    }

    private ExprResult ResolveName(string name, SourceSpan span, ReferenceKind kind)
    {
        if (scope.Lookup(name) is { } symbol)
        {
            AddReference(symbol, span, kind);
            return ResultFor(symbol);
        }

        if (registry.FindFunction(string.Empty, name) is { } global)
        {
            return new() { Type = BuiltinFunctionType(global), Function = global, Path = name };
        }

        if (registry.Namespaces.Contains(name))
        {
            return new() { Type = StaticType.Unknown, Path = name, IsNamespace = true };
        }

        if (registry.FindEnumeration(name) is { } enumeration)
        {
            return new() { Type = StaticType.Unknown, Enumeration = enumeration, Path = name };
        }

        if (registry.FindRecord(name) is { } record)
        {
            return new() { Type = StaticType.Unknown, Record = record, Path = name };
        }

        if (library.IsNamespace(name))
        {
            return new() { Type = StaticType.Unknown, Path = name, IsNamespace = true, IsOpaque = true };
        }

        if (library.EnumerationMembers(name) is not null)
        {
            return new() { Type = StaticType.Unknown, Path = name, IsOpaque = true };
        }

        if (library.IsType(name) || library.IsGlobal(name))
        {
            StaticType type = name switch
            {
                "arguments" => StaticType.ListOf(StaticType.Text),
                "thisWindow" => StaticType.HandleOf("Window"),
                _ => StaticType.Unknown,
            };
            return new() { Type = type, Path = name, IsOpaque = true };
        }

        IReadOnlyList<string> near = NearestOrRenamed(name, NameCandidates());
        Error(codes.UnknownName, $"unknown name '{name}'", span, DidYouMean(near), Suggest(near, span, name));
        return ExprResult.Unknown;
    }

    private IEnumerable<string> NameCandidates()
        => VisibleNames()
            .Concat(registry.Namespaces)
            .Concat(registry.Functions.Where(function => function.Owner.Length == 0).Select(function => function.Name))
            .Concat(registry.Enumerations.Select(item => item.Name))
            .Concat(registry.Records.Select(item => item.Name));
}
