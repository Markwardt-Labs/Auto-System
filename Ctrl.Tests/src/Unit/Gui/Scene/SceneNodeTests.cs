namespace Markwardt.ControlScript.Tests;

public sealed class SceneNodeTests
{
    private readonly SceneBuilder b = new();

    [Fact]
    public void ChildrenKeepOrderAndParents()
    {
        SceneNode parent = b.Row();
        SceneNode first = b.Row();
        SceneNode second = b.Row();
        parent.AddChild(first);
        parent.InsertChild(0, second);

        Assert.Equal([second, first], parent.Children.ToArray());
        Assert.Same(parent, first.Parent);
        Assert.Same(parent, second.Root);
    }

    [Fact]
    public void DuplicateSiblingKeysAreRejected()
    {
        SceneNode parent = b.Row();
        parent.AddChild(new SceneNode("same", SceneWidgetKind.Row));

        Assert.Throws<InvalidOperationException>(() => parent.AddChild(new SceneNode("same", SceneWidgetKind.Text)));
    }

    [Fact]
    public void ANodeCannotHaveTwoParents()
    {
        SceneNode child = b.Row();
        b.Row().AddChild(child);

        Assert.Throws<InvalidOperationException>(() => b.Row().AddChild(child));
    }

    [Fact]
    public void RemoveAndMoveChildren()
    {
        SceneNode a = b.Row();
        SceneNode c = b.Row();
        SceneNode d = b.Row();
        SceneNode parent = b.Row(a, c, d);

        parent.MoveChild(a, 2);
        Assert.Equal([c, d, a], parent.Children.ToArray());
        Assert.True(parent.RemoveChild(c));
        Assert.Null(c.Parent);
        Assert.False(parent.RemoveChild(c));
        parent.ClearChildren();
        Assert.Empty(parent.Children);
        Assert.Null(a.Parent);
    }

    [Fact]
    public void FindByKeyPathWalksDownTheTree()
    {
        SceneNode leaf = new("leaf", SceneWidgetKind.Text);
        SceneNode middle = new("middle", SceneWidgetKind.Column);
        SceneNode root = new("root", SceneWidgetKind.Window);
        middle.AddChild(leaf);
        root.AddChild(middle);

        Assert.Same(leaf, root.FindByKeyPath("middle", "leaf"));
        Assert.Null(root.FindByKeyPath("middle", "missing"));
        Assert.Same(middle, root.Child("middle"));
    }

    [Fact]
    public void DescendantsAreInTreeOrder()
    {
        SceneNode inner = b.Row();
        SceneNode a = b.Row(inner);
        SceneNode c = b.Row();
        SceneNode root = b.Row(a, c);

        Assert.Equal([root, a, inner, c], root.Descendants().ToArray());
        Assert.True(root.Contains(inner));
        Assert.False(a.Contains(c));
    }

    [Fact]
    public void ChangesMarkTheTreeDirtyUntilLayoutCleansIt()
    {
        GuiHarness harness = new();
        SceneNode text = b.Text("a");
        SceneNode window = b.Window(b.Column(text));
        harness.Layout(window, 100, 100);
        Assert.False(window.IsDirty);

        text.Text = "b";

        Assert.True(window.IsDirty);
        harness.Layout(window, 100, 100);
        Assert.False(window.IsDirty);
        text.Properties.Set("Grow", 1);
        Assert.True(window.IsDirty);
    }

    [Fact]
    public void FocusableDefaultsFollowTheWidgetKind()
    {
        Assert.True(b.Node(SceneWidgetKind.Button).IsFocusable);
        Assert.True(b.Node(SceneWidgetKind.Input).IsFocusable);
        Assert.False(b.Node(SceneWidgetKind.Text).IsFocusable);
        Assert.True(b.Node(SceneWidgetKind.Text).With("x", 1) is { } && new SceneNode("k", SceneWidgetKind.Text) { Focusable = true }.IsFocusable);
        Assert.False(new SceneNode("k", SceneWidgetKind.Button) { Focusable = false }.IsFocusable);
    }

    [Fact]
    public void PropertyBagConvertsAndReadsTypedValues()
    {
        SceneProperties properties = new();
        properties.Set("Value", 3);
        properties.Set("Checked", true);
        properties.Set("Variant", "Primary");

        Assert.Equal(3.0, properties.Get("Value", 0.0));
        Assert.True(properties.Get("Checked", false));
        Assert.Equal(SceneButtonVariant.Primary, properties.Get("Variant", SceneButtonVariant.Default));
        Assert.Equal("fallback", properties.Get("Missing", "fallback"));
        Assert.Equal(0, properties.Get("Checked", 0) - 1);
    }

