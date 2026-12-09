namespace Markwardt.ControlScript;

/// <summary>
/// One source of properties in the cascade of a node or of one of its parts.
/// </summary>
/// <param name="Properties">The properties the layer sets.</param>
/// <param name="States">The state blocks of the layer.</param>
/// <param name="Authored">Whether a script author wrote the layer, as opposed to the widget defaults of the theme.</param>
internal sealed record StyleLayer(SceneProperties Properties, IReadOnlyDictionary<SceneState, SceneProperties> States, bool Authored);
