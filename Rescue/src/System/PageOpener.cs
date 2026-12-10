namespace Markwardt.AutoSystem.Rescue;

/// <summary>Opens a web page on the desktop, for a sign-in.</summary>
internal interface IPageOpener
{
    /// <summary>Opens the page in the browser, without waiting for it; nothing happens when there is no browser.</summary>
    /// <param name="url">The address.</param>
    void Open(string url);
}

/// <inheritdoc />
internal sealed class PageOpener(IProcessRunner runner, Func<string, string?> read) : IPageOpener
{
    /// <inheritdoc />
    public void Open(string url)
        => _ = runner.Run("setsid", ["-f", "sh", "-c", "exec \"$@\" >/dev/null 2>&1 </dev/null", "sh", .. Command(url)]);

    // Graphical programs run as their own user, who is told where the display of this one is.
    private IReadOnlyList<string> Command(string url)
    {
        string[] browser = ["firefox", "--new-window", url];
        if (read("AUTOSYS_APPS_USER") is not string user)
        {
            return browser;
        }

        List<string> command = ["sudo", "-n", "-u", user, "env"];
        string? display = read("AUTOSYS_WAYLAND_DISPLAY") ?? read("WAYLAND_DISPLAY");
        if (display is not null)
        {
            command.Add($"WAYLAND_DISPLAY={(read("XDG_RUNTIME_DIR") is string own ? Path.Combine(own, display) : display)}");
        }

        string? runtime = read("AUTOSYS_APPS_RUNTIME") ?? UnixUsers.RuntimeDirectory(user);
        if (runtime is not null)
        {
            command.Add($"XDG_RUNTIME_DIR={runtime}");
        }

        return [.. command, .. browser];
    }
}
