namespace Markwardt.ControlScript;

/// <summary>
/// One entity or declaration in an outline.
/// </summary>
internal sealed record OutlineEntry
{
    /// <summary>
    /// Gets the kind, such as <c>function</c>, <c>window</c>, <c>state</c> or, for a node, its widget.
    /// </summary>
    public required string Kind { get; init; }

    /// <summary>
    /// Gets the name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the path the entry is addressed by in other commands.
    /// </summary>
    public required string Path { get; init; }

    /// <summary>
    /// Gets the parameters as written, such as <c>first</c> or <c>second = 1</c>.
    /// </summary>
    public IReadOnlyList<string> Parameters { get; init; } = [];

    /// <summary>
    /// Gets the widget or component a named style is for, as written, or null.
    /// </summary>
    public string? Target { get; init; }

    /// <summary>
    /// Gets the bases of a style or theme, as written after <c>extends</c>.
    /// </summary>
    public IReadOnlyList<string> Extends { get; init; } = [];

    /// <summary>
    /// Gets the slots a component declares, written as in the script: <c>slot</c> or <c>slot Header</c>.
    /// </summary>
    public IReadOnlyList<string> Slots { get; init; } = [];

    /// <summary>
    /// Gets the fields of a record or the members of an enumeration, as written.
    /// </summary>
    public IReadOnlyList<string> Fields { get; init; } = [];

    /// <summary>
    /// Gets the return type or annotation as written, or null.
    /// </summary>
    public string? Type { get; init; }

    /// <summary>
    /// Gets the doc comment text, or null. It originates in the script, so it is untrusted.
    /// </summary>
    public string? Documentation { get; init; }

    /// <summary>
    /// Gets the modifiers that were written, such as <c>private</c>, <c>hidden</c>, <c>persisted</c> or <c>secret</c>.
    /// </summary>
    public IReadOnlyList<string> Modifiers { get; init; } = [];

    /// <summary>
    /// Gets the first line of the entry, including its doc comment.
    /// </summary>
    public required int StartLine { get; init; }

    /// <summary>
    /// Gets the last line of the entry.
    /// </summary>
    public required int EndLine { get; init; }

    /// <summary>
    /// Gets the named nodes of a window, component or tray.
    /// </summary>
    public IReadOnlyList<OutlineEntry> Nodes { get; init; } = [];
}
