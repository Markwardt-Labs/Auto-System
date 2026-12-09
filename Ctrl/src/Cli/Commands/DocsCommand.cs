namespace Markwardt.ControlScript;

/// <summary>
/// <c>ctrl docs</c>: documentation generated from the built-in registry, the guide, and the signatures of a file's own entities.
/// </summary>
/// <param name="services">The CLI services.</param>
internal sealed class DocsCommand(ICliServices services) : ICommand
{
    /// <inheritdoc />
    public CommandSpec Spec { get; } = new()
    {
        Name = "docs",
        Usage = "docs [topic] [--guide] [--names] [--search <text>] [--json]",
        Summary = "Prints documentation for built-ins, the guide, or the entities of a file",
        MaximumPositionals = 1,
        Flags =
        [
            new() { Name = "guide", Description = "print the one-page guide to writing scripts" },
            new() { Name = "names", Description = "list the protected built-in names" },
            new() { Name = "search", TakesValue = true, Description = "find entries by name or description" },
        ],
    };

    /// <inheritdoc />
    public async ValueTask<int> Run(CommandInvocation invocation, CancellationToken cancellation = default)
    {
        if (invocation.Arguments.Has("guide"))
        {
            return await Guide(invocation, cancellation);
        }

        if (invocation.Arguments.Has("names"))
        {
            IReadOnlyList<string> names = services.Docs.Names();
            if (invocation.Format == OutputFormat.Json)
            {
                services.Json.Indented(invocation.Output, new JsonObject { ["names"] = new JsonArray([.. names.Select(name => (JsonNode?)JsonValue.Create(name))]) });
            }
            else
            {
                invocation.Output.WriteLine(string.Join(invocation.Format == OutputFormat.Compact ? '\n' : ' ', names));
            }

            return (int)ExitCode.Success;
        }

        if (invocation.Arguments.Value("search") is { } search)
        {
            IReadOnlyList<DocsEntry> found = services.Docs.Search(search);
            Print(invocation, found);
            return found.Count > 0 ? (int)ExitCode.Success : (int)ExitCode.Failure;
        }

        if (invocation.Arguments.Positionals.Count == 0)
        {
            Print(invocation, services.Docs.Overview());
            return (int)ExitCode.Success;
        }

        string topic = invocation.Arguments.Positionals[0];
        string file = invocation.Resolve(topic);
        if (topic.EndsWith(".ctrl", StringComparison.Ordinal) && File.Exists(file))
        {
            OutlineResult outline = await services.Tooling.Outliner.Outline(file, null, cancellation);
            invocation.Output.WriteLine(services.Tooling.Queries.Render(outline, invocation.Format));
            return outline.Diagnostics.Count == 0 ? (int)ExitCode.Success : (int)ExitCode.Failure;
        }

        IReadOnlyList<DocsEntry> entries = services.Docs.Topic(topic);
        if (entries.Count == 0)
        {
            IReadOnlyList<string> suggestions = services.Docs.Suggest(topic);
            invocation.Error.WriteLine($"no documentation for '{topic}'" + (suggestions.Count > 0 ? $"; did you mean {string.Join(" or ", suggestions.Select(name => $"'{name}'"))}?" : string.Empty));
            return (int)ExitCode.Failure;
        }

        Print(invocation, entries);
        return (int)ExitCode.Success;
    }

    private async ValueTask<int> Guide(CommandInvocation invocation, CancellationToken cancellation = default)
    {
        string? guide = await services.Guide.Read(cancellation);
        if (guide is null)
        {
            invocation.Error.WriteLine("the guide is not available in this build");
            return (int)ExitCode.Failure;
        }

        if (invocation.Format == OutputFormat.Json)
        {
            services.Json.Indented(invocation.Output, new JsonObject { ["guide"] = guide });
        }
        else
        {
            invocation.Output.Write(guide.EndsWith('\n') ? guide : guide + "\n");
        }

        return (int)ExitCode.Success;
    }

    private void Print(CommandInvocation invocation, IReadOnlyList<DocsEntry> entries)
    {
        if (invocation.Format == OutputFormat.Json)
        {
            JsonArray array = new([.. entries.Select(entry => (JsonNode?)new JsonObject { ["kind"] = entry.Kind, ["owner"] = entry.Owner, ["name"] = entry.Name, ["signature"] = entry.Signature, ["summary"] = entry.Summary })]);
            services.Json.Indented(invocation.Output, new JsonObject { ["entries"] = array });
            return;
        }

        if (entries.Count == 0)
        {
            invocation.Output.WriteLine("no matches");
            return;
        }

        if (invocation.Format == OutputFormat.Compact)
        {
            invocation.Output.WriteLine(string.Join('\n', entries.Select(entry => entry.Summary.Length == 0 ? entry.Signature : $"{entry.Signature}: {entry.Summary}")));
            return;
        }

        string? previous = null;
        foreach (DocsEntry entry in entries)
        {
            string heading = entry.Owner.Length > 0 ? entry.Owner : entry.Kind;
            if (heading != previous)
            {
                invocation.Output.WriteLine(heading);
                previous = heading;
            }

            invocation.Output.WriteLine($"  {entry.Signature}" + (entry.Summary.Length > 0 ? $"  {entry.Summary}" : string.Empty));
        }
    }
}
