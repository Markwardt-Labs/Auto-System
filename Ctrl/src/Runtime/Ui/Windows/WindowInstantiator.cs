namespace Markwardt.ControlScript;

/// <summary>
/// Turns a window definition and its arguments into a live window: binds the parameters, declares the body, builds the scene tree with reactive bindings and wires the handlers. The window is not yet shown.
/// </summary>
internal interface IWindowInstantiator
{
    /// <summary>
    /// Instantiates a window.
    /// </summary>
    /// <param name="definition">The window definition.</param>
    /// <param name="arguments">The arguments, bound to the window's parameters.</param>
    /// <param name="identifier">The number that identifies the new window.</param>
    /// <param name="closer">Closes the window for its handle.</param>
    /// <param name="cancellation">Cancels the build.</param>
    /// <returns>The window instance with its scene tree built.</returns>
    /// <exception cref="ScriptException">An argument is missing, unknown or of the wrong type.</exception>
    ValueTask<IWindowInstance> Instantiate(WindowDefinition definition, CallArguments arguments, int identifier, IWindowCloser closer, CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class WindowInstantiator(IScriptProgram program, IReactiveGraph graph, INodeBuilder builder, BuildLimits? limits = null) : IWindowInstantiator
{
    /// <inheritdoc />
    public async ValueTask<IWindowInstance> Instantiate(WindowDefinition definition, CallArguments arguments, int identifier, IWindowCloser closer, CancellationToken cancellation = default)
    {
        IScriptScope scope = definition.Scope.CreateChild();
        SceneNode root = new("window", SceneWidgetKind.Window);
        WindowInstance window = new(identifier, definition, root, scope, closer, new SceneUpdateQueue(), graph) { Limits = limits ?? new() };
        BindParameters(definition.Syntax.Parameters, arguments, definition, scope);
        scope.Declare("thisWindow", window.Handle, VariableKind.Definition);
        string title = Path.GetFileNameWithoutExtension(definition.ModulePath);
        window.Values["Title"] = new TextValue(title);
        root.Properties.Set("Title", title);
        BuildLifetime lifetime = new(window);
        window.AddCleanup(lifetime);
        BuildFrame frame = new()
        {
            Window = window,
            Scope = scope,
            NameOwner = scope,
            Names = window.Names,
            Lifetime = lifetime,
            ModuleDirectory = Path.GetDirectoryName(definition.ModulePath) ?? string.Empty,
        };
        NodeBehavior behavior = builder.CreateWindowBehavior(root, scope);
        window.Register(behavior);
        try
        {
            await builder.BuildBody(root, behavior, definition.Syntax.Items, frame);
        }
        catch
        {
            lifetime.Dispose();
            throw;
        }

        return window;
    }

    private void BindParameters(IReadOnlyList<ParameterSyntax> parameters, CallArguments arguments, WindowDefinition definition, IScriptScope scope)
    {
        if (arguments.Positional.Count > parameters.Count && !arguments.TrimExcess)
        {
            throw ScriptException.TypeError($"{definition.Name} takes at most {parameters.Count} arguments but {arguments.Positional.Count} were given");
        }

        foreach (KeyValuePair<string, ScriptValue> named in arguments.Named)
        {
            if (parameters.All(parameter => parameter.Name != named.Key))
            {
                throw ScriptException.TypeError($"{definition.Name} has no parameter '{named.Key}'.{parameters.Select(parameter => parameter.Name).DidYouMean(named.Key)}");
            }
        }

        for (int index = 0; index < parameters.Count; index++)
        {
            ParameterSyntax parameter = parameters[index];
            ScriptType? type = parameter.Type is null ? null : program.Evaluator.ResolveType(parameter.Type, definition.Scope);
            ScriptValue? given = arguments.Named.Any(entry => entry.Key == parameter.Name)
                ? arguments.Named.First(entry => entry.Key == parameter.Name).Value
                : index < arguments.Positional.Count ? arguments.Positional[index] : null;
            ScriptValue value = given
                ?? (parameter.Default is not null
                    ? program.Evaluator.EvaluateSynchronously(parameter.Default, scope, type, parameter.Name)
                    : throw ScriptException.ValueError($"{definition.Name} needs the argument '{parameter.Name}'"));
            if (type is not null)
            {
                value = type.Coerce(value);
            }

            Variable variable = new(parameter.Name, VariableKind.Let, type);
            variable.Attach(graph.CreateState(parameter.Name, value));
            scope.Add(variable);
        }
    }
}
