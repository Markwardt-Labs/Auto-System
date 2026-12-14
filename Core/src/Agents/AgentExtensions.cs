namespace Markwardt.AutoSystem;

/// <summary>What the agent and the user added to every session without building the program again: more instructions and tools that run programs. A file that cannot be read is left out, so a broken one never stops a session.</summary>
public interface IAgentExtensions
{
    /// <summary>Gets the added instructions, or an empty text.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    Task<string> Instructions(CancellationToken cancellation = default);

    /// <summary>Gets the added tools.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    Task<IReadOnlyList<PromptTool>> Tools(CancellationToken cancellation = default);

    /// <summary>Gets a text that is different after any change of the added instructions or tools.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    Task<string> Stamp(CancellationToken cancellation = default);
}

/// <inheritdoc />
public sealed partial class AgentExtensions(AutoSystemPaths paths, IProcessRunner runner) : IAgentExtensions
{
    private readonly int instructionsLimit = 20000;

    /// <inheritdoc />
    public async Task<string> Instructions(CancellationToken cancellation = default)
    {
        try
        {
            string path = Path.Combine(paths.ExtensionDirectory, "instructions.md");
            if (!File.Exists(path))
            {
                return string.Empty;
            }

            string text = (await File.ReadAllTextAsync(path, cancellation)).Trim();
            return text.Length > instructionsLimit ? text[..instructionsLimit] : text;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return string.Empty;
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<PromptTool>> Tools(CancellationToken cancellation = default)
    {
        string directory = Path.Combine(paths.ExtensionDirectory, "tools");
        List<PromptTool> tools = [];
        if (!Directory.Exists(directory))
        {
            return tools;
        }

        foreach (string file in Directory.GetFiles(directory, "*.json").Order(StringComparer.Ordinal))
        {
            if (await Load(file, cancellation) is PromptTool tool && tools.All(known => known.Name != tool.Name))
            {
                tools.Add(tool);
            }
        }

        return tools;
    }

    /// <inheritdoc />
    public async Task<string> Stamp(CancellationToken cancellation = default)
    {
        StringBuilder stamp = new(await Instructions(cancellation));
        string directory = Path.Combine(paths.ExtensionDirectory, "tools");
        foreach (string file in Directory.Exists(directory) ? Directory.GetFiles(directory, "*.json").Order(StringComparer.Ordinal) : Enumerable.Empty<string>())
        {
            try
            {
                stamp.Append('\0').Append(file).Append('\0').Append(await File.ReadAllTextAsync(file, cancellation));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                stamp.Append('\0').Append(file);
            }
        }

        return stamp.ToString();
    }

    [GeneratedRegex("^custom_[A-Za-z0-9_-]{1,57}$")]
    private partial Regex Name { get; }

    private async Task<PromptTool?> Load(string file, CancellationToken cancellation = default)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(await File.ReadAllTextAsync(file, cancellation));
            JsonElement root = document.RootElement;
            string name = "custom_" + Path.GetFileNameWithoutExtension(file);
            string description = root.GetProperty("description").GetString() ?? "";
            string[] command = [.. root.GetProperty("command").EnumerateArray().Select(part => part.GetString() ?? "")];
            if (!Name.IsMatch(name) || command.Length == 0 || description.Length == 0)
            {
                return null;
            }

            JsonElement schema = root.TryGetProperty("input", out JsonElement input) && input.ValueKind == JsonValueKind.Object
                ? input.Clone()
                : JsonDocument.Parse("""{"type":"object","properties":{}}""").RootElement.Clone();
            return PromptTool.Create<Dictionary<string, JsonElement>, string>(name, description, (arguments, token) => Run(command, arguments, token)) with { InputSchema = schema };
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return null;
        }
    }

    private async Task<string> Run(string[] command, Dictionary<string, JsonElement> arguments, CancellationToken cancellation)
    {
        ProcessResult result = await runner.Run(command[0], command[1..], new ProcessOptions { Input = JsonSerializer.Serialize(arguments) }, cancellation);
        return result.ExitCode == 0 ? result.Output : $"Exit code {result.ExitCode}\n{result.Output}{result.Error}";
    }
}
