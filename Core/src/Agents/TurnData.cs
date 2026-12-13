namespace Markwardt.AutoSystem;

/// <summary>The stored record of the sessions at work.</summary>
public sealed class TurnData
{
    /// <summary>Gets or sets how often each working session was taken up again, by session identifier.</summary>
    public Dictionary<string, int> Turns { get; set; } = [];
}
