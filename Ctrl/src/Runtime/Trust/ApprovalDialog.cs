namespace Markwardt.ControlScript;

/// <summary>
/// The default approval prompt: the runtime's own modal window, shown through the window host of the display, which asks for a random code to be typed. It is not a script instance, so scripts, <c>ctrl input</c> and <c>Automation</c> cannot reach it.
/// </summary>
/// <param name="hosts">Supplies the window host of the display.</param>
/// <param name="codes">Produces the random code the user must type.</param>
internal sealed class ApprovalDialog(IWindowHostProvider hosts, Func<string> codes) : IApprovalPrompt
{
    /// <summary>
    /// Creates the prompt with random four digit codes.
    /// </summary>
    /// <param name="hosts">Supplies the window host of the display.</param>
    public ApprovalDialog(IWindowHostProvider hosts)
        : this(hosts, () => RandomNumberGenerator.GetInt32(1000, 10000).ToString(CultureInfo.InvariantCulture))
    {
    }

    /// <inheritdoc />
    public async ValueTask<bool> Ask(ApprovalRequest request, CancellationToken cancellation = default)
    {
        string code = codes();
        StringBuilder text = new();
        text.AppendLine(request.IsReload ? "A new version of a running script wants approval." : "A script wants to run.");
        text.AppendLine(request.Reason);
        // Near the top, where it is in view however long the list below is.
        text.AppendLine($"Type {code} to approve.");
        text.AppendLine(request.File);
        foreach (ApprovalModule module in request.Modules)
        {
            text.AppendLine($"{(module.IsTrusted ? "trusted " : "UNTRUSTED")} {module.Hash[..12]} {module.Path}");
        }

        text.AppendLine(request.Declared is null ? "Permissions omitted: everything" : $"Permissions: {string.Join(", ", request.Declared)}");
        if (request.Needed.Count > 0)
        {
            text.AppendLine($"Host calls need: {string.Join(", ", request.Needed)}");
        }

        if (request.Requested.Count > 0)
        {
            text.AppendLine($"Extra permissions requested: {string.Join(", ", request.Requested)}");
        }

        if (request.Diff is not null)
        {
            text.AppendLine(request.Diff);
        }

        string? answer = await hosts.Get(false).Prompt(new PromptOptions { Title = "ctrl: approval", Text = text.ToString().TrimEnd() }, cancellation);
        return string.Equals(answer?.Trim(), code, StringComparison.Ordinal);
    }
}
