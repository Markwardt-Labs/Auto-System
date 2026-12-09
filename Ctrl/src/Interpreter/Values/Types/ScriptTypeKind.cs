namespace Markwardt.ControlScript;

/// <summary>
/// The shapes of a <see cref="ScriptType"/> annotation.
/// </summary>
internal enum ScriptTypeKind
{
    /// <summary>
    /// <c>Any</c>: every value.
    /// </summary>
    Any,

    /// <summary>
    /// <c>Null</c>.
    /// </summary>
    Null,

    /// <summary>
    /// <c>Boolean</c>.
    /// </summary>
    Boolean,

    /// <summary>
    /// <c>Integer</c>.
    /// </summary>
    Integer,

    /// <summary>
    /// <c>Float</c>.
    /// </summary>
    Float,

    /// <summary>
    /// <c>Number</c>, which is <c>Integer | Float</c>.
    /// </summary>
    Number,

    /// <summary>
    /// <c>String</c>.
    /// </summary>
    String,

    /// <summary>
    /// <c>Color</c>.
    /// </summary>
    Color,

    /// <summary>
    /// <c>Duration</c>.
    /// </summary>
    Duration,

    /// <summary>
    /// <c>Percent</c>.
    /// </summary>
    Percent,

    /// <summary>
    /// <c>List</c> or <c>List&lt;T&gt;</c>.
    /// </summary>
    List,

    /// <summary>
    /// <c>Map</c> or <c>Map&lt;T&gt;</c>.
    /// </summary>
    Map,

    /// <summary>
    /// <c>Bytes</c>.
    /// </summary>
    Bytes,

    /// <summary>
    /// <c>Set</c>.
    /// </summary>
    Set,

    /// <summary>
    /// <c>Range</c>.
    /// </summary>
    Range,

    /// <summary>
    /// <c>Function</c>.
    /// </summary>
    Function,

    /// <summary>
    /// <c>Command</c>.
    /// </summary>
    Command,

    /// <summary>
    /// <c>Error</c>.
    /// </summary>
    Error,

    /// <summary>
    /// An enumeration.
    /// </summary>
    Enumeration,

    /// <summary>
    /// A record.
    /// </summary>
    Record,

    /// <summary>
    /// A runtime handle such as <c>Window</c>.
    /// </summary>
    Handle,

    /// <summary>
    /// <c>T?</c>.
    /// </summary>
    Nullable,

    /// <summary>
    /// <c>T | U</c>.
    /// </summary>
    Union,
}
