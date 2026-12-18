namespace Markwardt.ControlScript;

/// <summary>
/// Resolves type annotations to <see cref="ScriptType"/> values.
/// </summary>
internal interface ITypeResolver
{
    /// <summary>
    /// Resolves an annotation written in a script, looking enumerations and records up in the scope.
    /// </summary>
    /// <param name="syntax">The annotation.</param>
    /// <param name="scope">The scope the annotation is written in.</param>
    /// <returns>The type. A record or handle name that cannot be found fails when the type is first used.</returns>
    ScriptType Resolve(TypeSyntax syntax, IScriptScope scope);

    /// <summary>
    /// Resolves the type name written in a built-in signature (<c>KeyStyle</c>, <c>List&lt;WindowButton&gt;</c>, <c>Duration?</c>).
    /// </summary>
    /// <param name="typeName">The type text.</param>
    /// <returns>The type, or <see langword="null" /> when a name is not known.</returns>
    ScriptType? ResolveBuiltin(string typeName);
}

/// <summary>
/// The default type resolver.
/// </summary>
/// <param name="registry">The registry that supplies built-in enumerations and records.</param>
internal sealed class TypeResolver(IBuiltinRegistry registry) : ITypeResolver
{
    private readonly HashSet<string> handleNames = new(["Window", "Node", "Instance", "Process", "Task", "Timer", "Canvas", "Stream", "Database", "Hotkey", "AccessibleElement", "DbusProxy", "NodeSet", "Theme", "Gradient", "TerminalSession"], StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, ScriptType?> builtinCache = new(StringComparer.Ordinal);

    private ScriptType ResolveName(string name, TypeSyntax? argument, IScriptScope scope)
    {
        if (argument is not null && name is "List" or "Map")
        {
            ScriptType element = Resolve(argument!, scope);
            return name == "List" ? ScriptType.ListOf(element) : ScriptType.MapOf(element);
        }

        if (ScriptType.FromName(name) is ScriptType primitive && !name.Contains('.', StringComparison.Ordinal))
        {
            return primitive;
        }

        ScriptValue? found = scope.FindQualified(name);
        switch (found)
        {
            case EnumerationType enumeration:
                return ScriptType.ForEnumeration(enumeration);
            case RecordType record:
                return ScriptType.ForRecord(record.Name, () => record);
        }

        string last = name[(name.LastIndexOf('.') + 1)..];
        if (!name.Contains('.', StringComparison.Ordinal) && handleNames.Contains(name))
        {
            return ScriptType.ForHandle(name);
        }

        if (found is null && !name.Contains('.', StringComparison.Ordinal))
        {
            if (registry.FindEnumeration(name) is EnumerationType builtinEnumeration)
            {
                return ScriptType.ForEnumeration(builtinEnumeration);
            }

            if (registry.FindRecord(name) is RecordType builtinRecord)
            {
                return ScriptType.ForRecord(name, () => builtinRecord);
            }
        }

        return ScriptType.ForRecord(last, () => scope.FindQualified(name) as RecordType ?? throw ScriptException.ReferenceError($"Unknown type '{name}'"));
    }

    private ScriptType ResolveFunction(FunctionTypeSyntax syntax, IScriptScope scope)
        => ScriptType.FunctionOf(new FunctionSignature
        {
            Parameters = [.. syntax.Parameters.Select(parameter => Resolve(parameter, scope))],
            ReturnType = syntax.ReturnType is null ? null : Resolve(syntax.ReturnType, scope),
        });

    private ScriptType Nullable(ScriptType type, bool isNullable)
        => isNullable ? ScriptType.NullableOf(type) : type;

    /// <inheritdoc />
    public ScriptType Resolve(TypeSyntax syntax, IScriptScope scope)
        => syntax switch
        {
            UnionTypeSyntax union => ScriptType.UnionOf(union.Members.Select(member => Resolve(member, scope))),
            NamedTypeSyntax named => named.IsNullable ? ScriptType.NullableOf(ResolveName(named.Name, named.Argument, scope)) : ResolveName(named.Name, named.Argument, scope),
            FunctionTypeSyntax function => Nullable(ResolveFunction(function, scope), function.IsNullable),
            GroupTypeSyntax group => Nullable(Resolve(group.Inner, scope), group.IsNullable),
            _ => ScriptType.Any,
        };

    /// <inheritdoc />
    public ScriptType? ResolveBuiltin(string typeName)
        => builtinCache.GetOrAdd(typeName, ParseBuiltin);

    private ScriptType? ParseBuiltin(string text)
    {
        string[] alternatives = text.Split('|', StringSplitOptions.TrimEntries);
        if (alternatives.Length > 1)
        {
            List<ScriptType> members = [];
            foreach (string alternative in alternatives)
            {
                if (ParseBuiltin(alternative) is not ScriptType member)
                {
                    return null;
                }

                members.Add(member);
            }

            return ScriptType.UnionOf(members);
        }

        string name = text.Trim();
        if (name.EndsWith('?'))
        {
            return ParseBuiltin(name[..^1]) is ScriptType inner ? ScriptType.NullableOf(inner) : null;
        }

        int open = name.IndexOf('<', StringComparison.Ordinal);
        if (open > 0 && name.EndsWith('>'))
        {
            ScriptType? element = ParseBuiltin(name[(open + 1)..^1]);
            return element is null ? null : name[..open] == "List" ? ScriptType.ListOf(element) : name[..open] == "Map" ? ScriptType.MapOf(element) : ScriptType.FromName(name[..open]);
        }

        return ScriptType.FromName(name)
            ?? (registry.FindEnumeration(name) is EnumerationType enumeration ? ScriptType.ForEnumeration(enumeration) : null)
            ?? (registry.FindRecord(name) is RecordType record ? ScriptType.ForRecord(name, () => record) : null)
            ?? (handleNames.Contains(name) ? ScriptType.ForHandle(name) : null);
    }
}
