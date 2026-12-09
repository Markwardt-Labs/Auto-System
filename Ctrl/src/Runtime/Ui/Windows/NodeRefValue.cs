namespace Markwardt.ControlScript;

/// <summary>
/// A name that refers to a node of a window or component: the node itself, or a node set when the name labels repeated content, which is indexed by the item's key (<c>Get(key)</c>) or position and iterated with <c>Items</c>.
/// </summary>
/// <param name="window">The window.</param>
/// <param name="names">The names of the window or component.</param>
/// <param name="name">The node name.</param>
internal sealed class NodeRefValue(IWindowInstance window, NameScope names, string name) : TypeValue, IIndexable
{
    /// <inheritdoc />
    public override string Name { get; } = name;

    /// <inheritdoc />
    public override string TypeName => names.IsRepeated(Name) ? "NodeSet" : "Node";

    /// <summary>
    /// Finds the handles of the named nodes.
    /// </summary>
    /// <returns>The handles in tree registration order.</returns>
    public IReadOnlyList<NodeHandle> Handles()
        => [.. names.Find(Name).Select(node => new NodeHandle(window, node))];

    /// <inheritdoc />
    public override ScriptValue GetMember(string member)
    {
        IReadOnlyList<NodeHandle> handles = Handles();
        if (names.IsRepeated(Name))
        {
            switch (member)
            {
                case "Length" or "Count":
                    return new IntegerValue(handles.Count);
                case "Items":
                    return ListValue.Of(handles);
                case "Get":
                    return new FunctionValue(new NativeCallable("Get", (arguments, _) => ValueTask.FromResult(Get(arguments.Positional.Count > 0 ? arguments.Positional[0] : NullValue.Instance))));
            }
        }

        return handles.Count > 0
            ? handles[0].GetMember(member)
            : throw ScriptException.NotFoundError($"The node '{Name}' does not exist in {window.Definition.Name} right now");
    }

    /// <inheritdoc />
    public ScriptValue GetIndex(ScriptValue index)
        => names.IsRepeated(Name) ? Get(index) : throw ScriptException.TypeError($"The node '{Name}' is not repeated content, so it cannot be indexed");

    private ScriptValue Get(ScriptValue index)
    {
        foreach (SceneNode node in names.Find(Name))
        {
            NodeBehavior? behavior = window.FindBehavior(node);
            if (behavior?.RepeatKey is ScriptValue key && key.ValueEquals(index))
            {
                return new NodeHandle(window, node);
            }
        }

        if (index is IntegerValue position && position.Value >= 0 && position.Value < names.Find(Name).Count)
        {
            return new NodeHandle(window, names.Find(Name)[(int)position.Value]);
        }

        throw ScriptException.NotFoundError($"The node set '{Name}' has no node for {index.Describe()}");
    }
}
