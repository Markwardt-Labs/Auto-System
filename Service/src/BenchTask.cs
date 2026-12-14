namespace Markwardt.AutoSystem.Service;

/// <summary>One request of a benchmark with how to tell whether it was done.</summary>
internal sealed record BenchTask
{
    /// <summary>Gets the short name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets what the agent is asked.</summary>
    public required string Request { get; init; }

    /// <summary>Gets a shell command run before, or null.</summary>
    public string? Setup { get; init; }

    /// <summary>Gets a shell command that succeeds when the request was done. The reply is in the variable <c>REPLY</c>.</summary>
    public required string Check { get; init; }

    /// <summary>Gets a shell command run after, or null.</summary>
    public string? Cleanup { get; init; }

    /// <summary>Gets how many seconds the agent has.</summary>
    public int TimeoutSeconds { get; init; } = 180;
}

/// <summary>How one benchmark request went.</summary>
internal sealed record BenchResult
{
    /// <summary>Gets the task's name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets <c>pass</c>, <c>fail</c>, <c>asked</c>, <c>error</c> or <c>timeout</c>.</summary>
    public required string Outcome { get; init; }

    /// <summary>Gets the seconds from the request to the end of the agent's work.</summary>
    public required double Seconds { get; init; }

    /// <summary>Gets the agent's reply.</summary>
    public required string Reply { get; init; }
}
