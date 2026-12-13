namespace Markwardt.AutoSystem;

/// <summary>How applications are started.</summary>
public sealed record AppLaunchOptions
{
    /// <summary>Builds the options from the environment of the shell: the apps user it names and the display it is on.</summary>
    /// <param name="read">Reads an environment variable.</param>
    public static AppLaunchOptions FromEnvironment(Func<string, string?> read)
    {
        string? user = read("AUTOSYS_APPS_USER");
        string? runtime = read("XDG_RUNTIME_DIR");
        string? wayland = read("AUTOSYS_WAYLAND_DISPLAY") ?? read("WAYLAND_DISPLAY");
        return new AppLaunchOptions
        {
            AppsUser = user,
            WaylandDisplay = wayland is not null && runtime is not null && !Path.IsPathRooted(wayland) ? Path.Combine(runtime, wayland) : wayland,
            XDisplay = read("DISPLAY"),
            RuntimeDirectory = read("AUTOSYS_APPS_RUNTIME") ?? (user is null ? null : UnixUsers.RuntimeDirectory(user)),
        };
    }

    /// <summary>Gets the unprivileged user applications run as, or null to run them as the shell's own user.</summary>
    public string? AppsUser { get; init; }

    /// <summary>Gets the Wayland display (a name or an absolute socket path) applications connect to.</summary>
    public string? WaylandDisplay { get; init; }

    /// <summary>Gets the X11 display of XWayland.</summary>
    public string? XDisplay { get; init; }

    /// <summary>Gets the runtime directory given to applications; when null the user's default is kept.</summary>
    public string? RuntimeDirectory { get; init; }
}
