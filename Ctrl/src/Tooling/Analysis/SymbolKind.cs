namespace Markwardt.ControlScript;

/// <summary>
/// What a symbol declares.
/// </summary>
internal enum SymbolKind
{
    /// <summary>A function.</summary>
    Function,

    /// <summary>A window entity.</summary>
    Window,

    /// <summary>A component entity.</summary>
    Component,

    /// <summary>A record declaration.</summary>
    Record,

    /// <summary>An enumeration declaration.</summary>
    Enumeration,

    /// <summary>A named style.</summary>
    Style,

    /// <summary>A theme.</summary>
    Theme,

    /// <summary>A timer.</summary>
    Timer,

    /// <summary>A service.</summary>
    Service,

    /// <summary>A tray.</summary>
    Tray,

    /// <summary>A test.</summary>
    Test,

    /// <summary>A <c>let</c> or <c>constant</c> value.</summary>
    Value,

    /// <summary>A state.</summary>
    State,

    /// <summary>A derived value.</summary>
    Derive,

    /// <summary>A parameter.</summary>
    Parameter,

    /// <summary>A loop variable, pattern binding, lambda parameter or catch variable.</summary>
    Binding,

    /// <summary>A namespace introduced by <c>import ... as</c>.</summary>
    Namespace,

    /// <summary>A field of a record.</summary>
    Field,

    /// <summary>A member of an enumeration.</summary>
    Member,

    /// <summary>A named node of a window or component.</summary>
    Node,

    /// <summary>A name brought in by an import.</summary>
    Import,
}
