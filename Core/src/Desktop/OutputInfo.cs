namespace Markwardt.AutoSystem;

/// <summary>A monitor as the compositor reports it.</summary>
public sealed record OutputInfo
{
    internal static OutputInfo From(JsonObject json)
        => new()
        {
            Name = json["name"]?.GetValue<string>() ?? string.Empty,
            X = json["x"]?.GetValue<int>() ?? 0,
            Y = json["y"]?.GetValue<int>() ?? 0,
            Width = json["width"]?.GetValue<int>() ?? 0,
            Height = json["height"]?.GetValue<int>() ?? 0,
            Scale = json["scale"]?.GetValue<double>() ?? 1.0,
            Rotation = json["rotation"]?.GetValue<int>() ?? 0,
            Primary = json["primary"]?.GetValue<bool>() ?? false,
            Refresh = json["refresh"]?.GetValue<int>() ?? 0,
            Enabled = json["enabled"]?.GetValue<bool>() ?? true,
            Modes = [.. (json["modes"]?.AsArray() ?? []).Select(n => n!.GetValue<string>())],
            Wallpaper = json["wallpaper"]?.GetValue<string>() ?? string.Empty,
            Wallpapers = [.. (json["wallpapers"]?.AsArray() ?? []).Select(n => n!.GetValue<string>())],
            WallpaperInterval = json["wallpaper_interval"]?.GetValue<int>() ?? 0,
        };

    /// <summary>Gets the output name, such as DP-1.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the x coordinate of the output in the layout.</summary>
    public int X { get; init; }

    /// <summary>Gets the y coordinate of the output in the layout.</summary>
    public int Y { get; init; }

    /// <summary>Gets the width in layout pixels.</summary>
    public int Width { get; init; }

    /// <summary>Gets the height in layout pixels.</summary>
    public int Height { get; init; }

    /// <summary>Gets the scale factor.</summary>
    public double Scale { get; init; } = 1.0;

    /// <summary>Gets the degrees the picture is turned counter-clockwise: 0, 90, 180 or 270.</summary>
    public int Rotation { get; init; }

    /// <summary>Gets a value indicating whether this is the primary output, which hosts the control screen.</summary>
    public bool Primary { get; init; }

    /// <summary>Gets the refresh rate in millihertz, or 0 when unknown.</summary>
    public int Refresh { get; init; }

    /// <summary>Gets a value indicating whether the monitor is on; an idle computer turns its monitors off until the next input.</summary>
    public bool Enabled { get; init; } = true;

    /// <summary>Gets the modes the monitor offers, each as width x height @ hertz, such as 1920x1080@60.00.</summary>
    public IReadOnlyList<string> Modes { get; init; } = [];

    /// <summary>Gets the path of the PNG wallpaper showing on this output now, or empty when it has none.</summary>
    public string Wallpaper { get; init; } = string.Empty;

    /// <summary>Gets every wallpaper of this output; with more than one they take turns.</summary>
    public IReadOnlyList<string> Wallpapers { get; init; } = [];

    /// <summary>Gets the seconds between wallpaper changes, or 0 when they do not rotate.</summary>
    public int WallpaperInterval { get; init; }
}
