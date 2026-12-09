namespace Markwardt.ControlScript;

/// <summary>
/// Tells which kind of desktop session an environment describes.
/// </summary>
internal interface IDesktopSessionDetector
{
    /// <summary>
    /// Detects the session from <c>AUTOSYS_IPC_SOCKET</c> (the compositor of Auto System), <c>DISPLAY</c>, <c>WAYLAND_DISPLAY</c>, <c>XDG_SESSION_TYPE</c>, <c>XDG_CURRENT_DESKTOP</c> and <c>DESKTOP_SESSION</c>.
    /// </summary>
    /// <param name="environment">Reads an environment variable, or returns <see langword="null" />.</param>
    /// <returns>The session.</returns>
    DesktopSession Detect(Func<string, string?> environment);
}

/// <inheritdoc />
internal sealed class DesktopSessionDetector : IDesktopSessionDetector
{
    private readonly List<(string Token, string Environment)> environments =
    [
        ("gnome", "Gnome"),
        ("unity", "Gnome"),
        ("ubuntu", "Gnome"),
        ("kde", "Kde"),
        ("plasma", "Kde"),
        ("xfce", "Xfce"),
        ("cinnamon", "Cinnamon"),
        ("mate", "Mate"),
        ("sway", "Sway"),
        ("hyprland", "Hyprland"),
    ];

    private string Environment(Func<string, string?> environment)
    {
        string text = $"{environment("XDG_CURRENT_DESKTOP")}:{environment("DESKTOP_SESSION")}".ToLowerInvariant();
        string[] tokens = text.Split([':', ';', ' '], StringSplitOptions.RemoveEmptyEntries);
        foreach (string token in tokens)
        {
            string name = token.StartsWith("x-", StringComparison.Ordinal) ? token[2..] : token;
            foreach ((string candidate, string result) in environments)
            {
                if (name == candidate || (candidate is "plasma" or "kde" && name.StartsWith(candidate, StringComparison.Ordinal)))
                {
                    return result;
                }
            }
        }

        return "Other";
    }

    /// <inheritdoc />
    public DesktopSession Detect(Func<string, string?> environment)
    {
        string type = (environment("XDG_SESSION_TYPE") ?? string.Empty).Trim().ToLowerInvariant();
        bool wayland = !string.IsNullOrWhiteSpace(environment("WAYLAND_DISPLAY"));
        bool display = !string.IsNullOrWhiteSpace(environment("DISPLAY"));
        bool autoSystem = !string.IsNullOrWhiteSpace(environment("AUTOSYS_IPC_SOCKET"));
        string kind = autoSystem ? "AutoSystem" : type == "wayland" || (wayland && type != "x11") ? "Wayland" : display ? "X11" : "Headless";

        return new DesktopSession { Kind = kind, Environment = autoSystem ? "AutoSystem" : Environment(environment) };
    }
}
