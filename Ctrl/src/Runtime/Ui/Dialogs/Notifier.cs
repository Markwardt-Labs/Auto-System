namespace Markwardt.ControlScript;

/// <summary>
/// Shows desktop notifications. The runtime's implementation talks to the notification service over D-Bus; tests and headless runtimes use <see cref="MemoryNotifier"/>.
/// </summary>
internal interface INotifier
{
    /// <summary>
    /// Gets whether the desktop can show notifications.
    /// </summary>
    bool IsSupported { get; }

    /// <summary>
    /// Shows a notification.
    /// </summary>
    /// <param name="notification">The notification.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>A task completing when the desktop accepted it.</returns>
    ValueTask Notify(Notification notification, CancellationToken cancellation = default);
}
