namespace Markwardt.ControlScript;

internal sealed partial class ModuleChecker
{
    private readonly Dictionary<NodeElementSyntax, Symbol> componentUses = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    /// Records the components that every instance of a component creates: those written outside <c>if</c>, <c>for</c>,
    /// <c>match</c> and templates, at the top of its body or inside widgets. What is written inside another component's
    /// usage is left out, because that component decides whether its slot is shown.
    /// </summary>
    /// <param name="component">The component.</param>
    /// <param name="symbol">Its symbol.</param>
    private void RecordAlwaysContained(ComponentSyntax component, Symbol symbol)
    {
        symbol.AlwaysContains.Clear();
        Stack<NodeItemSyntax> pending = new(component.Items.Reverse());
        while (pending.TryPop(out NodeItemSyntax? item))
        {
            if (item is not NodeElementSyntax element)
            {
                continue;
            }

            if (componentUses.TryGetValue(element, out Symbol? used))
            {
                symbol.AlwaysContains.Add((used, TextSpan(element.Span.Start.Offset, element.Name.Length)));
            }
            else if (widgets.Find(element.Name) is not null)
            {
                foreach (NodeItemSyntax child in element.Items.Reverse())
                {
                    pending.Push(child);
                }
            }
        }
    }

    private void CheckEndlessComponents()
    {
        foreach (Symbol component in module.TopLevel.Values.Where(symbol => symbol.Kind == SymbolKind.Component && symbol.Module == module.Path))
        {
            if (FindWayBack(component) is not { } cycle)
            {
                continue;
            }

            // Every component of a cycle finds it, so only the first of them reports it.
            if (cycle.Any(other => string.CompareOrdinal(other.Module, component.Module) < 0 || (other.Module == component.Module && other.NameSpan.Start.Offset < component.NameSpan.Start.Offset)))
            {
                continue;
            }

            Symbol next = cycle.Count > 1 ? cycle[1] : component;
            string route = string.Join(" -> ", cycle.Append(component).Select(symbol => symbol.Name));
            Error(codes.EndlessComponent, $"'{component.Name}' always contains itself ({route}), so it can never finish building", component.AlwaysContains.First(edge => ReferenceEquals(edge.Component, next)).Span, "end the recursion with an 'if', a 'for' over data or a 'match'");
        }
    }

    private List<Symbol>? FindWayBack(Symbol start)
    {
        Dictionary<Symbol, Symbol> cameFrom = new(ReferenceEqualityComparer.Instance);
        Queue<Symbol> pending = new([start]);
        while (pending.TryDequeue(out Symbol? current))
        {
            foreach (Symbol next in current.AlwaysContains.Select(edge => edge.Component))
            {
                if (ReferenceEquals(next, start))
                {
                    List<Symbol> cycle = [current];
                    while (!ReferenceEquals(cycle[^1], start))
                    {
                        cycle.Add(cameFrom[cycle[^1]]);
                    }

                    cycle.Reverse();
                    return cycle;
                }

                if (cameFrom.TryAdd(next, current))
                {
                    pending.Enqueue(next);
                }
            }
        }

        return null;
    }
}
