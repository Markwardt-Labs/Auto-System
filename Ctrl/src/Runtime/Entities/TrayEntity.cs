namespace Markwardt.ControlScript;

/// <summary>
/// A <c>tray</c> entity: evaluates the reactive properties of the tray and of its menu items into a <see cref="TrayModel"/>, hands it to the <see cref="ITrayHost"/> and runs the click handlers. While the icon is visible it keeps the instance alive.
/// </summary>
internal sealed class TrayEntity : IEntityRuntime
{
    /// <summary>
    /// Creates a tray entity that shows nothing yet.
    /// </summary>
    /// <param name="context">The hosting instance.</param>
    /// <param name="definition">The definition.</param>
    public TrayEntity(IEntityContext context, TrayDefinition definition)
    {
        this.context = context;
        Definition = definition;
    }

    /// <summary>
    /// A menu entry of the tray with the expressions that drive it and its handler.
    /// </summary>
    private sealed class Entry
    {
        public required string Id { get; init; }

        public required bool IsSeparator { get; init; }

        public ExpressionSyntax? Label { get; set; }

        public Dictionary<string, ExpressionSyntax> Properties { get; } = [];

        public ScriptFunction? Click { get; set; }

        public List<Entry> Children { get; } = [];

        public Dictionary<string, ScriptValue> Values { get; } = [];
    }

    private readonly IEntityContext context;
    private readonly List<IBinding> bindings = [];
    private readonly Dictionary<string, ExpressionSyntax> own = [];
    private readonly Dictionary<string, ScriptValue> ownValues = [];
    private readonly Dictionary<string, ScriptFunction> ownHandlers = [];
    private readonly List<Entry> entries = [];
    private ITrayIcon? icon;
    private IDisposable? activity;
    private bool launched;
    private bool warned;

    /// <summary>
    /// Gets the definition the tray was created from.
    /// </summary>
    public TrayDefinition Definition { get; }

    /// <summary>
    /// Gets the model the tray currently shows.
    /// </summary>
    public TrayModel Model => BuildModel();

    /// <inheritdoc />
    public string Kind => "Tray";

    /// <inheritdoc />
    public string Name => Definition.Name;

    /// <inheritdoc />
    public bool IsRunning => icon is not null && Model.Visible;

    /// <inheritdoc />
    public ScriptValue GetMember(string name)
    {
        lock (ownValues)
        {
            return name switch
            {
                "Icon" or "Tooltip" => ownValues.GetValueOrDefault(name) ?? NullValue.Instance,
                "Visible" => ownValues.GetValueOrDefault(name) ?? ConditionValue.True,
                "IsRunning" => ConditionValue.Of(IsRunning),
                _ => throw ScriptException.ReferenceError($"The tray {Name} has no member '{name}'; it has Icon, Tooltip, Visible and IsRunning"),
            };
        }
    }

    /// <inheritdoc />
    public void Launch()
    {
        if (launched)
        {
            return;
        }

        launched = true;
        IScriptScope scope = Definition.Scope;
        IEvaluator evaluator = context.Evaluator;
        Collect(evaluator, scope, Definition.Syntax.Items, null, entries);
        foreach (KeyValuePair<string, ExpressionSyntax> property in own)
        {
            Bind(evaluator, scope, $"{Name}.{property.Key}", property.Value, value =>
            {
                lock (ownValues)
                {
                    ownValues[property.Key] = value;
                }
            });
        }

        BindEntries(evaluator, scope, entries);
        if (context.Trays is not { IsSupported: true } host)
        {
            if (!warned)
            {
                warned = true;
                context.Warn($"The tray {Name} is not shown: the desktop offers no notification area");
            }

            return;
        }

        icon = host.Create(BuildModel(), OnEvent);
        activity = context.Scheduler.KeepAlive($"tray {Name}");
    }

    /// <inheritdoc />
    public ValueTask Stop(CancellationToken cancellation = default)
    {
        Dispose();
        return ValueTask.CompletedTask;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (IBinding binding in bindings)
        {
            binding.Dispose();
        }

        bindings.Clear();
        icon?.Dispose();
        icon = null;
        Interlocked.Exchange(ref activity, null)?.Dispose();
        launched = false;
    }

