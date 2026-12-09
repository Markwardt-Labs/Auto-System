namespace Markwardt.ControlScript;

/// <summary>
/// Why the machine stopped running instructions.
/// </summary>
internal enum Pause
{
    /// <summary>The call it was started for has returned.</summary>
    Done,

    /// <summary>A value is being waited for.</summary>
    Value,

    /// <summary>Syntax the interpreter runs has suspended.</summary>
    Flow,

    /// <summary>The next item of a stream is being waited for.</summary>
    Item,

    /// <summary>A stream is closing.</summary>
    Close,
}
