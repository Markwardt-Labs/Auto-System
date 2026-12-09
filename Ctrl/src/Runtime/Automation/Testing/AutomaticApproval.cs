namespace Markwardt.ControlScript;

/// <summary>
/// Approves everything. The test runner uses it for the private trust store of a test, after the runtime itself decided that the file may run.
/// </summary>
internal sealed class AutomaticApproval : IApprovalPrompt
{
    /// <inheritdoc />
    public ValueTask<bool> Ask(ApprovalRequest request, CancellationToken cancellation = default)
        => ValueTask.FromResult(true);
}
