namespace Markwardt.ControlScript;

/// <summary>
/// Decides which bus targets need <c>Shell</c> in addition to <c>Dbus</c>: the system bus, and session services that run programs or hold secrets.
/// </summary>
internal interface IDbusPolicy
{
    /// <summary>
    /// Tells whether a call or subscription needs <c>Shell</c> as well.
    /// </summary>
    /// <param name="bus">The bus name.</param>
    /// <param name="service">The service name, which can be a unique name; a unique name is resolved to the well-known names it owns.</param>
    /// <param name="interfaceName">The interface, or <see langword="null" />.</param>
    /// <param name="member">The member, or <see langword="null" />.</param>
    /// <param name="cancellation">Cancels the lookups.</param>
    /// <returns>Whether <c>Shell</c> is required.</returns>
    ValueTask<bool> RequiresShell(string bus, string? service, string? interfaceName, string? member, CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="transport">Resolves unique names to the well-known names they own.</param>
internal sealed class DbusPolicy(IDbusTransport transport) : IDbusPolicy
{
    private readonly List<string> serviceNames =
    [
        "org.freedesktop.systemd1",
        "org.freedesktop.login1",
        "org.freedesktop.hostname1",
        "org.freedesktop.timedate1",
        "org.freedesktop.machine1",
        "org.freedesktop.import1",
        "org.freedesktop.Accounts",
        "org.freedesktop.PackageKit",
        "org.freedesktop.PolicyKit1",
        "org.freedesktop.Flatpak",
        "org.freedesktop.portal.Flatpak",
        "org.freedesktop.secrets",
        "org.freedesktop.impl.portal.",
        "org.freedesktop.fwupd",
        "org.gnome.Shell",
        "org.gnome.Mutter",
        "org.gnome.SessionManager",
        "org.gnome.keyring",
        "org.kde.KWin",
        "org.kde.plasmashell",
        "org.kde.kwalletd",
        "org.kde.klauncher",
        "org.kde.krunner",
        "org.kde.ksmserver",
        "org.xfce.Session",
        "org.xfce.Xfconf",
    ];

    private readonly List<string> interfaceNames =
    [
        "org.freedesktop.portal.RemoteDesktop",
        "org.freedesktop.portal.GlobalShortcuts",
        "org.freedesktop.portal.InputCapture",
        "org.freedesktop.portal.Secret",
        "org.freedesktop.portal.Flatpak",
    ];

    private readonly List<string> busMembers = ["UpdateActivationEnvironment", "BecomeMonitor", "ReloadConfig"];

    private bool Sensitive(string name)
        => serviceNames.Exists(prefix => name.StartsWith(prefix, StringComparison.Ordinal));

    private async ValueTask<bool> OwnsSensitiveName(string bus, string unique, CancellationToken cancellation = default)
    {
        IReadOnlyList<DbusValue> names = await transport.Call(bus, new DbusCall { Destination = "org.freedesktop.DBus", Path = "/org/freedesktop/DBus", Interface = "org.freedesktop.DBus", Member = "ListNames" }, cancellation);
        foreach (DbusValue name in names.Count > 0 ? names[0].Items : [])
        {
            string text = (string)name.Scalar!;
            if (text.StartsWith(':') || !Sensitive(text))
            {
                continue;
            }

            try
            {
                IReadOnlyList<DbusValue> owner = await transport.Call(bus, new DbusCall { Destination = "org.freedesktop.DBus", Path = "/org/freedesktop/DBus", Interface = "org.freedesktop.DBus", Member = "GetNameOwner", Arguments = [DbusValue.String(text)] }, cancellation);
                if (owner.Count > 0 && (string?)owner[0].Scalar == unique)
                {
                    return true;
                }
            }
            catch (DbusException)
            {
            }
        }

        return false;
    }

    /// <inheritdoc />
    public async ValueTask<bool> RequiresShell(string bus, string? service, string? interfaceName, string? member, CancellationToken cancellation = default)
    {
        if (bus == "System")
        {
            return true;
        }

        if (interfaceName is not null && interfaceNames.Exists(entry => interfaceName == entry || interfaceName.StartsWith(entry + ".", StringComparison.Ordinal)))
        {
            return true;
        }

        if (service == "org.freedesktop.DBus" && member is not null && busMembers.Contains(member))
        {
            return true;
        }

        if (service is null)
        {
            return false;
        }

        return service.StartsWith(':') ? await OwnsSensitiveName(bus, service, cancellation) : Sensitive(service);
    }
}
