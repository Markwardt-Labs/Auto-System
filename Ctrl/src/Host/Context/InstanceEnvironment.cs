namespace Markwardt.ControlScript;

/// <summary>
/// The environment variables of one instance: a reduced copy of the runtime's, changed by <c>Environment.Set</c> and merged into the processes the instance starts.
/// </summary>
internal interface IInstanceEnvironment
{
    /// <summary>
    /// Reads a variable, secret-looking ones included.
    /// </summary>
    /// <param name="name">The variable name.</param>
    /// <returns>The value, or <see langword="null" />.</returns>
    string? Get(string name);

    /// <summary>
    /// Sets a variable for processes the instance starts later.
    /// </summary>
    /// <param name="name">The variable name.</param>
    /// <param name="value">The value.</param>
    void Set(string name, string value);

    /// <summary>
    /// Gets every variable without the secret-looking ones.
    /// </summary>
    /// <returns>A copy of the listed variables.</returns>
    IReadOnlyDictionary<string, string> GetAll();

    /// <summary>
    /// Gets every variable, secret-looking ones included, for the environment of a child process.
    /// </summary>
    /// <returns>A copy of all variables.</returns>
    IReadOnlyDictionary<string, string> Snapshot();
}

/// <summary>
/// The default instance environment.
/// </summary>
internal sealed class InstanceEnvironment : IInstanceEnvironment
{
    /// <summary>
    /// Creates the environment from the runtime's own, reduced by the filter.
    /// </summary>
    /// <param name="filter">The environment filter.</param>
    /// <param name="runtime">The runtime's environment.</param>
    public InstanceEnvironment(IEnvironmentFilter filter, IReadOnlyDictionary<string, string> runtime)
    {
        this.filter = filter;
        foreach (KeyValuePair<string, string> pair in filter.Reduce(runtime))
        {
            variables[pair.Key] = pair.Value;
        }
    }

    private readonly IEnvironmentFilter filter;
    private readonly ConcurrentDictionary<string, string> variables = new(StringComparer.Ordinal);

    /// <inheritdoc />
    public string? Get(string name)
        => variables.GetValueOrDefault(name);

    /// <inheritdoc />
    public void Set(string name, string value)
        => variables[name] = value;

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> GetAll()
        => variables.Where(pair => !filter.IsSecret(pair.Key)).OrderBy(pair => pair.Key, StringComparer.Ordinal).ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> Snapshot()
        => new Dictionary<string, string>(variables, StringComparer.Ordinal);
}
