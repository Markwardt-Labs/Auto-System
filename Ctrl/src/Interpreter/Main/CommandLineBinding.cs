namespace Markwardt.ControlScript;

/// <summary>
/// The result of binding command line arguments to the parameters of <c>Main</c>.
/// </summary>
internal sealed record CommandLineBinding
{
    /// <summary>
    /// Gets the values per parameter (<see langword="null" /> where the default applies), or <see langword="null" /> when binding did not succeed.
    /// </summary>
    public ScriptValue?[]? Values { get; init; }

    /// <summary>
    /// Gets whether <c>--help</c> was given.
    /// </summary>
    public bool IsHelp { get; init; }

    /// <summary>
    /// Gets what was wrong with the arguments, or <see langword="null" />.
    /// </summary>
    public string? Error { get; init; }

    /// <summary>
    /// Gets the usage text generated from the parameters, their defaults and the doc comment.
    /// </summary>
    public required string UsageText { get; init; }

    /// <summary>
    /// Gets whether the arguments were bound and <c>Main</c> can run.
    /// </summary>
    public bool IsSuccess => Values is not null;
}
