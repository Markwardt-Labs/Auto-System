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

        public Section Children { get; } = new();

        public Dictionary<string, ScriptValue> Values { get; } = [];

        public int NextChild { get; set; }
    }

    /// <summary>
    /// A stretch of a menu: entries and the stretches of <c>if</c>, <c>for</c> and <c>match</c> between them, with the bindings that drive them.
    /// </summary>
    private sealed class Section : IDisposable
    {
        public List<object> Parts { get; } = [];

        public List<IDisposable> Owned { get; } = [];

        public IEnumerable<Entry> Entries => Parts.SelectMany(part => part is Section nested ? nested.Entries : [(Entry)part]);

        public void Dispose()
        {
            foreach (IDisposable owned in Owned)
            {
                owned.Dispose();
            }

            foreach (object part in Parts)
            {
                (part is Section nested ? nested : ((Entry)part).Children).Dispose();
            }

            Owned.Clear();
            Parts.Clear();
        }
    }

    private readonly IEntityContext context;
    private readonly Dictionary<string, ScriptValue> ownValues = [];
    private readonly Dictionary<string, ScriptFunction> ownHandlers = [];
    private readonly Section root = new();
    private INodeStructures? structures;
    private int nextId;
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
        structures = new NodeStructures(context.Graph, context.Evaluator, context.Operations);
        lock (ownValues)
        {
            Build(root, Definition.Syntax.Items, Definition.Scope.CreateChild(), null);
        }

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
        lock (ownValues)
        {
            root.Dispose();
            ownHandlers.Clear();
            nextId = 0;
        }

        icon?.Dispose();
        icon = null;
        Interlocked.Exchange(ref activity, null)?.Dispose();
        launched = false;
    }

    private void Build(Section section, IReadOnlyList<NodeItemSyntax> items, IScriptScope scope, Entry? owner)
    {
        Declare(section, items, scope);
        foreach (NodeItemSyntax item in items)
        {
            switch (item)
            {
                case PropertyItemSyntax property when owner is null:
                    Bind(section, scope, $"{Name}.{property.Name}", property.Value, value => ownValues[property.Name] = value);
                    break;
                case PropertyItemSyntax property:
                    Bind(section, scope, $"{Name}.{owner.Id}.{property.Name}", property.Value, value => owner.Values[property.Name] = value);
                    break;
                case NodeStatementSyntax { Statement: HandlerSyntax handler }:
                    ScriptFunction function = context.Evaluator.CreateHandler($"tray {Name} on {handler.EventName}", handler.Parameters, handler.Body, scope);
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
                    BuildEntry(section, element, scope, owner);
                    break;
                case NodeIfSyntax conditional:
                    BuildIf(section, conditional, scope, owner);
                    break;
                case NodeForSyntax loop:
                    BuildFor(section, loop, scope, owner);
                    break;
                case NodeMatchSyntax match:
                    BuildMatch(section, match, scope, owner);
                    break;
            }
        }
    }

    private void Declare(Section section, IReadOnlyList<NodeItemSyntax> items, IScriptScope scope)
    {
        IEvaluator evaluator = context.Evaluator;
        IEnumerable<StatementSyntax> statements = items.OfType<NodeStatementSyntax>().Select(item => item.Statement);
        foreach (FunctionDeclarationSyntax function in statements.OfType<FunctionDeclarationSyntax>())
        {
            scope.Declare(function.Name, new FunctionValue(evaluator.CreateFunction(function, scope)), VariableKind.Definition);
        }

        foreach (StatementSyntax statement in statements)
        {
            try
            {
                switch (statement)
                {
                    case DeriveDeclarationSyntax derive:
                        evaluator.DeclareDerive(derive, scope);
                        break;
                    case VariableDeclarationSyntax variable:
                        ValueTask<ScriptValue> declared = evaluator.Execute([variable], scope, $"tray {Name}");
                        if (!declared.IsCompleted)
                        {
                            throw ScriptException.ValueError("Building a tray cannot suspend");
                        }

                        declared.GetAwaiter().GetResult();
                        break;
                    case EffectSyntax effect:
                        section.Owned.Add(evaluator.CreateEffect(effect, scope, "effect"));
                        break;
                    case FunctionDeclarationSyntax or HandlerSyntax:
                        break;
                    default:
                        throw ScriptException.ValueError($"A {statement.GetType().Name.Replace("Syntax", string.Empty)} cannot be written in a tray");
                }
            }
            catch (ScriptException exception)
            {
                context.ReportError($"tray {Name}", exception);
            }
        }
    }

    private void BuildEntry(Section section, NodeElementSyntax element, IScriptScope scope, Entry? owner)
    {
        Entry entry = new()
        {
            Id = owner is null ? (nextId++).ToString(CultureInfo.InvariantCulture) : $"{owner.Id}.{owner.NextChild++}",
            IsSeparator = element.Name == "Separator",
        };
        section.Parts.Add(entry);
        ArgumentSyntax? label = element.Arguments.FirstOrDefault(argument => argument.Name is null or "Label" or "Title");
        if (label is not null)
        {
            Bind(section, scope, $"{Name}.{entry.Id}.Label", label.Value, value => entry.Values["Label"] = value);
        }

        if (element.DefaultEvent is StatementSyntax statement)
        {
            BodySyntax body = new() { Span = statement.Span, Statements = [statement], IsInline = true };
            entry.Click = context.Evaluator.CreateHandler($"tray {Name} MenuItem click", [new ParameterSyntax { Span = statement.Span, Name = "event" }], body, scope);
        }

        Build(entry.Children, element.Items, scope.CreateChild(), entry);
    }

    private void BuildIf(Section section, NodeIfSyntax node, IScriptScope scope, Entry? owner)
    {
        Section content = new();
        section.Parts.Add(content);
        int shown = -1;
        Structure(section, "if", () => new IntegerValue(structures!.ChooseBranch(node, scope)), value =>
        {
            int branch = (int)((IntegerValue)value).Value;
            if (branch == shown)
            {
                return;
            }

            shown = branch;
            content.Dispose();
            if (branch >= 0)
            {
                NodeBlockSyntax block = branch < node.Branches.Count ? node.Branches[branch].Block : node.ElseBlock!;
                Build(content, block.Items, scope.CreateChild(), owner);
            }
        });
    }

    private void BuildMatch(Section section, NodeMatchSyntax node, IScriptScope scope, Entry? owner)
    {
        Section content = new();
        section.Parts.Add(content);
        int shown = -1;
        Structure(section, "match", () => structures!.ChooseArm(node, scope), value =>
        {
            int index = (int)(value is ListValue pair ? ((IntegerValue)pair[0]).Value : ((IntegerValue)value).Value);
            if (index == shown && value is not ListValue)
            {
                return;
            }

            shown = index;
            content.Dispose();
            NodeMatchArmSyntax arm = node.Arms[index];
            IScriptScope armScope = scope.CreateChild();
            if (value is ListValue bound)
            {
                ValueTask<bool> matched = context.Evaluator.Bind(arm.Pattern, bound[1], armScope);
                if (!matched.IsCompleted)
                {
                    throw ScriptException.ValueError("Building a tray cannot suspend");
                }

                matched.GetAwaiter().GetResult();
            }

            Build(content, arm.Block.Items, armScope, owner);
        });
    }

    private void BuildFor(Section section, NodeForSyntax node, IScriptScope scope, Entry? owner)
    {
        Section content = new();
        section.Parts.Add(content);
        Dictionary<string, (Section Content, IStateCell Item)> live = [];
        Structure(section, "for", () => context.Evaluator.EvaluateSynchronously(node.Iterable, scope, null, "for"), value =>
        {
            // A branch that replaced this loop has disposed of what was built.
            if (content.Parts.Count == 0)
            {
                live.Clear();
            }

            Dictionary<string, (Section Content, IStateCell Item)> next = [];
            List<object> order = [];
            foreach ((ScriptValue item, int index) in context.Operations.Iterate(value).Select((item, index) => (item, index)))
            {
                ScriptValue keyValue = structures!.KeyOf(node.Key, node.Pattern, item, scope) ?? new IntegerValue(index);
                string key = keyValue.TypeName + ":" + keyValue.ToText();
                for (int duplicate = 2; next.ContainsKey(key); duplicate++)
                {
                    key = keyValue.TypeName + ":" + keyValue.ToText() + "#" + duplicate;
                }

                if (live.Remove(key, out (Section Content, IStateCell Item) entry))
                {
                    entry.Item.Assign(item);
                }
                else
                {
                    entry = CreateItem(node, item, scope, owner);
                }

                next[key] = entry;
                order.Add(entry.Content);
            }

            foreach ((Section stale, _) in live.Values)
            {
                stale.Dispose();
            }

            live = next;
            content.Parts.Clear();
            content.Parts.AddRange(order);
        });
    }

    private (Section Content, IStateCell Item) CreateItem(NodeForSyntax node, ScriptValue item, IScriptScope scope, Entry? owner)
    {
        IScriptScope itemScope = scope.CreateChild();
        string? name = (node.Pattern as BindingPatternSyntax)?.Name;
        IStateCell cell = context.Graph.CreateState(name ?? "item", item);
        if (name is null)
        {
            structures!.DeclareDestructured(node.Pattern, cell, itemScope);
        }
        else
        {
            Variable variable = new(name, VariableKind.Let);
            variable.Attach(cell);
            itemScope.Add(variable);
        }

        Section content = new();
        Build(content, node.Block.Items, itemScope, owner);
        return (content, cell);
    }

    private void Structure(Section section, string kind, Func<ScriptValue> compute, Action<ScriptValue> show)
    {
        string name = $"tray {Name} {kind}";
        void Show(ScriptValue value)
        {
            lock (ownValues)
            {
                try
                {
                    show(value);
                }
                catch (ScriptException exception)
                {
                    context.ReportError(name, exception);
                }
            }
        }

        try
        {
            IBinding binding = context.Graph.CreateBinding(
                name,
                compute,
                value =>
                {
                    Show(value);
                    Push();
                },
                failure => context.ReportError(name, failure));
            section.Owned.Add(binding);
            Show(binding.Value);
        }
        catch (ScriptException exception)
        {
            context.ReportError(name, exception);
        }
    }

    private void Bind(Section section, IScriptScope scope, string name, ExpressionSyntax expression, Action<ScriptValue> store)
    {
        void Store(ScriptValue value)
        {
            lock (ownValues)
            {
                store(value);
            }
        }

        try
        {
            IBinding binding = context.Graph.CreateBinding(
                name,
                () => context.Evaluator.EvaluateSynchronously(expression, scope, null, name),
                value =>
                {
                    Store(value);
                    Push();
                },
                failure => context.ReportError(name, failure));
            section.Owned.Add(binding);
            Store(binding.Value);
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
                Items = [.. root.Entries.Select(ToItem)],
            };
        }
    }

    private TrayMenuItem ToItem(Entry entry)
        => new()
        {
            Id = entry.Id,
            IsSeparator = entry.IsSeparator,
            Label = (entry.Values.GetValueOrDefault("Label") ?? entry.Values.GetValueOrDefault("Title"))?.ToText() ?? string.Empty,
            Enabled = entry.Values.GetValueOrDefault("Enabled") is not ConditionValue { Value: false },
            Visible = entry.Values.GetValueOrDefault("Visible") is not ConditionValue { Value: false },
            Checked = entry.Values.GetValueOrDefault("Checked") is ConditionValue check ? check.Value : null,
            Children = [.. entry.Children.Entries.Select(ToItem)],
        };

    private Entry? Find(Section section, string id)
    {
        foreach (Entry entry in section.Entries)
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
        ScriptFunction? handler;
        lock (ownValues)
        {
            handler = trayEvent.Kind switch
            {
                TrayEventKind.Click => ownHandlers.GetValueOrDefault("Click"),
                TrayEventKind.RightClick => ownHandlers.GetValueOrDefault("RightClick"),
                TrayEventKind.Scroll => ownHandlers.GetValueOrDefault("Scroll"),
                _ => trayEvent.ItemId is null ? null : Find(root, trayEvent.ItemId)?.Click,
            };
        }

        if (handler is null)
        {
            return;
        }

        ScriptValue argument = trayEvent.Kind == TrayEventKind.Scroll ? MapValue.Of([new("Delta", new IntegerValue(trayEvent.Delta))]) : MapValue.Of([]);
        context.StartTask(async token => await handler.Invoke(CallArguments.Callback(argument), token), $"tray {Name} {trayEvent.Kind}");
    }
}
