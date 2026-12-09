namespace Markwardt.ControlScript;

/// <summary>
/// Probes the running desktop session once and builds its <see cref="DesktopProfile"/>.
/// </summary>
internal interface IDesktopProber
{
    /// <summary>
    /// Detects the session, picks and probes its backend and checks the services (notifications, tray, do-not-disturb, accessibility).
    /// </summary>
    /// <param name="cancellation">Cancels the probe.</param>
    /// <returns>The profile.</returns>
    ValueTask<DesktopProfile> Probe(CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="detector">Detects the session kind.</param>
/// <param name="environment">The runtime's environment variables.</param>
/// <param name="tools">Runs the command line tools.</param>
/// <param name="transport">Talks to the session bus.</param>
/// <param name="parser">Parses tool output.</param>
/// <param name="keys">Maps keys.</param>
/// <param name="accessibility">Probes the accessibility bus.</param>
/// <param name="compositor">The connection to the Auto System compositor.</param>
/// <param name="compositorKeys">Maps keys to compositor names.</param>
internal sealed class DesktopProber(IDesktopSessionDetector detector, IReadOnlyDictionary<string, string> environment, IDesktopTools tools, IDbusTransport transport, IX11OutputParser parser, IDesktopKeys keys, IAccessibilityBackend accessibility, ICompositorLink compositor, ICompositorKeys compositorKeys) : IDesktopProber
{
    private readonly TimeSpan busTimeout = TimeSpan.FromSeconds(3);

    private async ValueTask<HashSet<string>> Names(string member, CancellationToken cancellation = default)
    {
        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(busTimeout);
        IReadOnlyList<DbusValue> reply = await transport.Call("Session", new DbusCall { Destination = "org.freedesktop.DBus", Path = "/org/freedesktop/DBus", Interface = "org.freedesktop.DBus", Member = member, Timeout = busTimeout }, timeout.Token);
        return reply.Count > 0 ? [.. reply[0].Items.Select(item => (string)item.Scalar!)] : [];
    }

    private async ValueTask<bool> TrayHostRegistered(CancellationToken cancellation = default)
    {
        try
        {
            IReadOnlyList<DbusValue> reply = await transport.Call("Session", new DbusCall { Destination = "org.kde.StatusNotifierWatcher", Path = "/StatusNotifierWatcher", Interface = "org.freedesktop.DBus.Properties", Member = "Get", Arguments = [DbusValue.String("org.kde.StatusNotifierWatcher"), DbusValue.String("IsStatusNotifierHostRegistered")], Timeout = busTimeout }, cancellation);
            return reply.Count > 0 && reply[0].Items.Count > 0 && reply[0].Items[0].Scalar is true;
        }
        catch (DbusException)
        {
            return false;
        }
    }

    /// <inheritdoc />
    public async ValueTask<DesktopProfile> Probe(CancellationToken cancellation = default)
    {
        DesktopSession session = detector.Detect(name => environment.GetValueOrDefault(name));
        HashSet<string> capabilities = new(StringComparer.Ordinal);
        Dictionary<string, string> reasons = new(StringComparer.Ordinal);
        HashSet<string> names = [];
        HashSet<string> activatable = [];
        string? busProblem = null;
        try
        {
            names = await Names("ListNames", cancellation);
            activatable = await Names("ListActivatableNames", cancellation);
        }
        catch (Exception exception) when ((exception is DbusException or OperationCanceledException) && !cancellation.IsCancellationRequested)
        {
            busProblem = exception is DbusException dbus ? dbus.Message : "the session bus did not answer in time";
        }

        IDesktopBackend backend;
        if (session.Kind == "X11")
        {
            X11ToolsBackend x11 = new(tools, parser, keys, new X11Hotkeys(environment.GetValueOrDefault("DISPLAY")));
            await x11.Probe(cancellation);
            backend = x11;
        }
        else if (session.Kind == "AutoSystem")
        {
            backend = new AutoSystemBackend(compositor, compositorKeys);
        }
        else if (session.Kind == "Wayland")
        {
            backend = new WaylandPortalBackend(transport, names.Contains("org.freedesktop.portal.Desktop") || activatable.Contains("org.freedesktop.portal.Desktop"));
        }
        else
        {
            backend = new UnsupportedDesktopBackend("None", new Dictionary<string, string>
            {
                ["ListWindows"] = "there is no desktop session (no DISPLAY or WAYLAND_DISPLAY)",
                ["ControlWindows"] = "there is no desktop session (no DISPLAY or WAYLAND_DISPLAY)",
                ["SendInput"] = "there is no desktop session (no DISPLAY or WAYLAND_DISPLAY)",
                ["CaptureScreen"] = "there is no desktop session (no DISPLAY or WAYLAND_DISPLAY)",
                ["GlobalHotkeys"] = "there is no desktop session (no DISPLAY or WAYLAND_DISPLAY)",
            });
        }

        foreach (string capability in new[] { "ListWindows", "ControlWindows", "SendInput", "CaptureScreen", "GlobalHotkeys" })
        {
            if (backend.Capabilities.Contains(capability))
            {
                capabilities.Add(capability);
            }
            else
            {
                reasons[capability] = backend.Reason(capability) ?? "this desktop session does not provide it";
            }
        }

        string noBus = busProblem is null ? string.Empty : $"the session bus is not usable ({busProblem})";
        if (names.Contains("org.freedesktop.Notifications") || activatable.Contains("org.freedesktop.Notifications"))
        {
            capabilities.Add("Notifications");
        }
        else
        {
            reasons["Notifications"] = busProblem is null ? "no notification service owns org.freedesktop.Notifications" : noBus;
        }

        if (names.Contains("org.kde.StatusNotifierWatcher") && await TrayHostRegistered(cancellation))
        {
            capabilities.Add("TrayIcon");
        }
        else
        {
            reasons["TrayIcon"] = busProblem is null ? "no StatusNotifierItem host is registered on the session bus" : noBus;
        }

        if (session.Kind == "Headless")
        {
            reasons["Clipboard"] = "there is no desktop session";
        }
        else
        {
            capabilities.Add("Clipboard");
        }

        if (await new DoNotDisturbControl(tools, transport, session.Environment).Probe(cancellation) is not null)
        {
            capabilities.Add("DoNotDisturb");
        }
        else
        {
            reasons["DoNotDisturb"] = "the running desktop and notification service offer no way to pause notifications";
        }

        if (busProblem is null && await accessibility.Probe(cancellation))
        {
            capabilities.Add("Accessibility");
        }
        else
        {
            reasons["Accessibility"] = busProblem is null ? accessibility.Reason ?? "the accessibility bus is not available" : noBus;
        }

        return new DesktopProfile { Session = session, Backend = backend, Capabilities = capabilities, Reasons = reasons };
    }
}
