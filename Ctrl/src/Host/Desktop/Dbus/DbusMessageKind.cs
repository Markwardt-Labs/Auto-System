namespace Markwardt.ControlScript;

/// <summary>
/// The type of a D-Bus message.
/// </summary>
internal enum DbusMessageKind : byte
{
    /// <summary>
    /// A method call.
    /// </summary>
    MethodCall = 1,

    /// <summary>
    /// A successful method return.
    /// </summary>
    MethodReturn = 2,

    /// <summary>
    /// An error reply.
    /// </summary>
    Error = 3,

    /// <summary>
    /// A signal.
    /// </summary>
    Signal = 4,
}
