namespace Markwardt.ControlScript;

/// <summary>
/// A modal window that asks for a line of text, built straight from scene nodes so it needs no script. The platform has no native text prompt. It is small for a short question; for a long one it grows and can be resized, and the text
/// scrolls so that the input and the buttons stay in view.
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
        SceneNode scroll = new("scroll", SceneWidgetKind.ScrollView);
        scroll.Properties.Set("Grow", 1);
        SceneNode message = new("message", SceneWidgetKind.Text) { Text = options.Text };
        scroll.AddChild(message);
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
        column.AddChild(scroll);
        column.AddChild(input);
        column.AddChild(row);
        root.AddChild(column);
        (int width, int height, bool isLong) = Size(options.Text);
        IPlatformWindow window = platform.CreateWindow(new PlatformWindowOptions { Title = options.Title ?? "Question", Width = width, Height = height, Resizable = isLong, Kind = WindowKind.Dialog, Parent = options.Parent });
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

    /// <summary>
    /// Ends the wait for the answer with an error, when the prompt cannot be shown.
    /// </summary>
    /// <param name="error">The error.</param>
    public void Fail(Exception error)
        => completion.TrySetException(error);

    // An estimate from the length of the lines is enough, as text that does not fit scrolls.
    private (int Width, int Height, bool IsLong) Size(string question)
    {
        int smallWidth = 360;
        int smallHeight = 160;
        int lines = question.Split('\n').Sum(line => Math.Max(1, (line.Length + 39) / 40));
        if (lines <= 3)
        {
            return (smallWidth, smallHeight, false);
        }

        int wide = 720;
        int wideLines = question.Split('\n').Sum(line => Math.Max(1, (line.Length + 79) / 80));
        return (wide, Math.Clamp(120 + (wideLines * 20), smallHeight, 640), true);
    }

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
