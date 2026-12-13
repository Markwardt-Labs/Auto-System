namespace Markwardt.ControlScript;

/// <summary>
/// Keeps records and enumerations usable across a hot reload: one declared as before stays the same type, so values made before the reload, or by tasks still running old code, pass the new annotations, and values of one that
/// changed are converted when they are carried over.
/// </summary>
internal interface IReloadTypes
{
    /// <summary>
    /// Notes the enumerations of the running program, before the new one is loaded.
    /// </summary>
    /// <param name="previous">The running program.</param>
    void Remember(IScriptProgram previous);

    /// <summary>
    /// Gets the type to declare for an enumeration of the new program: the running one when its members are the same.
    /// </summary>
    /// <param name="modulePath">The declaring file.</param>
    /// <param name="declared">The type just read from the new source.</param>
    /// <returns>The type to use.</returns>
    EnumerationType Keep(string modulePath, EnumerationType declared);

    /// <summary>
    /// Gives each record of the new program that is laid out as before the identity of the running one.
    /// </summary>
    /// <param name="previous">The running program.</param>
    /// <param name="next">The new program.</param>
    void Match(IScriptProgram previous, IScriptProgram next);

    /// <summary>
    /// Brings a value of the running program to the declarations of the new one, as far as its fields and members allow.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The value itself when nothing in it was declared differently, else a converted copy.</returns>
    ScriptValue Upgrade(ScriptValue value);
}

/// <inheritdoc />
internal sealed class ReloadTypes : IReloadTypes
{
    private readonly Dictionary<string, EnumerationType> enumerations = new(StringComparer.Ordinal);
    private readonly Dictionary<EnumerationType, EnumerationType> changedEnumerations = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<string, RecordType> changedRecords = new(StringComparer.Ordinal);

    /// <inheritdoc />
    public void Remember(IScriptProgram previous)
    {
        foreach (EnumerationDefinition definition in previous.Definitions.OfType<EnumerationDefinition>())
        {
            enumerations[$"{definition.ModulePath}::{definition.Name}"] = definition.Type;
        }
    }

    /// <inheritdoc />
    public EnumerationType Keep(string modulePath, EnumerationType declared)
    {
        if (!enumerations.TryGetValue($"{modulePath}::{declared.Name}", out EnumerationType? earlier))
        {
            return declared;
        }

        if (earlier.Members.Count == declared.Members.Count && earlier.Members.Zip(declared.Members).All(pair => pair.First.Name == pair.Second.Name && pair.First.Value.ValueEquals(pair.Second.Value)))
        {
            return earlier;
        }

        changedEnumerations[earlier] = declared;
        return declared;
    }

    /// <inheritdoc />
    public void Match(IScriptProgram previous, IScriptProgram next)
    {
        Dictionary<string, RecordType> earlier = previous.Definitions.OfType<RecordDefinition>().GroupBy(definition => definition.Type.Declaration!, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First().Type, StringComparer.Ordinal);
        Dictionary<RecordType, RecordType> same = new(ReferenceEqualityComparer.Instance);
        List<RecordType> declared = [.. next.Definitions.OfType<RecordDefinition>().Select(definition => definition.Type)];
        foreach (RecordType record in declared)
        {
            if (earlier.TryGetValue(record.Declaration!, out RecordType? old) && old.Fields.Count == record.Fields.Count && old.Fields.Zip(record.Fields).All(pair => pair.First.Name == pair.Second.Name && pair.First.IsKey == pair.Second.IsKey))
            {
                same[record] = old;
            }
        }

        // Records may refer to each other, so all are taken to match and those with a field that does not are struck out until none is left to strike.
        while (same.Keys.FirstOrDefault(record => !same[record].Fields.Zip(record.Fields).All(pair => Matches(pair.First.Type, pair.Second.Type, same))) is { } different)
        {
            same.Remove(different);
        }

        foreach (RecordType record in declared)
        {
            if (same.TryGetValue(record, out RecordType? old))
            {
                record.Continue(old);
            }
            else if (earlier.ContainsKey(record.Declaration!))
            {
                changedRecords[record.Declaration!] = record;
            }
        }
    }

    /// <inheritdoc />
    public ScriptValue Upgrade(ScriptValue value)
        => changedRecords.Count == 0 && changedEnumerations.Count == 0 ? value : Upgrade(value, new(ReferenceEqualityComparer.Instance));

