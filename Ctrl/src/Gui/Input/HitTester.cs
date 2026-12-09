namespace Markwardt.ControlScript;

/// <summary>
/// Finds the node under a point of a laid-out tree, honoring paint order, clipping, tab headers and table headers.
/// </summary>
internal interface IHitTester
{
    /// <summary>
    /// Finds the topmost node at a window position.
    /// </summary>
    /// <param name="root">The laid-out root.</param>
    /// <param name="x">The horizontal window coordinate.</param>
    /// <param name="y">The vertical window coordinate.</param>
    /// <returns>The deepest topmost node, or null when the point is outside the root. Over a tab header it is the <c>Tab</c> node, over a table header the <c>TableColumn</c> node.</returns>
    SceneNode? HitTest(SceneNode root, double x, double y);

    /// <summary>
    /// Finds the node at a position and its ancestors, which is the bubbling path of pointer events.
    /// </summary>
    /// <param name="root">The laid-out root.</param>
    /// <param name="x">The horizontal window coordinate.</param>
    /// <param name="y">The vertical window coordinate.</param>
    /// <returns>The hit node first, the root last; empty when nothing is hit.</returns>
    IReadOnlyList<SceneNode> HitChain(SceneNode root, double x, double y);

    /// <summary>
    /// Tests a point against the chrome of an undecorated window: the resize border (when the window is not <c>Decorated</c> and is <c>Resizable</c>, <c>ResizeBorder</c> pixels wide), the window buttons of a title bar, and drag regions (the title bar and any node with <c>WindowDrag</c>, unless an interactive control lies between the point and the region).
    /// </summary>
    /// <param name="root">The window node, already laid out.</param>
    /// <param name="x">The x coordinate in window coordinates.</param>
    /// <param name="y">The y coordinate in window coordinates.</param>
    /// <returns>What the point means to the window.</returns>
    SceneWindowHit HitWindow(SceneNode root, double x, double y);

    /// <summary>
    /// Finds the window button of a title bar under a point.
    /// </summary>
    /// <param name="bar">The title bar, already laid out.</param>
    /// <param name="x">The x coordinate in window coordinates.</param>
    /// <param name="y">The y coordinate in window coordinates.</param>
    /// <returns>The button, or null.</returns>
    SceneWindowButton? HitTitleButton(SceneNode bar, double x, double y);

    /// <summary>
    /// Gets the cursor shape for a position: the nearest non-default cursor on the hit chain.
    /// </summary>
    /// <param name="root">The laid-out root.</param>
    /// <param name="x">The horizontal window coordinate.</param>
    /// <param name="y">The vertical window coordinate.</param>
    /// <returns>The cursor shape.</returns>
    SceneCursorShape GetCursor(SceneNode root, double x, double y);
}

/// <inheritdoc />
internal sealed class HitTester(IWidgetGeometry geometry) : IHitTester
{
    /// <inheritdoc />
    public SceneNode? HitTest(SceneNode root, double x, double y)
        => Hit(root, x, y);

    /// <inheritdoc />
    public IReadOnlyList<SceneNode> HitChain(SceneNode root, double x, double y)
    {
        List<SceneNode> chain = [];
        for (SceneNode? current = Hit(root, x, y); current is not null; current = current.Parent)
        {
            chain.Add(current);
        }

        return chain;
    }

