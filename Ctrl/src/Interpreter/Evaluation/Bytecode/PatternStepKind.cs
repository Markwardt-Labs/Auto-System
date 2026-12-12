namespace Markwardt.ControlScript;

/// <summary>
/// The kinds of step a compiled pattern takes on the value it is matched against.
/// </summary>
internal enum PatternStepKind
{
    /// <summary>The value is a list (a condition; destructuring a value that is not one is an error).</summary>
    IsList,

    /// <summary>The list has exactly <see cref="PatternStep.Count" /> items (a condition).</summary>
    CountIs,

    /// <summary>The list has at least <see cref="PatternStep.Count" /> items (a condition).</summary>
    CountAtLeast,

    /// <summary>The item at <see cref="PatternStep.Count" />, or <c>null</c> past the end.</summary>
    Element,

    /// <summary>The item after a rest, at <see cref="PatternStep.Offset" /> places into the last <see cref="PatternStep.After" /> items.</summary>
    Tail,

    /// <summary>The list of the items between the first <see cref="PatternStep.Before" /> and the last <see cref="PatternStep.After" />.</summary>
    ListRest,

    /// <summary>The value as a map, or <c>null</c> when it is not one (destructuring also takes a record; anything else is an error).</summary>
    AsMap,

    /// <summary>The map has the entry <see cref="PatternStep.Name" /> (a condition).</summary>
    HasEntry,

    /// <summary>The entry <see cref="PatternStep.Name" /> of the map, or <c>null</c> when it has none.</summary>
    Entry,

    /// <summary>A map of the entries other than <see cref="PatternStep.Names" />.</summary>
    MapRest,

    /// <summary>The value when it is a record of the type <see cref="PatternStep.Name" />, or <c>null</c> (destructuring anything else is an error).</summary>
    AsRecord,

    /// <summary>The field <see cref="PatternStep.Name" /> of the record.</summary>
    Field,

    /// <summary>A map of the fields other than <see cref="PatternStep.Names" />.</summary>
    RecordRest,

    /// <summary>The value is an integer, or a number when <see cref="PatternStep.Count" /> is 1 (a condition).</summary>
    Numeric,

    /// <summary>The value equals the enumeration member named by the path <see cref="PatternStep.Name" /> of an enumeration given by the value (a condition).</summary>
    ShorthandMember,
}
