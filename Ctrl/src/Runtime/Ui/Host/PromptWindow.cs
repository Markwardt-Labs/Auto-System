namespace Markwardt.ControlScript;

/// <summary>
/// A small modal window that asks for a line of text, built straight from scene nodes so it needs no script. The platform has no native text prompt.
/// </summary>
internal sealed class PromptWindow : IWindowObserver
{
    /// <summary>
    /// Creates and shows the prompt.
    /// </summary>
    /// <param name="platform">The platform.</param>
    /// <param name="controllers">Creates the controller.</param>
    /// <param name="options">The prompt settings.</param>
    public PromptWindow(IPlatform platform, IWindowController.IFactory controllers, PromptOptions options)
    {
        text = options.Initial;
        SceneNode root = new("window", SceneWidgetKind.Window);
        root.Properties.Set("Title", options.Title ?? "Question");
        SceneNode column = new("column", SceneWidgetKind.Column);
        column.Properties.Set("Padding", 16);
        column.Properties.Set("Gap", 12);
        column.Properties.Set("Grow", 1);
        SceneNode message = new("message", SceneWidgetKind.Text) { Text = options.Text };
        SceneNode input = new("input", SceneWidgetKind.Input) { Name = "PromptInput" };
        input.Properties.Set("Value", options.Initial);
        SceneNode row = new("row", SceneWidgetKind.Row);
        row.Properties.Set("Gap", 8);
        row.Properties.Set("Justify", "End");
        SceneNode cancel = new("cancel", SceneWidgetKind.Button) { Name = "CancelButton", Text = "Cancel" };
        SceneNode accept = new("accept", SceneWidgetKind.Button) { Name = "OkayButton", Text = "OK" };
        accept.Properties.Set("Variant", "Primary");
        row.AddChild(cancel);
        row.AddChild(accept);
        column.AddChild(message);
        column.AddChild(input);
        column.AddChild(row);
        root.AddChild(column);
        IPlatformWindow window = platform.CreateWindow(new PlatformWindowOptions { Title = options.Title ?? "Question", Width = 360, Height = 160, Resizable = false, Kind = WindowKind.Dialog, Parent = options.Parent });
        Controller = controllers.Create(platform, window, root, this);
        Controller.Focus(input);
    }

    private readonly TaskCompletionSource<string?> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private string text;

    /// <summary>
    /// Gets the controller that renders the prompt.
    /// </summary>
    public IWindowController Controller { get; }

    /// <summary>
    /// Gets the answer: the text, or <see langword="null" /> when cancelled.
    /// </summary>
    public Task<string?> Answer => completion.Task;

    /// <inheritdoc />
    public void Click(SceneNode node, UiPointerArgs args)
    {
        if (node.Name == "OkayButton")
        {
            completion.TrySetResult(text);
        }
        else if (node.Name == "CancelButton")
        {
            completion.TrySetResult(null);
        }
    }

    /// <inheritdoc />
    public bool KeyDown(SceneNode node, UiKeyArgs args)
    {
        if (args.Key != Key.Escape)
        {
            return false;
        }

        completion.TrySetResult(null);
        return true;
    }

    /// <inheritdoc />
    public void Changed(SceneNode node, string property, object? value)
        => text = value?.ToString() ?? string.Empty;

    /// <inheritdoc />
    public void Submit(SceneNode node, string value)
        => completion.TrySetResult(value);

    /// <inheritdoc />
    public void CloseRequested(WindowCloseRequest request)
        => completion.TrySetResult(null);
}
