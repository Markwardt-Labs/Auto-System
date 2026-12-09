namespace Markwardt.ControlScript;

/// <summary>
/// A reusable set of properties, state blocks and part blocks: a named `style` entity, an anonymous type style (`style for Button`), a named style restricted to a widget kind (`style Primary for Button`), or the widget defaults of a theme.
/// </summary>
internal sealed class SceneStyle
{
    /// <summary>
    /// Initializes a style.
    /// </summary>
    /// <param name="name">The style name, empty for a type style.</param>
    /// <param name="target">What the style is tied to with <c>for</c>, or null for a style any widget may use.</param>
    public SceneStyle(string name, SceneStyleTarget? target = null)
    {
        Name = name;
        Target = target;
    }

    private readonly Dictionary<SceneState, SceneProperties> states = [];

    private readonly Dictionary<string, ScenePartBlock> parts = [];

    /// <summary>
    /// Gets the style name.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets what the style is tied to, or null.
    /// </summary>
    public SceneStyleTarget? Target { get; }

    /// <summary>
    /// Gets a value indicating whether the style applies to every matching widget without being named: it is tied to a target and has no name.
    /// </summary>
    public bool IsTypeStyle => Target is not null && Name.Length == 0;

    /// <summary>
    /// Gets the properties that apply whenever the style is used.
    /// </summary>
    public SceneProperties Properties { get; } = new();

    /// <summary>
    /// Gets the state blocks that have been defined.
    /// </summary>
    public IReadOnlyDictionary<SceneState, SceneProperties> States => states;

    /// <summary>
    /// Gets the part blocks that have been defined, by part name.
    /// </summary>
    public IReadOnlyDictionary<string, ScenePartBlock> Parts => parts;

    /// <summary>
    /// Gets the properties of a state block, creating it when missing.
    /// </summary>
    /// <param name="state">The state.</param>
    /// <returns>The block properties.</returns>
    public SceneProperties State(SceneState state)
    {
        if (!states.TryGetValue(state, out SceneProperties? properties))
        {
            properties = new SceneProperties();
            states[state] = properties;
        }

        return properties;
    }

    /// <summary>
    /// Gets a part block, creating it when missing.
    /// </summary>
    /// <param name="name">The part name (<c>Thumb</c>).</param>
    /// <returns>The block.</returns>
    public ScenePartBlock Part(string name)
    {
        if (!parts.TryGetValue(name, out ScenePartBlock? block))
        {
            block = new ScenePartBlock();
            parts[name] = block;
        }

        return block;
    }
}
