namespace Markwardt.ControlScript;

/// <summary>
/// An error reported by the bus or by a service, carrying the D-Bus error name.
/// </summary>
/// <param name="errorName">The D-Bus error name, such as <c>org.freedesktop.DBus.Error.ServiceUnknown</c>.</param>
/// <param name="detail">The error text.</param>
internal sealed class DbusException(string errorName, string detail) : Exception($"{errorName}: {detail}")
{
    /// <summary>
    /// Gets the D-Bus error name.
    /// </summary>
    public string ErrorName { get; } = errorName;

    /// <summary>
    /// Gets the error text the service gave, which can be empty.
    /// </summary>
    public string Detail { get; } = detail;
}
