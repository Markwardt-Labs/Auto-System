namespace Markwardt.ControlScript;

/// <summary>
/// The <c>check</c> and <c>outline</c> methods, served by the language tooling.
/// </summary>
/// <param name="tooling">The tooling services.</param>
/// <param name="checker">The script checker.</param>
/// <param name="encoder">The encoder of results.</param>
internal sealed class ToolingMethods(IToolingServices tooling, IScriptChecker checker, IIpcEncoder encoder) : IIpcMethodGroup
{
    /// <inheritdoc />
    public void Register(IIpcMethodTable table)
    {
        table.Register("check", Check);
        table.Register("outline", Outline);
    }

    private async ValueTask<JsonNode?> Check(IpcRequest request, IIpcSession session, CancellationToken cancellation = default)
        => encoder.Diagnostics(await checker.Check(request.Parameters.RequiredString("file"), null, cancellation));

    private async ValueTask<JsonNode?> Outline(IpcRequest request, IIpcSession session, CancellationToken cancellation = default)
        => JsonNode.Parse(tooling.Queries.Render(await tooling.Outliner.Outline(Path.GetFullPath(request.Parameters.RequiredString("file")), null, cancellation), OutputFormat.Json));
}
