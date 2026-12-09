namespace Markwardt.ControlScript;

/// <summary>
/// Knows which values belong to <c>secret</c> states so that dumps and logs can mask them.
/// </summary>
internal interface ISecretMask
{
    /// <summary>
    /// Gets the text printed in place of a secret value.
    /// </summary>
    string Mask { get; }

    /// <summary>
    /// Registers a secret state variable.
    /// </summary>
    /// <param name="variable">The variable.</param>
    void Track(Variable variable);

    /// <summary>
    /// Tells whether a value is currently held by a secret state.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>Whether the value is secret.</returns>
    bool IsSecret(ScriptValue value);
}

/// <summary>
/// The default mask: a value is secret while a tracked secret state holds that same value (by identity for containers, by equality for scalars).
/// </summary>
internal sealed class SecretMask : ISecretMask
{
    private readonly List<Variable> variables = [];

    /// <inheritdoc />
    public string Mask => "***";

    /// <inheritdoc />
    public void Track(Variable variable)
    {
        lock (variables)
        {
            variables.Add(variable);
        }
    }

    /// <inheritdoc />
    public bool IsSecret(ScriptValue value)
    {
        Variable[] snapshot;
        lock (variables)
        {
            snapshot = [.. variables];
        }

        foreach (Variable variable in snapshot)
        {
            if (!variable.IsInitialized)
            {
                continue;
            }

            ScriptValue held = variable.Read();
            if (ReferenceEquals(held, value) || (!value.IsContainer && value is not NullValue && held.ValueEquals(value)))
            {
                return true;
            }
        }

        return false;
    }
}
