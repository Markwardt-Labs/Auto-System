namespace Markwardt.AutoSystem;

/// <summary>Raised when the compositor answers a command with an error.</summary>
public sealed class CompositorException(string message) : Exception(message);
