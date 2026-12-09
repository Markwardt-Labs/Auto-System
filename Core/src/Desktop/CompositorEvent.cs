namespace Markwardt.AutoSystem;

/// <summary>An event pushed by the compositor to subscribed clients.</summary>
public abstract record CompositorEvent
{
    internal static CompositorEvent? From(JsonObject json)
        => json["event"]?.GetValue<string>() switch
        {
            "window_opened" => new WindowOpenedEvent(WindowInfo.From(json["window"]!.AsObject())),
            "window_changed" => new WindowChangedEvent(WindowInfo.From(json["window"]!.AsObject())),
            "window_closed" => new WindowClosedEvent(json["window_id"]?.GetValue<int>() ?? 0),
            "focus_changed" => new FocusChangedEvent(json["window_id"]?.GetValue<int>() ?? 0),
            "mode_changed" => new ModeChangedEvent(ParseMode(json["mode"]?.GetValue<string>()), json["return_id"]?.GetValue<int>() ?? 0),
            "thumbnail" => new ThumbnailEvent(json["window_id"]?.GetValue<int>() ?? 0, json["seq"]?.GetValue<long>() ?? 0, json["path"]?.GetValue<string>() ?? string.Empty),
            "outputs_changed" => new OutputsChangedEvent(),
            "query_opened" => new QueryChangedEvent(true, json["output"]?.GetValue<string>() ?? string.Empty),
            "query_closed" => new QueryChangedEvent(false, json["output"]?.GetValue<string>() ?? string.Empty),
            "lock_changed" => new LockChangedEvent(json["locked"]?.GetValue<bool>() ?? false),
            _ => null,
        };

    internal static DesktopMode ParseMode(string? name)
        => name switch { "overview" => DesktopMode.Overview, "control" => DesktopMode.Control, "desktop" => DesktopMode.Desktop, _ => DesktopMode.App };
}