    private void Collect(IEvaluator evaluator, IScriptScope scope, IReadOnlyList<NodeItemSyntax> items, Entry? owner, List<Entry> target)
    {
        foreach (NodeItemSyntax item in items)
        {
            switch (item)
            {
                case PropertyItemSyntax property when owner is null:
                    own[property.Name] = property.Value;
                    break;
                case PropertyItemSyntax property:
                    owner.Properties[property.Name] = property.Value;
                    break;
                case NodeStatementSyntax { Statement: HandlerSyntax handler }:
                    ScriptFunction function = evaluator.CreateHandler($"tray {Name} on {handler.EventName}", handler.Parameters, handler.Body, scope);
                    if (owner is null)
                    {
                        ownHandlers[handler.EventName] = function;
                    }
                    else if (handler.EventName == "Click")
                    {
                        owner.Click = function;
                    }

                    break;
                case NodeElementSyntax element:
                    Entry entry = new() { Id = owner is null ? target.Count.ToString(CultureInfo.InvariantCulture) : $"{owner.Id}.{target.Count}", IsSeparator = element.Name == "Separator" };
                    ArgumentSyntax? label = element.Arguments.FirstOrDefault(argument => argument.Name is null or "Label");
                    entry.Label = label?.Value;
                    if (element.DefaultEvent is StatementSyntax statement)
                    {
                        BodySyntax body = new() { Span = statement.Span, Statements = [statement], IsInline = true };
                        entry.Click = evaluator.CreateHandler($"tray {Name} MenuItem click", [new ParameterSyntax { Span = statement.Span, Name = "event" }], body, scope);
                    }

                    target.Add(entry);
                    Collect(evaluator, scope, element.Items, entry, entry.Children);
                    break;
            }
        }
    }

    private void BindEntries(IEvaluator evaluator, IScriptScope scope, List<Entry> list)
    {
        foreach (Entry entry in list)
        {
            if (entry.Label is not null)
            {
                Bind(evaluator, scope, $"{Name}.{entry.Id}.Label", entry.Label, value => entry.Values["Label"] = value);
            }

            foreach (KeyValuePair<string, ExpressionSyntax> property in entry.Properties)
            {
                Bind(evaluator, scope, $"{Name}.{entry.Id}.{property.Key}", property.Value, value => entry.Values[property.Key] = value);
            }

            BindEntries(evaluator, scope, entry.Children);
        }
    }

    private void Bind(IEvaluator evaluator, IScriptScope scope, string name, ExpressionSyntax expression, Action<ScriptValue> store)
    {
        try
        {
            IBinding binding = context.Graph.CreateBinding(
                name,
                () => evaluator.EvaluateSynchronously(expression, scope, null, name),
                value =>
                {
                    store(value);
                    Push();
                },
                failure => context.ReportError(name, failure));
            bindings.Add(binding);
            store(binding.Value);
        }
        catch (ScriptException exception)
        {
            context.ReportError(name, exception);
        }
    }

    private void Push()
        => icon?.Update(BuildModel());

    private TrayModel BuildModel()
    {
        lock (ownValues)
        {
            return new TrayModel
            {
                Name = Name,
                Icon = ownValues.GetValueOrDefault("Icon") is TextValue iconText ? iconText.Text : null,
                Tooltip = ownValues.GetValueOrDefault("Tooltip") is TextValue tooltip ? tooltip.Text : null,
                Visible = ownValues.GetValueOrDefault("Visible") is not ConditionValue { Value: false },
                Items = [.. entries.Select(ToItem)],
            };
        }
    }

    private TrayMenuItem ToItem(Entry entry)
        => new()
        {
            Id = entry.Id,
            IsSeparator = entry.IsSeparator,
            Label = entry.Values.GetValueOrDefault("Label")?.ToText() ?? string.Empty,
            Enabled = entry.Values.GetValueOrDefault("Enabled") is not ConditionValue { Value: false },
            Visible = entry.Values.GetValueOrDefault("Visible") is not ConditionValue { Value: false },
            Checked = entry.Values.GetValueOrDefault("Checked") is ConditionValue check ? check.Value : null,
            Children = [.. entry.Children.Select(ToItem)],
        };

    private Entry? Find(List<Entry> list, string id)
    {
        foreach (Entry entry in list)
        {
            if (entry.Id == id)
            {
                return entry;
            }

            if (Find(entry.Children, id) is Entry child)
            {
                return child;
            }
        }

        return null;
    }

    private void OnEvent(TrayEvent trayEvent)
    {
        ScriptFunction? handler = trayEvent.Kind switch
        {
            TrayEventKind.Click => ownHandlers.GetValueOrDefault("Click"),
            TrayEventKind.RightClick => ownHandlers.GetValueOrDefault("RightClick"),
            TrayEventKind.Scroll => ownHandlers.GetValueOrDefault("Scroll"),
            _ => trayEvent.ItemId is null ? null : Find(entries, trayEvent.ItemId)?.Click,
        };
        if (handler is null)
        {
            return;
        }

        ScriptValue argument = trayEvent.Kind == TrayEventKind.Scroll ? MapValue.Of([new("Delta", new IntegerValue(trayEvent.Delta))]) : MapValue.Of([]);
        context.StartTask(async token => await handler.Invoke(CallArguments.Callback(argument), token), $"tray {Name} {trayEvent.Kind}");
    }
}
