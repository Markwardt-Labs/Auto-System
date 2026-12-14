namespace Markwardt.ControlScript;

internal sealed partial class NodeBuilder
{
    private IStateCell BindSelection(SceneNode node, NodeBehavior behavior, Dictionary<string, ScriptItem> scripted, BuildFrame frame)
    {
        IStateCell selected = graph.CreateState("SelectedIndex", NullValue.Instance);

        void Show(ScriptValue value)
        {
            selected.Assign(value);
            behavior.Values["SelectedIndex"] = value;
            frame.Window.Updates.Post(() =>
            {
                if (value is IntegerValue index)
                {
                    node.Properties.Set("SelectedIndex", (int)index.Value);
                }
                else
                {
                    node.Properties.Remove("SelectedIndex");
                }
            });
        }

        behavior.Select = async index =>
        {
            ScriptValue value = new IntegerValue(index);
            if (behavior.WriteBack.TryGetValue("SelectedIndex", out Func<ScriptValue, ValueTask>? write))
            {
                await write(value);
            }

            Show(value);
        };
        if (scripted.TryGetValue("SelectedIndex", out ScriptItem? item))
        {
            CreateStructuralBinding("SelectedIndex", () => Evaluate(item.Expression, frame.Scope, null, "SelectedIndex"), Show, frame);
        }

        return selected;
    }

    private void BindRow(SceneNode row, RepeatItem item, IStateCell selected, BuildFrame frame)
        => BindBundle(
            "row",
            () => ListValue.Of([item.IndexCell.Value, selected.Value, item.PositionCell.Value]),
            frame,
            bundle =>
            {
                ListValue pair = (ListValue)bundle;
                int index = (int)((IntegerValue)pair[0]).Value;
                int position = (int)((IntegerValue)pair[2]).Value;
                bool isSelected = pair[1] is IntegerValue chosen && chosen.Value == index;
                return () =>
                {
                    row.Properties.Set("Index", position);
                    row.Properties.Set("ItemIndex", index);
                    row.Selected = isSelected;
                    row.Invalidate();
                };
            });

    private ScriptValue? ItemKeyFrom(ScriptItem? keyItem, BuildFrame frame, RepeatEntry entry)
    {
        if (keyItem is not null && Evaluate(keyItem.Expression, frame.Scope, null, "ItemKey") is FunctionValue function)
        {
            return function.Callable.Invoke(CallArguments.Of(entry.Item)).CompleteSynchronously();
        }

        return structures.DefaultKey(entry.Item);
    }

    private void BuildList(SceneNode node, NodeBehavior behavior, IReadOnlyList<NodeItemSyntax> items, Dictionary<string, ScriptItem> scripted, BuildFrame frame, ChildAssembly assembly)
    {
        scripted.TryGetValue("Items", out ScriptItem? itemsItem);
        scripted.TryGetValue("ItemKey", out ScriptItem? keyItem);
        TemplateSyntax? template = items.OfType<TemplateSyntax>().FirstOrDefault(candidate => candidate.Kind == TemplateKind.Item);
        IStateCell selected = BindSelection(node, behavior, scripted, frame);
        IReadOnlyList<RepeatEntry> all = [];
        string itemName = template is { Parameters.Count: > 0 } ? template.Parameters[0].Name : "item";
        string indexName = template is { Parameters.Count: > 1 } ? template.Parameters[1].Name : "index";
        RepeatSegment rows = new(graph, frame.Window, frame.Lifetime, frame.Scope, itemName, indexName, entry => ItemKeyFrom(keyItem, frame, entry), item =>
        {
            SceneNode row = new(item.Key, SceneWidgetKind.ListItem);
            item.Lifetime.Track(row);
            BuildFrame itemFrame = frame with { Scope = item.Scope, Lifetime = item.Lifetime, Repeated = true, RepeatKey = item.KeyValue, Path = $"{frame.Path}/{item.Key}" };
            BindRow(row, item, selected, itemFrame);
            if (template is not null)
            {
                BuildTemplate(row, template, itemFrame);
            }
            else
            {
                BindBundle("row text", () => new TextValue(item.ItemCell.Value.ToText()), itemFrame, text => () => row.Text = ((TextValue)text).Text);
            }

            return new StaticSegment([row]);
        });
        assembly.Add(rows);
        void ShowRows()
            => rows.Reconcile([.. all.Skip(behavior.Realized.First).Take(behavior.Realized.Count)]);

        behavior.Realize = range =>
        {
            behavior.Realized = range;
            ShowRows();
        };
        if (itemsItem is not null)
        {
            CreateStructuralBinding(
                "Items",
                () => Evaluate(itemsItem.Expression, frame.Scope, null, "Items"),
                value =>
                {
                    all = Entries(value);
                    ShowRows();
                    behavior.Values["Items"] = value;
                    int total = all.Count;
                    frame.Window.Updates.Post(() => node.Properties.Set("ItemCount", total));
                },
                frame);
        }
    }

