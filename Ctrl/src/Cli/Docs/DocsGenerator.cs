namespace Markwardt.ControlScript;

/// <summary>
/// Generates documentation from the built-in registry and the widget catalog, so it lists exactly what the analyzer accepts.
/// </summary>
internal interface IDocsGenerator
{
    /// <summary>
    /// Lists the namespaces, enumerations, records and widgets as one entry each.
    /// </summary>
    /// <returns>The overview entries.</returns>
    IReadOnlyList<DocsEntry> Overview();

    /// <summary>
    /// Describes one namespace, type, enumeration, record or widget.
    /// </summary>
    /// <param name="topic">The name to look up, case-insensitive.</param>
    /// <returns>The entries, empty when the topic is unknown.</returns>
    IReadOnlyList<DocsEntry> Topic(string topic);

    /// <summary>
    /// Finds entries whose name or description contains a text.
    /// </summary>
    /// <param name="text">The text, case-insensitive.</param>
    /// <returns>The matching entries.</returns>
    IReadOnlyList<DocsEntry> Search(string text);

    /// <summary>
    /// Lists the protected built-in names.
    /// </summary>
    /// <returns>The names, sorted.</returns>
    IReadOnlyList<string> Names();

    /// <summary>
    /// Suggests topic names close to a misspelled one.
    /// </summary>
    /// <param name="topic">The unknown topic.</param>
    /// <returns>Up to five names.</returns>
    IReadOnlyList<string> Suggest(string topic);
}

/// <inheritdoc />
internal sealed class DocsGenerator(IBuiltinRegistry registry, IWidgetCatalog widgets) : IDocsGenerator
{
    private readonly IReadOnlyList<DocsEntry> windowMembers =
    [
        .. new (string Signature, string Summary)[]
        {
            ("Close(result = null)", "Closes the window with a result, which Wait and Ask return. A window closed any other way gives null."),
            ("Wait()", "Suspends until the window has closed and returns the result it was closed with, at once if it already has."),
            ("Focus()", "Asks the desktop to raise and focus the window."),
            ("Minimize()", "Minimizes the window."),
            ("Maximize()", "Maximizes the window."),
            ("Restore()", "Restores a minimized or maximized window."),
            ("Title", "The title of the window."),
            ("Width", "The width of the window."),
            ("Height", "The height of the window."),
            ("IsOpen", "Whether the window is open."),
            ("IsMaximized", "Whether the window is maximized."),
            ("IsMinimized", "Whether the window is minimized."),
        }.Select(member => new DocsEntry { Kind = member.Signature.EndsWith(')') ? "method" : "property", Owner = "Window", Name = member.Signature.Split('(')[0], Signature = "Window." + member.Signature, Summary = member.Summary }),
        new() { Kind = "method", Owner = "Window", Name = "Open", Signature = "WindowName.Open(...arguments)", Summary = "Called on a window entity: opens a window with the arguments of its parameters and returns its Window handle." },
        new() { Kind = "method", Owner = "Window", Name = "Ask", Signature = "WindowName.Ask(...arguments)", Summary = "Called on a hidden window entity: opens a new window, suspends until it closes and returns the result it was closed with." },
    ];

