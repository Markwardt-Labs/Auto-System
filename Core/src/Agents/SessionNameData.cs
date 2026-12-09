namespace Markwardt.AutoSystem;

/// <summary>The names the user gave to agent sessions.</summary>
public sealed class SessionNameData
{
    /// <summary>Gets or sets the names by session identifier.</summary>
    public Dictionary<string, string> Names { get; set; } = [];
}
