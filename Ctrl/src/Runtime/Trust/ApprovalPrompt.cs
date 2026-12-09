namespace Markwardt.ControlScript;

/// <summary>
/// Asks the user to approve code before it runs. It is owned by the runtime and shown in the runtime's own window, which scripts, <c>ctrl input</c> and <c>Automation</c> cannot reach. Tests replace it with a fake.
/// </summary>
internal interface IApprovalPrompt
{
    /// <summary>
    /// Shows the request and waits for the decision.
    /// </summary>
    /// <param name="request">What to approve.</param>
    /// <param name="cancellation">Cancels the wait, which counts as a refusal.</param>
    /// <returns>Whether the user approved.</returns>
    ValueTask<bool> Ask(ApprovalRequest request, CancellationToken cancellation = default);
}
