namespace Markwardt.ControlScript;

/// <summary>
/// Shows notifications through the <c>org.freedesktop.Notifications</c> service on the session bus.
/// </summary>
/// <param name="transport">Sends the call.</param>
/// <param name="provider">Tells whether the session has a notification service.</param>
internal sealed class DbusNotifier(IDbusTransport transport, IDesktopProvider provider) : INotifier
{
    private readonly string applicationName = "Control Script";

    /// <inheritdoc />
    public bool IsSupported => provider.Profile.Capabilities.Contains("Notifications");

    private byte Urgency(string urgency)
        => urgency switch
        {
            "Low" => 0,
            "Critical" => 2,
            _ => 1,
        };

    /// <inheritdoc />
    public async ValueTask Notify(Notification notification, CancellationToken cancellation = default)
    {
        provider.Profile.Require("Notifications");
        DbusValue hints = DbusValue.Array("{sv}", [DbusValue.Entry(DbusValue.String("urgency"), DbusValue.Variant(DbusValue.Byte(Urgency(notification.Urgency))))]);
        try
        {
            await transport.Call("Session", new DbusCall
            {
                Destination = "org.freedesktop.Notifications",
                Path = "/org/freedesktop/Notifications",
                Interface = "org.freedesktop.Notifications",
                Member = "Notify",
                Arguments =
                [
                    DbusValue.String(applicationName),
                    DbusValue.UInt32(0),
                    DbusValue.String(notification.Icon ?? string.Empty),
                    DbusValue.String(notification.Title),
                    DbusValue.String(notification.Body),
                    DbusValue.Array("s", []),
                    hints,
                    DbusValue.Int32(-1),
                ],
            }, cancellation);
        }
        catch (DbusException exception)
        {
            throw ScriptException.ProcessError(exception.Message, MapValue.Of([new("ErrorName", exception.ErrorName), new("Detail", exception.Detail)]));
        }
    }
}
