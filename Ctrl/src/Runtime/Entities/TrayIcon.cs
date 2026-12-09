namespace Markwardt.ControlScript;

/// <summary>
/// One tray icon shown by an <see cref="ITrayHost"/>.
/// </summary>
internal interface ITrayIcon : IDisposable
{
    /// <summary>
    /// Replaces what the icon shows.
    /// </summary>
    /// <param name="model">The new model.</param>
    void Update(TrayModel model);
}
