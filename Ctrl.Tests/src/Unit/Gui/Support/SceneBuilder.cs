namespace Markwardt.ControlScript.Tests;

/// <summary>
/// Builds scene trees for tests with automatically unique keys.
/// </summary>
internal sealed class SceneBuilder
{
    private int counter;

    /// <summary>
    /// Creates a node of a kind.
    /// </summary>
    /// <param name="kind">The widget kind.</param>
    /// <param name="text">The primary text.</param>
    /// <returns>The node.</returns>
    public SceneNode Node(SceneWidgetKind kind, string? text = null)
        => new($"n{counter++}", kind) { Text = text };

    /// <summary>
    /// Creates a window.
    /// </summary>
    /// <param name="children">The children.</param>
    /// <returns>The window node.</returns>
    public SceneNode Window(params SceneNode[] children)
        => Node(SceneWidgetKind.Window).Add(children);

    /// <summary>
    /// Creates a row.
    /// </summary>
    /// <param name="children">The children.</param>
    /// <returns>The row node.</returns>
    public SceneNode Row(params SceneNode[] children)
        => Node(SceneWidgetKind.Row).Add(children);

    /// <summary>
    /// Creates a column.
    /// </summary>
    /// <param name="children">The children.</param>
    /// <returns>The column node.</returns>
    public SceneNode Column(params SceneNode[] children)
        => Node(SceneWidgetKind.Column).Add(children);

    /// <summary>
    /// Creates an empty box of a fixed size (a row without children).
    /// </summary>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    /// <returns>The box node.</returns>
    public SceneNode Box(double width, double height)
        => Node(SceneWidgetKind.Row).With("Width", width).With("Height", height);

    /// <summary>
    /// Creates a text node.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The text node.</returns>
    public SceneNode Text(string text)
        => Node(SceneWidgetKind.Text, text);
}

/// <summary>
/// Fluent helpers over <see cref="SceneNode" /> for tests.
/// </summary>
internal static class SceneNodeTestExtensions
{
    extension(SceneNode node)
    {
        /// <summary>
        /// Sets a property and returns the node.
        /// </summary>
        /// <param name="name">The property name.</param>
        /// <param name="value">The value.</param>
        /// <returns>The same node.</returns>
        public SceneNode With(string name, object? value)
        {
            node.Properties.Set(name, value);
            return node;
        }

        /// <summary>
        /// Sets the name and returns the node.
        /// </summary>
        /// <param name="name">The name.</param>
        /// <returns>The same node.</returns>
        public SceneNode Named(string name)
        {
            node.Name = name;
            return node;
        }

        /// <summary>
        /// Asserts the frame (relative to the parent) of the node.
        /// </summary>
        /// <param name="x">The expected x.</param>
        /// <param name="y">The expected y.</param>
        /// <param name="width">The expected width.</param>
        /// <param name="height">The expected height.</param>
        public void AssertFrame(double x, double y, double width, double height)
        {
            Assert.Equal(x, node.Frame.X, 2);
            Assert.Equal(y, node.Frame.Y, 2);
            Assert.Equal(width, node.Frame.Width, 2);
            Assert.Equal(height, node.Frame.Height, 2);
        }
    }
}
