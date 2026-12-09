namespace Markwardt.AutoSystem;

/// <summary>How far the first-run setup got.</summary>
public sealed class SetupState
{
    /// <summary>Gets or sets a value indicating whether every step finished.</summary>
    public bool Complete { get; set; }

    /// <summary>Gets or sets the steps that finished, by identifier.</summary>
    public List<string> CompletedSteps { get; set; } = [];

    /// <summary>Gets or sets the identifier of the agent session doing the setup.</summary>
    public string? SessionId { get; set; }

    /// <summary>Gets or sets the step that failed last.</summary>
    public string? FailedStep { get; set; }

    /// <summary>Gets or sets what the agent said about the failure.</summary>
    public string? FailureSummary { get; set; }

    /// <summary>Gets or sets a value indicating whether a step asked for a restart that has not happened yet.</summary>
    public bool RebootPending { get; set; }
}
