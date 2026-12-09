namespace Markwardt.ControlScript;

/// <summary>
/// What the analyzer learns about an expression: its type, whether it may hold untrusted text, and what it denotes when it names something.
/// </summary>
internal sealed record ExprResult
{
    /// <summary>
    /// Gets the result for something nothing is known about.
    /// </summary>
    public static ExprResult Unknown { get; } = new() { Type = StaticType.Unknown };

    /// <summary>
    /// Gets the static type.
    /// </summary>
    public required StaticType Type { get; init; }

    /// <summary>
    /// Gets a value indicating whether the value may hold text from outside the script.
    /// </summary>
    public bool Tainted { get; init; }

    /// <summary>
    /// Gets the symbol the expression names, if it names one.
    /// </summary>
    public Symbol? Symbol { get; init; }

    /// <summary>
    /// Gets the dotted path of the built-in namespace or function the expression names, such as <c>Desktop.Clipboard</c> or <c>FileSystem.ReadText</c>.
    /// </summary>
    public string? Path { get; init; }

    /// <summary>
    /// Gets a value indicating whether the path names a namespace.
    /// </summary>
    public bool IsNamespace { get; init; }

    /// <summary>
    /// Gets a value indicating whether the library documents the path but the registry does not describe it, so its members cannot be checked.
    /// </summary>
    public bool IsOpaque { get; init; }

    /// <summary>
    /// Gets the registered function the expression names, if any.
    /// </summary>
    public BuiltinFunction? Function { get; init; }

    /// <summary>
    /// Gets the registered enumeration the expression names, if any.
    /// </summary>
    public EnumerationType? Enumeration { get; init; }

    /// <summary>
    /// Gets the registered record the expression names, if any.
    /// </summary>
    public RecordType? Record { get; init; }

    /// <summary>
    /// Gets the receiver type when the expression is a method of a built-in type.
    /// </summary>
    public StaticType? Receiver { get; init; }

    /// <summary>
    /// Gets the window entity whose member the expression names, when it names a checked window method.
    /// </summary>
    public Symbol? Window { get; init; }

    /// <summary>
    /// Gets the name of the window method: <c>Open</c>, <c>Ask</c>, <c>Close</c> or <c>Wait</c>.
    /// </summary>
    public string? WindowMethod { get; init; }

    /// <summary>
    /// Gets the name of the method when the expression is a method of a built-in type.
    /// </summary>
    public string? Method { get; init; }
}
