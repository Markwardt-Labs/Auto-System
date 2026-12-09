namespace Markwardt.ControlScript;

/// <summary>
/// A property whose value is not copied to the scene as it is: a list of items, a selection or a function that a widget-specific builder turns into rows, labels or window settings.
/// </summary>
/// <param name="Info">The property.</param>
/// <param name="Expression">The expression, or the target of a two-way binding.</param>
/// <param name="TwoWay">Whether the property is bound with <c>&lt;=&gt;</c>.</param>
internal sealed record ScriptItem(UiWidgetPropertyInfo Info, ExpressionSyntax Expression, bool TwoWay);
