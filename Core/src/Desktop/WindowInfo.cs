namespace Markwardt.AutoSystem;

/// <summary>A window as the compositor reports it.</summary>
public sealed record WindowInfo
{
    internal static WindowInfo From(JsonObject json)
        => new()
        {
            Id = json["id"]?.GetValue<int>() ?? 0,
            Title = json["title"]?.GetValue<string>() ?? string.Empty,
            AppId = json["app_id"]?.GetValue<string>() ?? string.Empty,
            Pid = json["pid"]?.GetValue<int>() ?? 0,
            Uid = json["uid"]?.GetValue<int>() ?? 0,
            Kind = string.Equals(json["kind"]?.GetValue<string>(), "x11", StringComparison.Ordinal) ? WindowKind.X11 : WindowKind.Wayland,
            Role = json["role"]?.GetValue<string>() switch { "control" => WindowRole.Control, "overview" => WindowRole.Overview, "query" => WindowRole.Query, "activity" => WindowRole.Activity, _ => WindowRole.Normal },
            X = json["x"]?.GetValue<int>() ?? 0,
            Y = json["y"]?.GetValue<int>() ?? 0,
            Width = json["width"]?.GetValue<int>() ?? 0,
            Height = json["height"]?.GetValue<int>() ?? 0,
            Output = json["output"]?.GetValue<string>() ?? string.Empty,
            Maximized = json["maximized"]?.GetValue<bool>() ?? false,
            Fullscreen = json["fullscreen"]?.GetValue<bool>() ?? false,
            Focused = json["focused"]?.GetValue<bool>() ?? false,
            Decorated = json["decorated"]?.GetValue<bool>() ?? false,
            ThumbSeq = json["thumb_seq"]?.GetValue<long>() ?? 0,
        };

    /// <summary>Gets the compositor's identifier of the window.</summary>
    public required int Id { get; init; }

    /// <summary>Gets the window title.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Gets the application id (Wayland) or window class (X11).</summary>
    public string AppId { get; init; } = string.Empty;

    /// <summary>Gets the process id of the client.</summary>
    public int Pid { get; init; }

    /// <summary>Gets the user id of the client.</summary>
    public int Uid { get; init; }

    /// <summary>Gets the protocol of the window.</summary>
    public WindowKind Kind { get; init; }

    /// <summary>Gets the role of the window.</summary>
    public WindowRole Role { get; init; }

    /// <summary>Gets the x coordinate of the window content in the layout.</summary>
    public int X { get; init; }

    /// <summary>Gets the y coordinate of the window content in the layout.</summary>
    public int Y { get; init; }

    /// <summary>Gets the width of the window content.</summary>
    public int Width { get; init; }

    /// <summary>Gets the height of the window content.</summary>
    public int Height { get; init; }

    /// <summary>Gets the name of the output the window is on.</summary>
    public string Output { get; init; } = string.Empty;

    /// <summary>Gets a value indicating whether the window is maximized.</summary>
    public bool Maximized { get; init; }

    /// <summary>Gets a value indicating whether the window is fullscreen.</summary>
    public bool Fullscreen { get; init; }

    /// <summary>Gets a value indicating whether the window has keyboard focus among applications.</summary>
    public bool Focused { get; init; }

    /// <summary>Gets a value indicating whether the compositor draws a title bar for the window.</summary>
    public bool Decorated { get; init; }

    /// <summary>Gets the sequence number of the latest thumbnail of the window.</summary>
    public long ThumbSeq { get; init; }
}
