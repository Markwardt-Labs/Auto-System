namespace Markwardt.ControlScript;

/// <summary>
/// Reads and sets the desktop's do-not-disturb mode through whatever the running desktop and notification service provide.
/// </summary>
internal interface IDoNotDisturbControl
{
    /// <summary>
    /// Finds out which mechanism the desktop offers.
    /// </summary>
    /// <param name="cancellation">Cancels the probe.</param>
    /// <returns>The mechanism name (<c>gnome</c>, <c>dunst</c>, <c>mako</c> or <c>kde</c>), or <see langword="null" /> when none works.</returns>
    ValueTask<string?> Probe(CancellationToken cancellation = default);

    /// <summary>
    /// Reads the mode.
    /// </summary>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>Whether do-not-disturb is on.</returns>
    /// <exception cref="ScriptException">An <c>UnsupportedError</c> when no mechanism exists.</exception>
    ValueTask<bool> Get(CancellationToken cancellation = default);

    /// <summary>
    /// Sets the mode.
    /// </summary>
    /// <param name="enabled">Whether do-not-disturb should be on.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>A task completing when the mode was set.</returns>
    /// <exception cref="ScriptException">An <c>UnsupportedError</c> when no mechanism exists, or a <c>ProcessError</c> when the service refuses.</exception>
    ValueTask Set(bool enabled, CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="tools">Runs <c>gsettings</c>, <c>dunstctl</c> and <c>makoctl</c>.</param>
/// <param name="transport">Talks to the notification service of KDE.</param>
/// <param name="environment">The desktop environment member name.</param>
internal sealed class DoNotDisturbControl(IDesktopTools tools, IDbusTransport transport, string environment) : IDoNotDisturbControl
{
    private readonly string schema = "org.gnome.desktop.notifications";
    private readonly Lock gate = new();
    private string? mechanism;
    private bool probed;
    private uint? cookie;

    private DbusCall Notifications(string member, params DbusValue[] arguments)
        => new() { Destination = "org.freedesktop.Notifications", Path = "/org/freedesktop/Notifications", Interface = "org.freedesktop.Notifications", Member = member, Arguments = arguments };

    private async ValueTask<string> Mechanism(CancellationToken cancellation = default)
        => await Probe(cancellation) ?? throw ScriptException.UnsupportedError("The DoNotDisturb capability is not available: the running desktop and notification service offer no way to pause notifications", MapValue.Of([new("Capability", "DoNotDisturb")]));

    private ScriptException Failed(string tool, DesktopToolResult result)
        => ScriptException.ProcessError($"{tool} failed with exit code {result.ExitCode}: {result.Error.Trim()}");

    /// <inheritdoc />
    public async ValueTask<string?> Probe(CancellationToken cancellation = default)
    {
        lock (gate)
        {
            if (probed)
            {
                return mechanism;
            }
        }

        string? found = null;
        if (environment == "Gnome" && tools.Has("gsettings") && (await tools.Run("gsettings", ["get", schema, "show-banners"], cancellation)).Success)
        {
            found = "gnome";
        }
        else if (tools.Has("dunstctl") && (await tools.Run("dunstctl", ["is-paused"], cancellation)).Success)
        {
            found = "dunst";
        }
        else if (tools.Has("makoctl") && (await tools.Run("makoctl", ["mode"], cancellation)).Success)
        {
            found = "mako";
        }
        else if (environment == "Kde")
        {
            try
            {
                await transport.Call("Session", new DbusCall { Destination = "org.freedesktop.Notifications", Path = "/org/freedesktop/Notifications", Interface = "org.freedesktop.DBus.Properties", Member = "Get", Arguments = [DbusValue.String("org.freedesktop.Notifications"), DbusValue.String("Inhibited")] }, cancellation);
                found = "kde";
            }
            catch (DbusException)
            {
            }
        }

        lock (gate)
        {
            probed = true;
            mechanism = found;
        }

        return found;
    }

    /// <inheritdoc />
    public async ValueTask<bool> Get(CancellationToken cancellation = default)
    {
        string kind = await Mechanism(cancellation);
        switch (kind)
        {
            case "gnome":
                DesktopToolResult banners = await tools.Run("gsettings", ["get", schema, "show-banners"], cancellation);
                return banners.Success ? banners.Output.Trim() == "false" : throw Failed("gsettings", banners);
            case "dunst":
                DesktopToolResult paused = await tools.Run("dunstctl", ["is-paused"], cancellation);
                return paused.Success ? paused.Output.Trim() == "true" : throw Failed("dunstctl", paused);
            case "mako":
                DesktopToolResult modes = await tools.Run("makoctl", ["mode"], cancellation);
                return modes.Success ? modes.Output.Split('\n').Select(line => line.Trim()).Contains("do-not-disturb") : throw Failed("makoctl", modes);
            default:
                try
                {
                    IReadOnlyList<DbusValue> reply = await transport.Call("Session", new DbusCall { Destination = "org.freedesktop.Notifications", Path = "/org/freedesktop/Notifications", Interface = "org.freedesktop.DBus.Properties", Member = "Get", Arguments = [DbusValue.String("org.freedesktop.Notifications"), DbusValue.String("Inhibited")] }, cancellation);
                    return reply.Count > 0 && reply[0].Items.Count > 0 && reply[0].Items[0].Scalar is true;
                }
                catch (DbusException exception)
                {
                    throw ScriptException.ProcessError(exception.Message);
                }
        }
    }

    /// <inheritdoc />
    public async ValueTask Set(bool enabled, CancellationToken cancellation = default)
    {
        string kind = await Mechanism(cancellation);
        DesktopToolResult result;
        switch (kind)
        {
            case "gnome":
                result = await tools.Run("gsettings", ["set", schema, "show-banners", enabled ? "false" : "true"], cancellation);
                if (!result.Success)
                {
                    throw Failed("gsettings", result);
                }

                return;
            case "dunst":
                result = await tools.Run("dunstctl", ["set-paused", enabled ? "true" : "false"], cancellation);
                if (!result.Success)
                {
                    throw Failed("dunstctl", result);
                }

                return;
            case "mako":
                result = await tools.Run("makoctl", ["mode", enabled ? "-a" : "-r", "do-not-disturb"], cancellation);
                if (!result.Success)
                {
                    throw Failed("makoctl", result);
                }

                return;
        }

        try
        {
            if (enabled)
            {
                if (cookie is null)
                {
                    IReadOnlyList<DbusValue> reply = await transport.Call("Session", Notifications("Inhibit", DbusValue.String("Control Script"), DbusValue.String("Do not disturb"), DbusValue.Array("{sv}", [])), cancellation);
                    cookie = reply.Count > 0 ? (uint?)reply[0].Scalar : null;
                }
            }
            else if (cookie is uint held)
            {
                await transport.Call("Session", Notifications("UnInhibit", DbusValue.UInt32(held)), cancellation);
                cookie = null;
            }
            else if (await Get(cancellation))
            {
                throw ScriptException.UnsupportedError("Do not disturb was turned on by another application and cannot be turned off from here", MapValue.Of([new("Capability", "DoNotDisturb")]));
            }
        }
        catch (DbusException exception)
        {
            throw ScriptException.ProcessError(exception.Message);
        }
    }
}