    private void BuildTable(SceneNode node, NodeBehavior behavior, IReadOnlyList<NodeItemSyntax> items, Dictionary<string, ScriptItem> scripted, BuildFrame frame, ChildAssembly assembly)
    {
        scripted.TryGetValue("Items", out ScriptItem? itemsItem);
        IStateCell selected = BindSelection(node, behavior, scripted, frame);
        IReadOnlyList<RepeatEntry> all = [];
        IStateCell sortColumn = graph.CreateState("SortColumn", NullValue.Instance);
        IStateCell sortDirection = graph.CreateState("SortDirection", new TextValue("Ascending"));
        node.Properties.Set("SortDirection", "Ascending");

        void ShowSort(string name, IStateCell cell, ScriptValue value)
        {
            cell.Assign(value);
            behavior.Values[name] = value is EnumerationMember member ? new TextValue(member.Name) : value;
            frame.Window.Updates.Post(() =>
            {
                if (value is NullValue)
                {
                    node.Properties.Remove(name);
                }
                else
                {
                    node.Properties.Set(name, value is EnumerationMember member ? member.Name : value is IntegerValue index ? (int)index.Value : value.ToText());
                }
            });
        }

        if (scripted.TryGetValue("SortColumn", out ScriptItem? columnItem))
        {
            CreateStructuralBinding("SortColumn", () => Evaluate(columnItem.Expression, frame.Scope, null, "SortColumn"), value => ShowSort("SortColumn", sortColumn, value), frame);
        }

        if (scripted.TryGetValue("SortDirection", out ScriptItem? directionItem))
        {
            CreateStructuralBinding("SortDirection", () => Evaluate(directionItem.Expression, frame.Scope, ScriptType.ForEnumeration(BuiltinEnumerations.Find("SortDirection")!), "SortDirection"), value => ShowSort("SortDirection", sortDirection, new TextValue(value is EnumerationMember member ? member.Name : value.ToText())), frame);
        }

        behavior.Sort = async columnIndex =>
        {
            bool same = sortColumn.Value is IntegerValue current && current.Value == columnIndex;
            string direction = same && sortDirection.Value.ToText() == "Ascending" ? "Descending" : "Ascending";
            ShowSort("SortColumn", sortColumn, new IntegerValue(columnIndex));
            ShowSort("SortDirection", sortDirection, new TextValue(direction));
            if (behavior.WriteBack.TryGetValue("SortColumn", out Func<ScriptValue, ValueTask>? writeColumn))
            {
                await writeColumn(new IntegerValue(columnIndex));
            }

            if (behavior.WriteBack.TryGetValue("SortDirection", out Func<ScriptValue, ValueTask>? writeDirection))
            {
                await writeDirection(BuiltinEnumerations.Find("SortDirection")!.Member(direction));
            }
        };
        IReadOnlyList<NodeBehavior> Columns()
            => [.. assembly.Nodes.Where(child => child.Kind == SceneWidgetKind.TableColumn).Select(child => frame.Window.FindBehavior(child)).OfType<NodeBehavior>()];

        RepeatSegment rows = new(graph, frame.Window, frame.Lifetime, frame.Scope, "\u0002row", "\u0002index", entry => structures.DefaultKey(entry.Item) ?? new IntegerValue(entry.Index), item =>
        {
            SceneNode row = new(item.Key, SceneWidgetKind.TableRow);
            item.Lifetime.Track(row);
            BuildFrame itemFrame = frame with { Scope = item.Scope, Lifetime = item.Lifetime, Repeated = true, RepeatKey = item.KeyValue, Path = $"{frame.Path}/{item.Key}" };
            BindRow(row, item, selected, itemFrame);
            IReadOnlyList<NodeBehavior> columns = Columns();
            for (int index = 0; index < columns.Count; index++)
            {
                BuildCell(row, columns[index], index, item, itemFrame);
            }

            return new StaticSegment([row]);
        });
        assembly.Add(rows);
        void ShowRows()
            => rows.Reconcile([.. all.Skip(behavior.Realized.First).Take(behavior.Realized.Count)]);

        behavior.Realize = range =>
        {
            behavior.Realized = range;
            ShowRows();
        };
        if (itemsItem is not null)
        {
            CreateStructuralBinding(
                "Items",
                () => ListValue.Of([Evaluate(itemsItem.Expression, frame.Scope, null, "Items"), sortColumn.Value, sortDirection.Value]),
                bundle =>
                {
                    ListValue parts = (ListValue)bundle;
                    IReadOnlyList<RepeatEntry> sorted = SortRows(Entries(parts[0]), parts[1], parts[2].ToText() == "Descending", Columns());
                    all = [.. sorted.Select((entry, position) => entry with { Position = position })];
                    ShowRows();
                    behavior.Values["Items"] = parts[0];
                    int count = all.Count;
                    frame.Window.Updates.Post(() => node.Properties.Set("ItemCount", count));
                },
                frame);
        }
    }

