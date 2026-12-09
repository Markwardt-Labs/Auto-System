namespace Markwardt.ControlScript;

/// <summary>
/// Tracks hover, pressed and focus state of one window's scene from pointer and keyboard input and writes the state flags the style cascade reads.
/// </summary>
internal interface IInteractionTracker
{
    /// <summary>
    /// Gets the innermost node under the pointer, or null.
    /// </summary>
    SceneNode? Hovered { get; }

    /// <summary>
    /// Gets the node the pointer was pressed on, or null while no button is down.
    /// </summary>
    SceneNode? Pressed { get; }

    /// <summary>
    /// Updates the hover state for a pointer position: the hit node and its ancestors become hovered.
    /// </summary>
    /// <param name="root">The laid-out root.</param>
    /// <param name="x">The horizontal window coordinate.</param>
    /// <param name="y">The vertical window coordinate.</param>
    /// <returns>True when the hovered node changed.</returns>
    bool PointerMove(SceneNode root, double x, double y);

    /// <summary>
    /// Presses the pointer: the hit node and its ancestors become pressed, and the nearest focusable enabled ancestor takes focus.
    /// </summary>
    /// <param name="root">The laid-out root.</param>
    /// <param name="x">The horizontal window coordinate.</param>
    /// <param name="y">The vertical window coordinate.</param>
    /// <returns>The node pressed on, or null.</returns>
    SceneNode? PointerDown(SceneNode root, double x, double y);

    /// <summary>
    /// Releases the pointer and clears the pressed state.
    /// </summary>
    /// <param name="root">The laid-out root.</param>
    /// <param name="x">The horizontal window coordinate.</param>
    /// <param name="y">The vertical window coordinate.</param>
    /// <returns>The node to deliver a click to: the node pressed on, when the release is over it or its descendants and neither it nor an ancestor is disabled; otherwise null.</returns>
    SceneNode? PointerUp(SceneNode root, double x, double y);

    /// <summary>
    /// Clears hover when the pointer leaves the window.
    /// </summary>
    /// <param name="root">The root.</param>
    void PointerLeave(SceneNode root);

    /// <summary>
    /// Moves focus along the tab order.
    /// </summary>
    /// <param name="root">The laid-out root.</param>
    /// <param name="backwards">True for shift-tab.</param>
    /// <returns>The newly focused node, or null.</returns>
    SceneNode? FocusNext(SceneNode root, bool backwards = false);
}

/// <inheritdoc />
internal sealed class InteractionTracker(IHitTester hitTester, IFocusManager focus) : IInteractionTracker
{
    /// <inheritdoc />
    public SceneNode? Hovered { get; private set; }

    /// <inheritdoc />
    public SceneNode? Pressed { get; private set; }

    /// <inheritdoc />
    public bool PointerMove(SceneNode root, double x, double y)
    {
        SceneNode? hit = hitTester.HitTest(root, x, y);
        SceneWindowButton? button = hit is { Kind: SceneWidgetKind.TitleBar } ? hitTester.HitTitleButton(hit, x, y) : null;
        bool buttonChanged = hit is { Kind: SceneWidgetKind.TitleBar } && hit.HoveredButton != button;
        if (hit is { Kind: SceneWidgetKind.TitleBar })
        {
            hit.HoveredButton = button;
        }

        if (Hovered is { Kind: SceneWidgetKind.TitleBar } previous && previous != hit)
        {
            previous.HoveredButton = null;
            buttonChanged = true;
        }

        if (hit == Hovered)
        {
            return buttonChanged;
        }

        SetChain(Hovered, false, (node, value) => node.Hovered = value);
        Hovered = hit;
        SetChain(hit, true, (node, value) => node.Hovered = value);
        return true;
    }

    /// <inheritdoc />
    public SceneNode? PointerDown(SceneNode root, double x, double y)
    {
        PointerMove(root, x, y);
        SetChain(Pressed, false, (node, value) => node.Pressed = value);
        if (Pressed is { Kind: SceneWidgetKind.TitleBar } released)
        {
            released.PressedButton = null;
        }

        Pressed = hitTester.HitTest(root, x, y);
        SetChain(Pressed, true, (node, value) => node.Pressed = value);
        if (Pressed is { Kind: SceneWidgetKind.TitleBar } bar)
        {
            bar.PressedButton = hitTester.HitTitleButton(bar, x, y);
        }

        SceneNode? target = Pressed;
        while (target is not null && !(target.IsFocusable && target.Enabled))
        {
            target = target.Parent;
        }

        if (target is not null)
        {
            focus.SetFocus(root, target);
        }

        return Pressed;
    }

    /// <inheritdoc />
    public SceneNode? PointerUp(SceneNode root, double x, double y)
    {
        SceneNode? pressed = Pressed;
        SetChain(pressed, false, (node, value) => node.Pressed = value);
        if (pressed is { Kind: SceneWidgetKind.TitleBar })
        {
            pressed.PressedButton = null;
        }

        Pressed = null;
        PointerMove(root, x, y);
        if (pressed is null || HasDisabledAncestorOrSelf(pressed))
        {
            return null;
        }

        return hitTester.HitChain(root, x, y).Contains(pressed) ? pressed : null;
    }

    /// <inheritdoc />
    public void PointerLeave(SceneNode root)
    {
        SetChain(Hovered, false, (node, value) => node.Hovered = value);
        Hovered = null;
    }

    /// <inheritdoc />
    public SceneNode? FocusNext(SceneNode root, bool backwards = false)
    {
        SceneNode? next = focus.GetNext(root, focus.GetFocused(root), backwards);
        focus.SetFocus(root, next);
        return next;
    }

    private bool HasDisabledAncestorOrSelf(SceneNode node)
    {
        for (SceneNode? current = node; current is not null; current = current.Parent)
        {
            if (!current.Enabled)
            {
                return true;
            }
        }

        return false;
    }

    private void SetChain(SceneNode? start, bool value, Action<SceneNode, bool> setter)
    {
        for (SceneNode? current = start; current is not null; current = current.Parent)
        {
            setter(current, value);
        }
    }
}