    /// <inheritdoc />
    public SceneWindowHit HitWindow(SceneNode root, double x, double y)
    {
        if (!root.Bounds.Contains(x, y))
        {
            return new SceneWindowHit { Kind = SceneWindowHitKind.None };
        }

        if (!root.Properties.Get("Decorated", true) && root.Properties.Get("Resizable", true))
        {
            double border = root.Properties.Get("ResizeBorder", 6.0);
            bool west = x - root.Bounds.X < border;
            bool east = root.Bounds.Right - x <= border;
            bool north = y - root.Bounds.Y < border;
            bool south = root.Bounds.Bottom - y <= border;
            SceneResizeEdge? edge = (north, south, west, east) switch
            {
                (true, _, true, _) => SceneResizeEdge.NorthWest,
                (true, _, _, true) => SceneResizeEdge.NorthEast,
                (_, true, true, _) => SceneResizeEdge.SouthWest,
                (_, true, _, true) => SceneResizeEdge.SouthEast,
                (true, _, _, _) => SceneResizeEdge.North,
                (_, true, _, _) => SceneResizeEdge.South,
                (_, _, true, _) => SceneResizeEdge.West,
                (_, _, _, true) => SceneResizeEdge.East,
                _ => null,
            };

            if (edge is not null)
            {
                return new SceneWindowHit { Kind = SceneWindowHitKind.Resize, Edge = edge };
            }
        }

        SceneNode? hit = Hit(root, x, y);
        for (SceneNode? current = hit; current is not null; current = current.Parent)
        {
            if (current.Kind == SceneWidgetKind.TitleBar)
            {
                SceneWindowButton? button = HitTitleButton(current, x, y);
                return button is null
                    ? new SceneWindowHit { Kind = SceneWindowHitKind.Drag, Node = current }
                    : new SceneWindowHit { Kind = SceneWindowHitKind.Button, Node = current, Button = button };
            }

            if (current.WindowDrag)
            {
                return new SceneWindowHit { Kind = SceneWindowHitKind.Drag, Node = current };
            }

            if (current.IsFocusable)
            {
                break;
            }
        }

        return new SceneWindowHit { Kind = SceneWindowHitKind.Client, Node = hit };
    }

    /// <inheritdoc />
    public SceneWindowButton? HitTitleButton(SceneNode bar, double x, double y)
    {
        double localX = x - bar.Bounds.X;
        double localY = y - bar.Bounds.Y;
        foreach (KeyValuePair<SceneWindowButton, SceneRect> button in geometry.GetTitleBar(bar).Buttons)
        {
            if (button.Value.Contains(localX, localY))
            {
                return button.Key;
            }
        }

        return null;
    }

    /// <inheritdoc />
    public SceneCursorShape GetCursor(SceneNode root, double x, double y)
    {
        foreach (SceneNode node in HitChain(root, x, y))
        {
            if (!node.Enabled)
            {
                return SceneCursorShape.NotAllowed;
            }

            if (node.Computed.Cursor != SceneCursorShape.Default)
            {
                return node.Computed.Cursor;
            }
        }

        return SceneCursorShape.Default;
    }

    private SceneNode? Hit(SceneNode node, double x, double y)
    {
        if (!node.Visible || !node.IsLaidOut)
        {
            return null;
        }

        bool inside = node.Bounds.Contains(x, y);
        bool clips = node.Computed.Overflow == SceneOverflowMode.Hidden || node.Kind is SceneWidgetKind.ScrollView or SceneWidgetKind.ListView or SceneWidgetKind.TableView or SceneWidgetKind.Canvas;
        if (clips && !inside)
        {
            return null;
        }

        if (inside)
        {
            SceneNode? header = HitHeader(node, x, y);
            if (header is not null)
            {
                return header;
            }
        }

        foreach (SceneNode child in node.PaintOrder.Reverse())
        {
            SceneNode? hit = Hit(child, x, y);
            if (hit is not null)
            {
                return hit;
            }
        }

        return inside ? node : null;
    }

    private SceneNode? HitHeader(SceneNode node, double localX, double localY)
    {
        double x = localX - node.Bounds.X;
        double y = localY - node.Bounds.Y;
        IReadOnlyList<KeyValuePair<SceneNode, SceneRect>> headers = node.Kind switch
        {
            SceneWidgetKind.TabView => geometry.TabHeaderRects(node),
            SceneWidgetKind.TableView => geometry.TableHeaderRects(node),
            _ => [],
        };

        foreach (KeyValuePair<SceneNode, SceneRect> header in headers)
        {
            if (header.Value.Contains(x, y))
            {
                return header.Key;
            }
        }

        return null;
    }
}