    [Fact]
    public void VisibleRangeCoversTheViewportWithOverscan()
    {
        SceneNode list = b.Node(SceneWidgetKind.ListView).With("ItemCount", 1000).With("ItemHeight", 20);
        list.ScrollY = 200;

        Assert.Equal((9, 7), list.GetVisibleRange(100, 20, 1));
        Assert.Equal((0, 0), b.Node(SceneWidgetKind.ListView).GetVisibleRange(100, 20));
    }

    [Fact]
    public void CanvasRecorderRecordsCommandsInOrder()
    {
        CanvasRecorder recorder = new(100, 50);
        recorder.FillRectangle(1, 2, 3, 4, SceneColor.White);
        recorder.DrawText(5, 6, "hi", SceneColor.Black, 12);
        recorder.DrawImage("a.png", 0, 0, 10, 10);
        recorder.Scale(2);

        Assert.Equal([CanvasCommandKind.FillRectangle, CanvasCommandKind.DrawText, CanvasCommandKind.DrawImage, CanvasCommandKind.Scale], recorder.Commands.Select(command => command.Kind).ToArray());
        Assert.Equal("hi", recorder.Commands[1].Text);
        Assert.True(recorder.Commands[2].HasSize);
        Assert.Equal(2, recorder.Commands[3].Height);
        Assert.Equal(100, recorder.Width);
    }

    [Fact]
    public void ReconcilerKeepsNodeIdentityAndStateWhileUpdating()
    {
        SceneReconciler reconciler = new();
        SceneNode live = new("root", SceneWidgetKind.Column);
        SceneNode keep = new("a", SceneWidgetKind.Text) { Text = "old" };
        SceneNode gone = new("b", SceneWidgetKind.Text);
        live.AddChild(keep);
        live.AddChild(gone);
        keep.ScrollY = 7;
        keep.Hovered = true;
        SceneNode desired = new("root", SceneWidgetKind.Column);
        SceneNode added = new("c", SceneWidgetKind.Button) { Text = "new" };
        SceneNode again = new("a", SceneWidgetKind.Text) { Text = "new text" };
        again.Properties.Set("Grow", 1);
        desired.AddChild(added);
        desired.AddChild(again);

        ScenePatchResult result = reconciler.Reconcile(live, desired);

        Assert.Same(keep, live.Child("a"));
        Assert.Equal("new text", keep.Text);
        Assert.Equal(1.0, keep.Properties.Get("Grow", 0.0));
        Assert.Equal(7, keep.ScrollY);
        Assert.True(keep.Hovered);
        Assert.Equal(["c", "a"], live.Children.Select(child => child.Key).ToArray());
        Assert.Null(live.Child("b"));
        Assert.Equal(new ScenePatchResult(1, 1, 1, 1), result);
    }

    [Fact]
    public void ReconcilerReportsNoChangesForAnIdenticalTree()
    {
        SceneReconciler reconciler = new();
        SceneNode Build()
        {
            SceneNode root = new("r", SceneWidgetKind.Row);
            SceneNode child = new("c", SceneWidgetKind.Text) { Text = "x" };
            child.Properties.Set("Width", 5);
            child.StateStyle(SceneState.Hover).Set("Opacity", 0.5);
            root.AddChild(child);
            return root;
        }

        SceneNode live = Build();
        ScenePatchResult result = reconciler.Reconcile(live, Build());

        Assert.False(result.HasChanges);
    }

    [Fact]
    public void ReconcilerReplacesANodeWhoseKindChanged()
    {
        SceneReconciler reconciler = new();
        SceneNode live = new("r", SceneWidgetKind.Row);
        live.AddChild(new SceneNode("c", SceneWidgetKind.Text));
        SceneNode desired = new("r", SceneWidgetKind.Row);
        desired.AddChild(new SceneNode("c", SceneWidgetKind.Button));

        ScenePatchResult result = reconciler.Reconcile(live, desired);

        Assert.Equal(SceneWidgetKind.Button, live.Child("c")!.Kind);
        Assert.Equal(1, result.Added);
        Assert.Equal(1, result.Removed);
        Assert.Throws<ArgumentException>(() => reconciler.Reconcile(live, new SceneNode("other", SceneWidgetKind.Row)));
    }
}
