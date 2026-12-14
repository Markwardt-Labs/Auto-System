namespace Markwardt.AutoSystem.Service;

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
