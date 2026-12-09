namespace Markwardt.ControlScript;

/// <summary>
/// A snapshot of one accessible element.
/// </summary>
internal sealed record AccessibleInfo
{
    /// <summary>
    /// Gets the address of the element.
    /// </summary>
    public required AccessibleRef Reference { get; init; }

    /// <summary>
    /// Gets the accessible name.
    /// </summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>
    /// Gets the <c>AccessibleRole</c> member name, or <see langword="null" /> for a role the language does not name.
    /// </summary>
    public string? Role { get; init; }

    /// <summary>
    /// Gets whether the element is enabled.
    /// </summary>
    public bool IsEnabled { get; init; }

    /// <summary>
    /// Gets whether the element has the keyboard focus.
    /// </summary>
    public bool IsFocused { get; init; }

    /// <summary>
    /// Gets whether the element is a password field, whose text is never reported.
    /// </summary>
    public bool IsPassword { get; init; }

    /// <summary>
    /// Gets the x position in desktop space.
    /// </summary>
    public int X { get; init; }

    /// <summary>
    /// Gets the y position in desktop space.
    /// </summary>
    public int Y { get; init; }

    /// <summary>
    /// Gets the width.
    /// </summary>
    public int Width { get; init; }

    /// <summary>
    /// Gets the height.
    /// </summary>
    public int Height { get; init; }
}
