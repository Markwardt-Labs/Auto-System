namespace Markwardt.ControlScript;

/// <summary>
/// Reads and operates other applications through the accessibility interface.
/// </summary>
internal interface IAccessibilityBackend
{
    /// <summary>
    /// Gets why the interface is not available, or <see langword="null" /> when it is or has not been probed.
    /// </summary>
    string? Reason { get; }

    /// <summary>
    /// Checks that the accessibility bus exists and answers.
    /// </summary>
    /// <param name="cancellation">Cancels the probe.</param>
    /// <returns>Whether the interface can be used.</returns>
    ValueTask<bool> Probe(CancellationToken cancellation = default);

    /// <summary>
    /// Lists the applications that expose an accessibility interface.
    /// </summary>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>The application names.</returns>
    ValueTask<IReadOnlyList<string>> Applications(CancellationToken cancellation = default);

    /// <summary>
    /// Searches the tree breadth first.
    /// </summary>
    /// <param name="query">What to look for.</param>
    /// <param name="cancellation">Cancels the search.</param>
    /// <returns>The matches in tree order, at most one unless the query collects all.</returns>
    ValueTask<IReadOnlyList<AccessibleInfo>> Find(AccessibleQuery query, CancellationToken cancellation = default);

    /// <summary>
    /// Lists the children of an element.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>The children.</returns>
    /// <exception cref="ScriptException">A <c>NotFoundError</c> for a stale element.</exception>
    ValueTask<IReadOnlyList<AccessibleInfo>> Children(AccessibleRef element, CancellationToken cancellation = default);

    /// <summary>
    /// Finds the parent of an element.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>The parent, or <see langword="null" /> for an application root.</returns>
    /// <exception cref="ScriptException">A <c>NotFoundError</c> for a stale element.</exception>
    ValueTask<AccessibleInfo?> Parent(AccessibleRef element, CancellationToken cancellation = default);

    /// <summary>
    /// Reads the text of an element.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>The text, empty when the element has none.</returns>
    ValueTask<string> Text(AccessibleRef element, CancellationToken cancellation = default);

    /// <summary>
    /// Reads the numeric value of an element such as a slider.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>The value, or <see langword="null" /> when the element has none.</returns>
    ValueTask<double?> Value(AccessibleRef element, CancellationToken cancellation = default);

    /// <summary>
    /// Performs the default action of an element.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>A task completing when the action was performed.</returns>
    ValueTask Click(AccessibleRef element, CancellationToken cancellation = default);

    /// <summary>
    /// Toggles a check box, toggle button or similar element.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>A task completing when the action was performed.</returns>
    ValueTask Toggle(AccessibleRef element, CancellationToken cancellation = default);

    /// <summary>
    /// Selects an element in its parent.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>A task completing when it was selected.</returns>
    ValueTask Select(AccessibleRef element, CancellationToken cancellation = default);

    /// <summary>
    /// Moves the keyboard focus to an element.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>A task completing when the focus was requested.</returns>
    ValueTask Focus(AccessibleRef element, CancellationToken cancellation = default);

    /// <summary>
    /// Replaces the text of an editable element.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="text">The new text.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>A task completing when the text was set.</returns>
    ValueTask SetText(AccessibleRef element, string text, CancellationToken cancellation = default);
}
