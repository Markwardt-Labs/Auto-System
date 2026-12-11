namespace Markwardt.ControlScript;

/// <summary>
/// The kinds of static type the analyzer works with.
/// </summary>
internal enum StaticTypeKind
{
    /// <summary>Nothing is known, which is compatible with everything.</summary>
    Unknown,

    /// <summary>The null value.</summary>
    Null,

    /// <summary>A condition.</summary>
    Condition,

    /// <summary>An integer.</summary>
    Integer,

    /// <summary>A float.</summary>
    Number,

    /// <summary>A string.</summary>
    Text,

    /// <summary>A color.</summary>
    Color,

    /// <summary>A duration.</summary>
    Duration,

    /// <summary>A percent.</summary>
    Percent,

    /// <summary>A list with an optional element type.</summary>
    List,

    /// <summary>A map with an optional value type.</summary>
    Map,

    /// <summary>A set.</summary>
    Set,

    /// <summary>Bytes.</summary>
    Bytes,

    /// <summary>A range.</summary>
    Range,

    /// <summary>A function.</summary>
    Function,

    /// <summary>A command.</summary>
    Command,

    /// <summary>An error value.</summary>
    Error,

    /// <summary>A member of a named enumeration.</summary>
    Enumeration,

    /// <summary>A value of a named record.</summary>
    Record,

    /// <summary>A handle of a named kind, such as a window or a process.</summary>
    Handle,

    /// <summary>One of several types.</summary>
    Union,
}
