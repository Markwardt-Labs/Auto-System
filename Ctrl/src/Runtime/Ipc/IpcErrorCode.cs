namespace Markwardt.ControlScript;

/// <summary>
/// The JSON-RPC error codes the protocol uses.
/// </summary>
internal enum IpcErrorCode
{
    /// <summary>
    /// The line was not valid JSON.
    /// </summary>
    ParseError = -32700,

    /// <summary>
    /// The message was not a JSON-RPC request.
    /// </summary>
    InvalidRequest = -32600,

    /// <summary>
    /// The method is not in the method table.
    /// </summary>
    MethodNotFound = -32601,

    /// <summary>
    /// The parameters do not fit the method.
    /// </summary>
    InvalidParams = -32602,

    /// <summary>
    /// The runtime failed while serving the request.
    /// </summary>
    InternalError = -32603,

    /// <summary>
    /// The request was understood and refused or failed for a reason that carries a language error kind.
    /// </summary>
    ApplicationError = -32000,
}
