namespace Markwardt.ControlScript;

/// <summary>
/// Thrown when the windowing system cannot be used, for example when there is no display server.
/// </summary>
/// <param name="message">The reason.</param>
internal sealed class PlatformUnavailableException(string message) : Exception(message);
