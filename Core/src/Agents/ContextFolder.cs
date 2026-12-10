namespace Markwardt.AutoSystem;

/// <summary>The context folder: the agent's notes about this computer, its user and the user's rules, and the standing instructions that point every agent to it.</summary>
public interface IContextFolder
{
    /// <summary>Gets the folder.</summary>
    string Directory { get; }

    /// <summary>Gets the standing instructions every agent gets: how the machine is operated and where the notes are.</summary>
    string Instructions { get; }

    /// <summary>Creates the folder with its starting notes and writes the global instruction file of the chosen agent, leaving what already exists untouched.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    Task Prepare(CancellationToken cancellation = default);
}

/// <inheritdoc />
public sealed class ContextFolder(AutoSystemPaths paths, IAgentProviders providers, IAgentStore agents) : IContextFolder
{
    private readonly string beginMarker = "<!-- auto-system:begin -->";
    private readonly string endMarker = "<!-- auto-system:end -->";

    private IReadOnlyDictionary<string, string> Seeds { get; } = new Dictionary<string, string>
    {
        ["README.md"] = """
            # Context

            Notes about this computer and its user. Read this file before large work. Keep the folder organized: one topic per file, add files or subfolders when a topic grows, and list every file here with one line about what it holds.

            - `rules.md`: the rules the user set for you. Follow them in all work.
            - `preferences.md`: what the user likes (themes, programs, habits).
            - `system.md`: the hardware, the operating system setup and what was changed on it.
            - `applications.md`: the programs and files on the computer and how to open them.
            - `requests.md`: common requests and the quickest way to handle each.

            Update the notes whenever you install or remove something, change a setting, or learn something about the user. Remove what is no longer true.
            """,
        ["rules.md"] = "# User rules\n\nThe rules the user gave. When the user asks to add, remove, change or list rules, this is the file they mean. One rule per line, newest last.\n\n",
        ["preferences.md"] = "# Preferences\n\nWhat the user likes.\n\n- Dark mode and dark colors everywhere.\n",
        ["system.md"] = "# This computer\n\nHardware, drivers, network, displays, and what was changed during and after setup.\n\n",
        ["applications.md"] = "# Applications and files\n\nThe programs installed (and how to start them) and the places where the user keeps files.\n\n",
        ["requests.md"] = "# Common requests\n\nRequests the user makes often and how to handle each quickly, as short recipes.\n\n",
    };

    /// <inheritdoc />
    public string Directory => paths.ContextDirectory;

    /// <inheritdoc />
    public string Instructions
        => $"""
            How this computer is operated
            - Context folder: {Directory}. It describes this computer, what is installed on it, the user's preferences and rules, and quick ways to handle common requests; README.md in it is the index. For a quick request do not read it. Before large work read README.md and the files it points to, and keep it current: when you install or change something, or learn something about the user, write it into the right file, and reorganize it when it gets messy.
            - User rules: follow every rule in {Directory}/rules.md and the preferences in {Directory}/preferences.md in all your work. A message from the shell comes with a note that holds them; without such a note, read the two files first. When the user asks to add, remove, change or list rules, they mean rules.md: edit that file.
            - Always prefer dark mode and dark colors for every UI and application you install, configure or write (GTK and libadwaita dark, dark themes, dark web content). Never switch anything to a light theme unless the user asks.
            - Graphical programs run as the apps user through launch_app, never directly from your shell. The shell, the compositor and the screen are managed by Auto System; do not replace them.
            - Change graphics drivers only through /usr/libexec/auto-system/graphics-guard.
            - Do not send status updates while you work. Reply only when you have finished the request, or when you must alert the user to something extremely important. Keep that reply short.
            - Whenever a request is a one-off action (changing a setting such as the resolution or volume, opening an application or a folder, a quick lookup, one change) and nothing more is expected from the user, call complete_session as soon as the action is done, then give your short reply. Leave a session open only when the user is likely to continue it.
            - To show a folder, open it in the file manager: launch_app with the command thunar and the folder as its argument.
            """;

    /// <inheritdoc />
    public async Task Prepare(CancellationToken cancellation = default)
    {
        System.IO.Directory.CreateDirectory(Directory);
        foreach ((string name, string content) in Seeds)
        {
            string path = Path.Combine(Directory, name);
            if (!File.Exists(path))
            {
                await File.WriteAllTextAsync(path, content.ReplaceLineEndings("\n"), cancellation);
            }
        }

        foreach (string file in (await agents.List(cancellation)).Select(agent => providers.Find(agent.ProviderId)?.GlobalInstructionsFile).OfType<string>().Distinct())
        {
            await WriteGlobal(file, cancellation);
        }
    }

    private async Task WriteGlobal(string path, CancellationToken cancellation)
    {
        string block = $"{beginMarker}\n# Auto System\n\n{Instructions}\n{endMarker}\n";
        string existing = File.Exists(path) ? await File.ReadAllTextAsync(path, cancellation) : string.Empty;
        int start = existing.IndexOf(beginMarker, StringComparison.Ordinal);
        int end = existing.IndexOf(endMarker, StringComparison.Ordinal);
        string updated = start >= 0 && end > start
            ? existing[..start] + block + existing[(end + endMarker.Length)..].TrimStart('\n')
            : existing.Length == 0 ? block : existing.TrimEnd('\n') + "\n\n" + block;
        if (updated != existing)
        {
            System.IO.Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllTextAsync(path, updated, cancellation);
        }
    }
}