    /// <inheritdoc />
    public IReadOnlyList<DocsEntry> Overview()
    {
        List<DocsEntry> entries = [];
        Dictionary<string, string> summaries = new(StringComparer.Ordinal);
        foreach (string owner in registry.Namespaces)
        {
            int functions = registry.Functions.Count(function => !function.IsMethod && function.Owner == owner);
            int properties = registry.Properties.Count(property => property.IsStatic && property.Owner == owner);
            summaries[owner] = $"{functions} functions, {properties} properties";
        }

        entries.AddRange(summaries.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => new DocsEntry { Kind = "namespace", Owner = string.Empty, Name = pair.Key, Signature = pair.Key, Summary = pair.Value }));
        foreach (string type in registry.Functions.Where(function => function.IsMethod).Select(function => function.Owner).Concat(registry.Properties.Where(property => !property.IsStatic).Select(property => property.Owner)).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal))
        {
            int methods = registry.Functions.Count(function => function.IsMethod && function.Owner == type);
            int properties = registry.Properties.Count(property => !property.IsStatic && property.Owner == type);
            entries.Add(new() { Kind = "type", Owner = string.Empty, Name = type, Signature = type, Summary = $"{methods} methods, {properties} properties" });
        }

        if (!entries.Exists(entry => entry.Name == "Window"))
        {
            entries.Add(new() { Kind = "type", Owner = string.Empty, Name = "Window", Signature = "Window", Summary = "the handle of a window" });
        }

        entries.AddRange(registry.Enumerations.OrderBy(enumeration => enumeration.Name, StringComparer.Ordinal).Select(Enumeration));
        entries.AddRange(registry.Records.OrderBy(record => record.Name, StringComparer.Ordinal).Select(Record));
        entries.AddRange(widgets.Names.Order(StringComparer.Ordinal).Select(name => new DocsEntry { Kind = "widget", Owner = string.Empty, Name = name, Signature = WidgetSignature(name), Summary = "widget" }));
        return entries;
    }

    /// <inheritdoc />
    public IReadOnlyList<DocsEntry> Topic(string topic)
    {
        StringComparison comparison = StringComparison.OrdinalIgnoreCase;
        List<DocsEntry> entries = [];
        entries.AddRange(registry.Functions.Where(function => function.Owner.Equals(topic, comparison)).OrderBy(function => function.IsMethod).ThenBy(function => function.Name, StringComparer.Ordinal).Select(Function));
        entries.AddRange(registry.Properties.Where(property => property.Owner.Equals(topic, comparison)).OrderBy(property => property.Name, StringComparer.Ordinal).Select(Property));
        entries.AddRange(registry.Functions.Where(function => function.Owner.Length == 0 && function.Name.Equals(topic, comparison)).Select(Function));
        entries.AddRange(registry.Enumerations.Where(enumeration => enumeration.Name.Equals(topic, comparison)).Select(Enumeration));
        entries.AddRange(registry.Records.Where(record => record.Name.Equals(topic, comparison)).Select(Record));
        if (topic.Equals("Window", comparison))
        {
            entries.AddRange(windowMembers);
        }

        string? widget = widgets.Names.FirstOrDefault(name => name.Equals(topic, comparison));
        if (widget is not null)
        {
            WidgetInfo? info = widgets.Find(widget);
            entries.Add(new() { Kind = "widget", Owner = string.Empty, Name = widget, Signature = WidgetSignature(widget), Summary = "widget" });
            entries.AddRange(widgets.PropertyNames(info).Select(property => new DocsEntry { Kind = "widget-property", Owner = widget, Name = property, Signature = $"{widget}.{property}: {widgets.PropertyType(info, property) ?? "Any"}" }));
            entries.AddRange(widgets.EventNames(info).Select(name => new DocsEntry { Kind = "widget-event", Owner = widget, Name = name, Signature = $"{widget}.on {name}", Summary = info?.DefaultEvent == name ? "the default event, attached to the node line" : string.Empty }));
        }

        if (entries.Count == 0)
        {
            entries.AddRange(Overview().Where(entry => entry.Kind is "namespace" or "type" && entry.Name.Equals(topic, comparison)));
        }

        return entries;
    }

    /// <inheritdoc />
    public IReadOnlyList<DocsEntry> Search(string text)
    {
        bool Matches(string value)
            => value.Contains(text, StringComparison.OrdinalIgnoreCase);

        List<DocsEntry> entries = [];
        entries.AddRange(registry.Functions.Where(function => Matches(function.QualifiedName) || Matches(function.Summary)).OrderBy(function => function.QualifiedName, StringComparer.Ordinal).Select(Function));
        entries.AddRange(registry.Properties.Where(property => Matches(property.QualifiedName) || Matches(property.Summary)).OrderBy(property => property.QualifiedName, StringComparer.Ordinal).Select(Property));
        entries.AddRange(windowMembers.Where(member => Matches(member.Signature) || Matches(member.Summary)));
        entries.AddRange(registry.Enumerations.Where(enumeration => Matches(enumeration.Name) || enumeration.Members.Any(member => Matches(member.Name))).Select(Enumeration));
        entries.AddRange(registry.Records.Where(record => Matches(record.Name) || record.Fields.Any(field => Matches(field.Name))).Select(Record));
        entries.AddRange(widgets.Names.Where(Matches).Order(StringComparer.Ordinal).Select(name => new DocsEntry { Kind = "widget", Owner = string.Empty, Name = name, Signature = WidgetSignature(name), Summary = "widget" }));
        return entries;
    }

    /// <inheritdoc />
    public IReadOnlyList<string> Names()
        => [.. registry.ProtectedNames.Concat(widgets.Names).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];

    /// <inheritdoc />
    public IReadOnlyList<string> Suggest(string topic)
        => [.. Names().Select(name => (Name: name, Distance: Distance(name.ToLowerInvariant(), topic.ToLowerInvariant()))).Where(pair => pair.Distance <= Math.Max(2, topic.Length / 3)).OrderBy(pair => pair.Distance).ThenBy(pair => pair.Name, StringComparer.Ordinal).Take(5).Select(pair => pair.Name)];

    private DocsEntry Function(BuiltinFunction function)
        => new() { Kind = function.IsMethod ? "method" : "function", Owner = function.Owner, Name = function.Name, Signature = function.Signature, Summary = function.Summary };

    private DocsEntry Property(BuiltinProperty property)
        => new() { Kind = "property", Owner = property.Owner, Name = property.Name, Signature = property.QualifiedName, Summary = property.Summary };

    private DocsEntry Enumeration(EnumerationType enumeration)
        => new() { Kind = "enumeration", Owner = string.Empty, Name = enumeration.Name, Signature = $"{enumeration.Name}: {string.Join(", ", enumeration.Members.Select(member => member.Name))}" };

    private DocsEntry Record(RecordType record)
        => new() { Kind = "record", Owner = string.Empty, Name = record.Name, Signature = $"{record.Name}({string.Join(", ", record.Fields.Select(field => field.Name))})" };

    private string WidgetSignature(string name)
        => widgets.Find(name) is { Primary: { } primary } ? $"{name} {primary}" : name;

    private int Distance(string left, string right)
    {
        int[] previous = [.. Enumerable.Range(0, right.Length + 1)];
        for (int row = 1; row <= left.Length; row++)
        {
            int[] current = new int[right.Length + 1];
            current[0] = row;
            for (int column = 1; column <= right.Length; column++)
            {
                current[column] = Math.Min(Math.Min(current[column - 1] + 1, previous[column] + 1), previous[column - 1] + (left[row - 1] == right[column - 1] ? 0 : 1));
            }

            previous = current;
        }

        return previous[right.Length];
    }
}
