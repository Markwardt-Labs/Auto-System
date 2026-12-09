namespace Markwardt.ControlScript;

/// <summary>
/// Receives the high-level UI events of one window from its <see cref="IWindowController" />. Every member has an empty default, so an implementation overrides only what it needs. Pointer and key events name the innermost target; bubbling is the receiver's job.
/// </summary>
internal interface IWindowObserver
{
    /// <summary>
    /// A pointer button went down on a node.
    /// </summary>
    /// <param name="node">The innermost node under the pointer.</param>
    /// <param name="args">The event payload.</param>
    void Press(SceneNode node, UiPointerArgs args)
    {
    }

    /// <summary>
    /// A pointer button went up.
    /// </summary>
    /// <param name="node">The node the button was pressed on.</param>
    /// <param name="args">The event payload.</param>
    void Release(SceneNode node, UiPointerArgs args)
    {
    }

    /// <summary>
    /// The left button was pressed and released on the same node, which is enabled.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="args">The event payload.</param>
    void Click(SceneNode node, UiPointerArgs args)
    {
    }

    /// <summary>
    /// A second quick click completed on a node, raised after the <see cref="Click" /> of that click.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="args">The event payload.</param>
    void DoubleClick(SceneNode node, UiPointerArgs args)
    {
    }

    /// <summary>
    /// The right button was pressed and released on the same node.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="args">The event payload.</param>
    void RightClick(SceneNode node, UiPointerArgs args)
    {
    }

    /// <summary>
    /// The pointer moved over a node.
    /// </summary>
    /// <param name="node">The innermost node under the pointer.</param>
    /// <param name="args">The event payload.</param>
    void PointerMove(SceneNode node, UiPointerArgs args)
    {
    }

    /// <summary>
    /// The pointer entered a node or one of its descendants.
    /// </summary>
    /// <param name="node">The node, outermost first.</param>
    /// <param name="args">The event payload.</param>
    void PointerEnter(SceneNode node, UiPointerArgs args)
    {
    }

    /// <summary>
    /// The pointer left a node and all of its descendants.
    /// </summary>
    /// <param name="node">The node, innermost first.</param>
    /// <param name="args">The event payload.</param>
    void PointerLeave(SceneNode node, UiPointerArgs args)
    {
    }

    /// <summary>
    /// The wheel scrolled over a node.
    /// </summary>
    /// <param name="node">The innermost node under the pointer.</param>
    /// <param name="args">The event payload.</param>
    /// <returns>True when the event was handled, which stops the default scrolling.</returns>
    bool Wheel(SceneNode node, UiWheelArgs args)
        => false;

    /// <summary>
    /// A key went down.
    /// </summary>
    /// <param name="node">The focused node, or the root when nothing has focus.</param>
    /// <param name="args">The event payload.</param>
    /// <returns>True when the event was handled, which stops default behavior such as moving focus or editing text.</returns>
    bool KeyDown(SceneNode node, UiKeyArgs args)
        => false;

    /// <summary>
    /// A key went up.
    /// </summary>
    /// <param name="node">The focused node, or the root when nothing has focus.</param>
    /// <param name="args">The event payload.</param>
    void KeyUp(SceneNode node, UiKeyArgs args)
    {
    }

    /// <summary>
    /// Text was typed or committed by an input method.
    /// </summary>
    /// <param name="node">The focused node, or the root when nothing has focus.</param>
    /// <param name="text">The text.</param>
    void TextInput(SceneNode node, string text)
    {
    }

    /// <summary>
    /// An input method is composing text that is not committed yet. Only reported for nodes that accept text without being text widgets.
    /// </summary>
    /// <param name="node">The focused node.</param>
    /// <param name="text">The text being composed, empty when the composition ended.</param>
    void Composition(SceneNode node, string text)
    {
    }

    /// <summary>
    /// The user changed a property of a node: <c>Value</c> of an input, text area or slider, <c>Checked</c> of a check box or switch, <c>SelectedIndex</c> of a tab view, <c>Ratio</c> of a splitter.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="property">The property name.</param>
    /// <param name="value">The new value, already stored on the node.</param>
    void Changed(SceneNode node, string property, object? value)
    {
    }

    /// <summary>
    /// Enter was pressed in an input.
    /// </summary>
    /// <param name="node">The input.</param>
    /// <param name="value">The current text.</param>
    void Submit(SceneNode node, string value)
    {
    }

    /// <summary>
    /// The user scrolled a scroll container, list or table; the offsets are already stored on the node.
    /// </summary>
    /// <param name="node">The container.</param>
    /// <param name="x">The horizontal offset.</param>
    /// <param name="y">The vertical offset.</param>
    void Scrolled(SceneNode node, double x, double y)
    {
    }

    /// <summary>
    /// A node gained or lost keyboard focus.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="gained">True when it gained focus.</param>
    void FocusChanged(SceneNode node, bool gained)
    {
    }

    /// <summary>
    /// The window gained or lost keyboard focus.
    /// </summary>
    /// <param name="gained">True when it gained focus.</param>
    void WindowFocusChanged(bool gained)
    {
    }

    /// <summary>
    /// The window was resized.
    /// </summary>
    /// <param name="width">The logical width.</param>
    /// <param name="height">The logical height.</param>
    void Resized(int width, int height)
    {
    }

    /// <summary>
    /// The user asked to close the window. The window closes after this returns unless the request was cancelled or deferred.
    /// </summary>
    /// <param name="request">The request.</param>
    void CloseRequested(WindowCloseRequest request)
    {
    }

    /// <summary>
    /// Files were dropped on the window.
    /// </summary>
    /// <param name="paths">The dropped paths.</param>
    /// <param name="x">The horizontal drop position.</param>
    /// <param name="y">The vertical drop position.</param>
    void FilesDropped(IReadOnlyList<string> paths, double x, double y)
    {
    }

    /// <summary>
    /// The high-DPI scale of the window changed.
    /// </summary>
    /// <param name="scale">The new scale.</param>
    void ScaleChanged(double scale)
    {
    }

    /// <summary>
    /// A button of a title bar was pressed and released on itself.
    /// </summary>
    /// <param name="button">The button.</param>
    /// <returns>True when the observer acted on it; otherwise the controller minimizes, maximizes or restores the window, or asks to close it.</returns>
    bool WindowButtonPressed(SceneWindowButton button)
        => false;

    /// <summary>
    /// A tooltip appeared or disappeared.
    /// </summary>
    /// <param name="node">The node whose tooltip shows, or null when it was hidden.</param>
    void TooltipChanged(SceneNode? node)
    {
    }
}
