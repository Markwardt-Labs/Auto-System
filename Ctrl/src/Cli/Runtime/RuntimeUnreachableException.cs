namespace Markwardt.ControlScript;

/// <summary>
/// The runtime could not be reached or started. The exit code is 69.
/// </summary>
/// <param name="message">What went wrong.</param>
internal sealed class RuntimeUnreachableException(string message) : Exception(message);
