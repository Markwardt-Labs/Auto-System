namespace Markwardt.ControlScript;

/// <summary>
/// An enumeration, built in or declared by a script: a fixed set of named members.
/// </summary>
internal sealed class EnumerationType : TypeValue
{
    /// <summary>
    /// Creates an enumeration.
    /// </summary>
    /// <param name="name">The enumeration name.</param>
    /// <param name="members">The member names in declaration order, each with an optional value (default: its position).</param>
    /// <exception cref="ScriptException">A member name is repeated.</exception>
    public EnumerationType(string name, IEnumerable<KeyValuePair<string, ScriptValue?>> members)
    {
        Name = name;
        List<EnumerationMember> list = [];
        foreach (KeyValuePair<string, ScriptValue?> definition in members)
        {
            EnumerationMember member = new(this, definition.Key, definition.Value ?? new IntegerValue(list.Count), list.Count);
            if (!byName.TryAdd(member.Name, member))
            {
                throw ScriptException.ValueError($"Enumeration {name} declares member {member.Name} twice");
            }

            list.Add(member);
        }

        Members = list;
    }

    private readonly Dictionary<string, EnumerationMember> byName = new(StringComparer.Ordinal);

    /// <inheritdoc />
    public override string Name { get; }

    /// <summary>
    /// Gets the members in declaration order.
    /// </summary>
    public IReadOnlyList<EnumerationMember> Members { get; }

    /// <inheritdoc />
    public override string TypeName => "Enumeration";

    /// <summary>
    /// Finds a member by exact name.
    /// </summary>
    /// <param name="name">The member name.</param>
    /// <returns>The member, or <see langword="null" />.</returns>
    public EnumerationMember? Find(string name)
        => byName.GetValueOrDefault(name);

    /// <summary>
    /// Gets a member by name.
    /// </summary>
    /// <param name="name">The member name.</param>
    /// <returns>The member.</returns>
    /// <exception cref="ScriptException">There is no such member.</exception>
    public EnumerationMember Member(string name)
        => Find(name) ?? throw ScriptException.ValueError($"{Name} has no member '{name}'.{byName.Keys.DidYouMean(name)}");

    /// <summary>
    /// Turns external text into a member by name (exact, then ignoring case).
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="fallback">The value returned for unknown text, or <see langword="null" /> to throw.</param>
    /// <returns>The member or the fallback.</returns>
    /// <exception cref="ScriptException">The name is unknown and there is no fallback.</exception>
    public ScriptValue Parse(string text, ScriptValue? fallback = null)
    {
        EnumerationMember? member = Find(text.Trim());
        if (member is null)
        {
            List<EnumerationMember> matches = [.. Members.Where(candidate => string.Equals(candidate.Name, text.Trim(), StringComparison.OrdinalIgnoreCase))];
            member = matches.Count == 1 ? matches[0] : null;
        }

        return member ?? fallback ?? throw ScriptException.ValueError($"'{text}' is not a member of {Name}.{byName.Keys.DidYouMean(text.Trim())}");
    }

    /// <inheritdoc />
    public override ScriptValue GetMember(string name)
    {
        if (Find(name) is EnumerationMember member)
        {
            return member;
        }

        return name switch
        {
            "Members" => new FunctionValue(new NativeCallable($"{Name}.Members", (_, _) => ValueTask.FromResult<ScriptValue>(ListValue.Of(Members)))),
            "Parse" => new FunctionValue(new NativeCallable($"{Name}.Parse", ParseCall)),
            _ => throw ScriptException.TypeError($"Enumeration {Name} has no member '{name}'.{byName.Keys.Append("Members").Append("Parse").DidYouMean(name)}"),
        };
    }

    private ValueTask<ScriptValue> ParseCall(CallArguments arguments, CancellationToken cancellation = default)
    {
        if (arguments.Positional.Count == 0 || arguments.Positional[0] is not StringValue text)
        {
            throw ScriptException.TypeError($"{Name}.Parse expects text");
        }

        ScriptValue? fallback = arguments.Positional.Count > 1 ? arguments.Positional[1] : arguments.Named.Where(pair => pair.Key == "fallback").Select(pair => pair.Value).FirstOrDefault();
        return ValueTask.FromResult(Parse(text.Text, fallback));
    }
}
