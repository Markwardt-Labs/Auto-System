namespace Markwardt.AutoSystem;

/// <summary>The ordered list of instructions the agent works through on first run.</summary>
public interface ISetupInstructions
{
    /// <summary>Loads the instructions in order.</summary>
    /// <param name="cancellation">Cancels the load.</param>
    Task<IReadOnlyList<SetupInstruction>> Load(CancellationToken cancellation = default);
}

/// <inheritdoc />
public sealed class SetupInstructions(AutoSystemPaths paths) : ISetupInstructions
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<SetupInstruction>> Load(CancellationToken cancellation = default)
    {
        if (!Directory.Exists(paths.SetupDirectory))
        {
            return [];
        }

        List<SetupInstruction> result = [];
        foreach (string file in Directory.EnumerateFiles(paths.SetupDirectory).Where(f => f.EndsWith(".md", StringComparison.Ordinal) || f.EndsWith(".sh", StringComparison.Ordinal)).OrderBy(f => f, StringComparer.Ordinal))
        {
            string body = await File.ReadAllTextAsync(file, cancellation);
            string id = Path.GetFileNameWithoutExtension(file);
            bool script = file.EndsWith(".sh", StringComparison.Ordinal);
            string title = body.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.StartsWith("# ", StringComparison.Ordinal) && !l.StartsWith("#!", StringComparison.Ordinal) && !l.StartsWith("# Estimate:", StringComparison.Ordinal))?[2..] ?? id;
            Match estimate = Regex.Match(body, @"^\s*(?:#\s*|<!--\s*)?Estimate:\s*(\d+)", RegexOptions.Multiline);
            double seconds = estimate.Success ? double.Parse(estimate.Groups[1].Value, CultureInfo.InvariantCulture) : 60;
            result.Add(new SetupInstruction(id, title, script ? body : Regex.Replace(body, @"^Estimate:\s*\d+\s*\r?\n\r?\n?", string.Empty, RegexOptions.Multiline), seconds, script ? file : null));
        }

        return result;
    }
}
