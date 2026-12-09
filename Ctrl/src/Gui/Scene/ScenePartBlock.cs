namespace Markwardt.ControlScript;

/// <summary>
/// The styling of one part of a control: properties plus state blocks that can be nested inside the part.
/// </summary>
internal sealed class ScenePartBlock
{
    /// <summary>
    /// Initializes a part block.
    /// </summary>
    /// <param name="changed">Called when the block changes, or null.</param>
    public ScenePartBlock(Action? changed = null)
    {
        this.changed = changed;
        Properties = new SceneProperties(changed);
    }

    private readonly Dictionary<SceneState, SceneProperties> states = [];

    private readonly Action? changed;

    /// <summary>
    /// Gets the properties that apply to the part.
    /// </summary>
    public SceneProperties Properties { get; }

    /// <summary>
    /// Gets the state blocks that have been defined.
    /// </summary>
    public IReadOnlyDictionary<SceneState, SceneProperties> States => states;

    /// <summary>
    /// Gets a value indicating whether the block sets nothing.
    /// </summary>
    public bool IsEmpty => Properties.Count == 0 && states.Values.All(block => block.Count == 0);

    /// <summary>
    /// Gets the properties of a state block, creating it when missing.
    /// </summary>
    /// <param name="state">The state.</param>
    /// <returns>The block properties.</returns>
    public SceneProperties State(SceneState state)
    {
        if (!states.TryGetValue(state, out SceneProperties? properties))
        {
            properties = new SceneProperties(changed);
            states[state] = properties;
        }

        return properties;
    }

    /// <summary>
    /// Removes a state block.
    /// </summary>
    /// <param name="state">The state.</param>
    /// <returns>True when the block existed.</returns>
    public bool RemoveState(SceneState state)
    {
        bool removed = states.Remove(state);
        if (removed)
        {
            changed?.Invoke();
        }

        return removed;
    }

    /// <summary>
    /// Determines whether another block has the same properties and state blocks.
    /// </summary>
    /// <param name="other">The other block.</param>
    /// <returns>True when both set the same values.</returns>
    public bool SameAs(ScenePartBlock other)
        => Properties.SameAs(other.Properties)
            && states.Count == other.states.Count
            && states.All(entry => other.states.TryGetValue(entry.Key, out SceneProperties? block) && entry.Value.SameAs(block));

    /// <summary>
    /// Replaces the content of another block with a copy of this one.
    /// </summary>
    /// <param name="target">The block to overwrite.</param>
    public void CopyTo(ScenePartBlock target)
    {
        Properties.CopyTo(target.Properties);
        foreach (SceneState state in target.states.Keys.Where(state => !states.ContainsKey(state)).ToArray())
        {
            target.RemoveState(state);
        }

        foreach (KeyValuePair<SceneState, SceneProperties> entry in states)
        {
            entry.Value.CopyTo(target.State(entry.Key));
        }
    }
}
