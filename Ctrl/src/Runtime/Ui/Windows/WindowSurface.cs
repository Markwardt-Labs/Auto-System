namespace Markwardt.ControlScript;

/// <summary>
/// The operations a window instance needs on its platform window. Calls are safe from any thread and are carried out on the UI thread.
/// </summary>
internal interface IWindowSurface
{
    /// <summary>
    /// Gets the logical width of the window.
    /// </summary>
    int Width { get; }

    /// <summary>
    /// Gets the logical height of the window.
    /// </summary>
    int Height { get; }

    /// <summary>
    /// Gets whether the window is maximized.
    /// </summary>
    bool IsMaximized { get; }

    /// <summary>
    /// Gets whether the window is minimized.
    /// </summary>
    bool IsMinimized { get; }

    /// <summary>
    /// Gets whether the window has keyboard focus.
    /// </summary>
    bool IsFocused { get; }

    /// <summary>
    /// Gets the platform window. Only code that runs on the UI thread may use it.
    /// </summary>
    IPlatformWindow Platform { get; }

    /// <summary>
    /// Applies a window property that changed after the window was created.
    /// </summary>
    /// <param name="name">The property name (<c>Title</c>, <c>Width</c>, <c>Resizable</c>, ...).</param>
    /// <param name="values">The current values of every window property.</param>
    void Apply(string name, IReadOnlyDictionary<string, ScriptValue> values);

    /// <summary>
    /// Minimizes the window.
    /// </summary>
    void Minimize();

    /// <summary>
    /// Maximizes the window.
    /// </summary>
    void Maximize();

    /// <summary>
    /// Restores the window from minimized or maximized.
    /// </summary>
    void Restore();

    /// <summary>
    /// Raises the window and asks for keyboard focus.
    /// </summary>
    void Focus();

    /// <summary>
    /// Moves keyboard focus to a node of the window.
    /// </summary>
    /// <param name="node">The node.</param>
    void FocusNode(SceneNode node);

    /// <summary>
    /// Destroys the platform window without asking.
    /// </summary>
    /// <returns>A task completing when the UI thread has destroyed it.</returns>
    ValueTask Destroy();

    /// <summary>
    /// Marks the scene as changed so the next frame styles, lays out and paints again.
    /// </summary>
    void Invalidate();
}