    private void BuildCell(SceneNode row, NodeBehavior column, int index, RepeatItem item, BuildFrame itemFrame)
    {
        SceneNode cell = new($"c{index}", SceneWidgetKind.TableCell);
        itemFrame.Lifetime.Track(cell);
        row.AddChild(cell);
        if (column.Template is TemplateSyntax template)
        {
            IScriptScope scope = item.Scope.CreateChild();
            Alias(scope, template.Parameters.ElementAtOrDefault(0)?.Name, item.ItemCell);
            Alias(scope, template.Parameters.ElementAtOrDefault(1)?.Name, item.IndexCell);
            BuildFrame cellFrame = (column.Frame ?? itemFrame) with { Scope = scope, Lifetime = item.Lifetime, Repeated = true, RepeatKey = item.KeyValue, Window = itemFrame.Window, Path = $"{itemFrame.Path}/{cell.Key}" };
            BuildTemplate(cell, template, cellFrame);
            return;
        }

        FunctionValue? function = column.Values.GetValueOrDefault("Value") as FunctionValue;
        BindBundle(
            "cell",
            () =>
            {
                ScriptValue current = item.ItemCell.Value;
                ScriptValue shown = function is null ? current : function.Callable.Invoke(CallArguments.Of(current)).CompleteSynchronously();
                return new TextValue(shown.ToText());
            },
            itemFrame,
            text => () => cell.Text = ((TextValue)text).Text);
    }

    private void BuildTemplate(SceneNode owner, TemplateSyntax template, BuildFrame frame)
    {
        ChildAssembly content = new(frame.Window, owner);
        foreach (SceneStyle style in Sync(Declare(template.Block.Items, frame)))
        {
            owner.LocalStyles.Add(style);
        }

        SyncVoid(AddChildren(content, template.Block.Items, frame, string.Empty));
        content.Commit();
    }

    private void Alias(IScriptScope scope, string? name, IStateCell cell)
    {
        if (name is null)
        {
            return;
        }

        Variable variable = new(name, VariableKind.Let);
        variable.Attach(cell);
        scope.Add(variable);
    }

    private IReadOnlyList<RepeatEntry> SortRows(IReadOnlyList<RepeatEntry> entries, ScriptValue column, bool descending, IReadOnlyList<NodeBehavior> columns)
    {
        if (column is not IntegerValue index || index.Value < 0 || index.Value >= columns.Count)
        {
            return entries;
        }

        NodeBehavior target = columns[(int)index.Value];
        FunctionValue? function = (target.Values.GetValueOrDefault("SortKey") ?? target.Values.GetValueOrDefault("Value")) as FunctionValue;
        if (function is null)
        {
            return entries;
        }

        List<(RepeatEntry Entry, ScriptValue Key)> keyed = [.. entries.Select(entry => (entry, function.Callable.Invoke(CallArguments.Of(entry.Item)).CompleteSynchronously()))];
        Comparison<ScriptValue> compare = CompareKeys;
        IOrderedEnumerable<(RepeatEntry Entry, ScriptValue Key)> sorted = descending
            ? keyed.OrderByDescending(pair => pair.Key, Comparer<ScriptValue>.Create(compare))
            : keyed.OrderBy(pair => pair.Key, Comparer<ScriptValue>.Create(compare));
        return [.. sorted.Select(pair => pair.Entry)];
    }

    private int CompareKeys(ScriptValue left, ScriptValue right)
    {
        int Rank(ScriptValue value)
            => value switch
            {
                IntegerValue or NumberValue => 0,
                NullValue => 2,
                _ => 1,
            };

        int byRank = Rank(left).CompareTo(Rank(right));
        if (byRank != 0)
        {
            return byRank;
        }

        return Rank(left) switch
        {
            0 => Number(left).CompareTo(Number(right)),
            1 => string.Compare(left.ToText(), right.ToText(), StringComparison.OrdinalIgnoreCase),
            _ => 0,
        };
    }
}