    private bool Matches(ScriptType? earlier, ScriptType? later, Dictionary<RecordType, RecordType> same)
    {
        if (earlier is null || later is null)
        {
            return earlier is null && later is null;
        }

        if (earlier.Kind != later.Kind)
        {
            return false;
        }

        return later.Kind switch
        {
            ScriptTypeKind.Record => ReferenceEquals(earlier.Record, later.Record) || (same.TryGetValue(later.Record!, out RecordType? old) && ReferenceEquals(old, earlier.Record)),
            ScriptTypeKind.Enumeration => ReferenceEquals(earlier.Enumeration, later.Enumeration),
            ScriptTypeKind.List or ScriptTypeKind.Map or ScriptTypeKind.Nullable => Matches(earlier.Element, later.Element, same),
            ScriptTypeKind.Union => earlier.Members.Count == later.Members.Count && earlier.Members.Zip(later.Members).All(pair => Matches(pair.First, pair.Second, same)),
            _ => earlier.Describe() == later.Describe(),
        };
    }

    private ScriptValue Upgrade(ScriptValue value, Dictionary<ScriptValue, ScriptValue> seen)
    {
        ScriptException.EnsureStack();
        if (seen.TryGetValue(value, out ScriptValue? done))
        {
            return done;
        }

        // Stands for itself while its items are read, which ends a value that contains itself.
        seen[value] = value;
        ScriptValue result = value switch
        {
            EnumerationMember member when changedEnumerations.TryGetValue(member.Type, out EnumerationType? later) => later.Find(member.Name) ?? value,
            RecordValue record => UpgradeRecord(record, seen),
            ListValue list => UpgradeList(list, seen),
            MapValue map => UpgradeMap(map, seen),
            SetValue set => UpgradeSet(set, seen),
            _ => value,
        };
        seen[value] = result;
        return result;
    }

    private ScriptValue UpgradeRecord(RecordValue record, Dictionary<ScriptValue, ScriptValue> seen)
    {
        ScriptValue[] fields = [.. Enumerable.Range(0, record.Type.Fields.Count).Select(record.GetAt)];
        ScriptValue[] upgraded = [.. fields.Select(field => Upgrade(field, seen))];
        bool changed = !fields.SequenceEqual(upgraded, ReferenceEqualityComparer.Instance);
        RecordValue current = changed ? new RecordValue(record.Type, upgraded) : record;
        if (record.Type.Declaration is null || !changedRecords.TryGetValue(record.Type.Declaration, out RecordType? later) || record.Type.IsSameAs(later))
        {
            return current;
        }

        try
        {
            return later.FromMap(current.ToMap());
        }
        catch (ScriptException)
        {
            // A new field without a default, for example. The annotation of the state then rejects the value and it starts afresh.
            return current;
        }
    }

    private ScriptValue UpgradeList(ListValue list, Dictionary<ScriptValue, ScriptValue> seen)
    {
        ScriptValue[] items = [.. list.Items];
        ScriptValue[] upgraded = [.. items.Select(item => Upgrade(item, seen))];
        return items.SequenceEqual(upgraded, ReferenceEqualityComparer.Instance) ? list : ListValue.Of(upgraded);
    }

    private ScriptValue UpgradeMap(MapValue map, Dictionary<ScriptValue, ScriptValue> seen)
    {
        List<KeyValuePair<string, ScriptValue>> entries = [.. map.Entries];
        List<KeyValuePair<string, ScriptValue>> upgraded = [.. entries.Select(entry => new KeyValuePair<string, ScriptValue>(entry.Key, Upgrade(entry.Value, seen)))];
        if (entries.Zip(upgraded).All(pair => ReferenceEquals(pair.First.Value, pair.Second.Value)))
        {
            return map;
        }

        MapValue result = new();
        foreach (KeyValuePair<string, ScriptValue> entry in upgraded)
        {
            result.Entries[entry.Key] = entry.Value;
        }

        return result;
    }

    private ScriptValue UpgradeSet(SetValue set, Dictionary<ScriptValue, ScriptValue> seen)
    {
        ScriptValue[] items = [.. set.Items];
        ScriptValue[] upgraded = [.. items.Select(item => Upgrade(item, seen))];
        return items.SequenceEqual(upgraded, ReferenceEqualityComparer.Instance) ? set : SetValue.Of(upgraded);
    }
}
