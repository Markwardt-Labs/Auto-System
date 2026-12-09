namespace Markwardt.ControlScript;

/// <summary>
/// The notices of one window: a bar at the end of the window root that lists the errors of its event handlers, each with a dismiss button. The bar is part of the window root only while a notice is shown.
/// </summary>
internal interface IWindowNotices
{
    /// <summary>
    /// Gets the bar node, which is the last child of the window root while a notice is shown.
    /// </summary>
    SceneNode Bar { get; }

    /// <summary>
    /// Gets the segment that puts the bar into the children of the window root while a notice is shown.
    /// </summary>
    ChildSegment Segment { get; }

    /// <summary>
    /// Gets the notices that are shown, oldest first.
    /// </summary>
    IReadOnlyList<UiNotice> Active { get; }

    /// <summary>
    /// Shows a notice. A failure that is already shown again only raises the count of its notice.
    /// </summary>
    /// <param name="source">What failed.</param>
    /// <param name="message">The message.</param>
    void Show(string source, string message);

    /// <summary>
    /// Removes a notice.
    /// </summary>
    /// <param name="identifier">The identifier of the notice.</param>
    /// <returns>True when the notice was shown.</returns>
    bool Dismiss(int identifier);
}

/// <inheritdoc />
/// <param name="window">The window the notices belong to.</param>
internal sealed class WindowNotices(IWindowInstance window) : IWindowNotices
{
    private static SceneNode CreateBar()
    {
        SceneNode bar = new("notices", SceneWidgetKind.Column) { Name = "Notices" };
        bar.Properties.Set("Background", SceneColor.Parse("#3a1517"));
        bar.Properties.Set("Shrink", 0);
        return bar;
    }

    private readonly List<(UiNotice Notice, SceneNode Row, SceneNode Message)> shown = [];
    private readonly Lock gate = new();
    private NoticeSegment? segment;
    private int next;

    /// <inheritdoc />
    public SceneNode Bar { get; } = CreateBar();

    /// <inheritdoc />
    public ChildSegment Segment => segment ??= new NoticeSegment(this);

    /// <inheritdoc />
    public IReadOnlyList<UiNotice> Active
    {
        get
        {
            lock (gate)
            {
                return [.. shown.Select(entry => entry.Notice)];
            }
        }
    }

    /// <inheritdoc />
    public void Show(string source, string message)
    {
        lock (gate)
        {
            int existing = shown.FindIndex(entry => entry.Notice.Source == source && entry.Notice.Message == message);
            if (existing >= 0)
            {
                (UiNotice notice, SceneNode row, SceneNode text) = shown[existing];
                UiNotice repeated = notice with { Count = notice.Count + 1 };
                shown[existing] = (repeated, row, text);
                window.Updates.Post(() => text.Text = Describe(repeated));
                return;
            }

            int identifier = ++next;
            UiNotice created = new() { Identifier = identifier, Source = source, Message = message };
            (SceneNode createdRow, SceneNode createdText) = CreateRow(created);
            shown.Add((created, createdRow, createdText));
            window.Updates.Post(() => Bar.AddChild(createdRow));
        }

        segment?.Announce();
    }

    /// <inheritdoc />
    public bool Dismiss(int identifier)
    {
        lock (gate)
        {
            int index = shown.FindIndex(entry => entry.Notice.Identifier == identifier);
            if (index < 0)
            {
                return false;
            }

            (UiNotice _, SceneNode row, SceneNode _) = shown[index];
            shown.RemoveAt(index);
            window.Updates.Post(() => Bar.RemoveChild(row));
            window.Unregister(row.Descendants());
        }

        segment?.Announce();
        return true;
    }

    private string Describe(UiNotice notice)
        => notice.Count > 1 ? $"! {notice.Source}: {notice.Message} (x{notice.Count})" : $"! {notice.Source}: {notice.Message}";

    private (SceneNode Row, SceneNode Message) CreateRow(UiNotice notice)
    {
        string key = $"notice-{notice.Identifier}";
        SceneNode row = new(key, SceneWidgetKind.Row) { Name = "Notice" };
        row.Properties.Set("Gap", 8);
        row.Properties.Set("PaddingHorizontal", 8);
        row.Properties.Set("PaddingVertical", 4);
        row.Properties.Set("Shrink", 0);
        SceneNode message = new($"{key}.message", SceneWidgetKind.Text) { Text = Describe(notice), Name = "NoticeMessage" };
        message.Properties.Set("Color", SceneColor.Parse("#ff9fa3"));
        message.Properties.Set("Grow", 1);
        SceneNode dismiss = new($"{key}.dismiss", SceneWidgetKind.Button) { Text = "Dismiss", Name = "DismissNotice" };
        row.AddChild(message);
        row.AddChild(dismiss);
        NodeBehavior behavior = new(dismiss, null, window.Scope) { StopsBubbling = true };
        behavior.AddHandler("Click", new NativeCallable("dismiss notice", (_, _) =>
        {
            Dismiss(notice.Identifier);
            return ValueTask.FromResult<ScriptValue>(NullValue.Instance);
        }));
        window.Register(behavior);
        return (row, message);
    }

    private sealed class NoticeSegment(WindowNotices notices) : ChildSegment
    {
        public override IReadOnlyList<SceneNode> Nodes => notices.Active.Count > 0 ? [notices.Bar] : [];

        public void Announce()
            => Changed?.Invoke();
    }
}
