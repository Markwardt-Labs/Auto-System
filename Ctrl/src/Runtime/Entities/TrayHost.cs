namespace Markwardt.ControlScript;

/// <summary>
/// The desktop's notification area. The runtime hands it the data model of a tray entity and receives its events; the StatusNotifierItem implementation sits behind this interface.
/// </summary>
internal interface ITrayHost
{
    /// <summary>
    /// Gets whether the desktop offers a notification area (<c>DesktopCapability.TrayIcon</c>).
    /// </summary>
    bool IsSupported { get; }

    /// <summary>
    /// Shows a tray icon.
    /// </summary>
    /// <param name="model">What to show.</param>
    /// <param name="events">Receives clicks and menu activations, on any thread.</param>
    /// <returns>The icon, which is updated with new models and removed by disposing it.</returns>
    ITrayIcon Create(TrayModel model, Action<TrayEvent> events);
}
