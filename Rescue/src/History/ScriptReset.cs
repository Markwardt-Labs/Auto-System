namespace Markwardt.AutoSystem.Rescue;

/// <summary>Puts the scripts the system shipped with back, and leaves the user's own scripts alone.</summary>
internal interface IScriptReset
{
    /// <summary>Lists the scripts that differ from what was shipped.</summary>
    IReadOnlyList<ScriptDifference> Differences();

    /// <summary>Restores every shipped script that was edited or removed, and the ownership of the scripts folder. The caller saves the versions that are about to be replaced.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>The scripts that were restored.</returns>
    /// <exception cref="InvalidOperationException">There is no copy of the shipped scripts.</exception>
    Task<IReadOnlyList<string>> Reset(CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class ScriptReset(RescuePaths paths, IScriptTree tree, IProcessRunner runner, string owner) : IScriptReset
{
    /// <inheritdoc />
    public IReadOnlyList<ScriptDifference> Differences()
    {
        HashSet<string> shipped = [.. tree.Files(paths.Factory)];
        HashSet<string> present = [.. tree.Files(paths.Scripts)];
        return
        [
            .. shipped.Where(script => !present.Contains(script)).Select(script => new ScriptDifference(script, ScriptChange.Removed))
                .Concat(shipped.Where(script => present.Contains(script) && !Same(script)).Select(script => new ScriptDifference(script, ScriptChange.Changed)))
                .Concat(present.Where(script => !shipped.Contains(script) && script.EndsWith(".ctrl", StringComparison.Ordinal)).Select(script => new ScriptDifference(script, ScriptChange.Added)))
                .OrderBy(difference => difference.Script, StringComparer.Ordinal),
        ];
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> Reset(CancellationToken cancellation = default)
    {
        IReadOnlyList<string> shipped = tree.Files(paths.Factory);
        if (shipped.Count == 0)
        {
            throw new InvalidOperationException($"There is no copy of the shipped scripts in {paths.Factory}.");
        }

        await Repair(cancellation);
        List<string> restored = [];
        foreach (string script in shipped)
        {
            if (await Restore(script, cancellation))
            {
                restored.Add(script);
            }
        }

        return restored;
    }

    private bool Same(string script)
    {
        try
        {
            FileInfo target = new(Path.Combine(paths.Scripts, script));
            return target.LinkTarget is null && File.ReadAllBytes(Path.Combine(paths.Factory, script)).AsSpan().SequenceEqual(File.ReadAllBytes(target.FullName));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    // A script changed with sudo can end up owned by root or writable by everyone, which stops the agent editing it or lets other accounts change the shell.
    private async Task Repair(CancellationToken cancellation = default)
    {
        await runner.Run("sudo", ["-n", "install", "-d", "-o", owner, "-m", "755", paths.Scripts], null, cancellation);
        await runner.Run("sudo", ["-n", "chown", "-R", "-h", owner + ":", paths.Scripts], null, cancellation);
        await runner.Run("sudo", ["-n", "chmod", "-R", "u+rwX,go-w", paths.Scripts], null, cancellation);
    }

    private async Task<bool> Restore(string script, CancellationToken cancellation = default)
    {
        string source = Path.Combine(paths.Factory, script);
        string target = Path.Combine(paths.Scripts, script);
        UnixFileMode mode = (File.GetUnixFileMode(source) | UnixFileMode.UserRead | UnixFileMode.UserWrite) & ~(UnixFileMode.GroupWrite | UnixFileMode.OtherWrite);
        MakeFolders(Path.GetDirectoryName(script)!);
        if (Same(script))
        {
            if (File.GetUnixFileMode(target) != mode)
            {
                File.SetUnixFileMode(target, mode);
            }

            return false;
        }

        if (Directory.Exists(target))
        {
            Directory.Move(target, target + ".was-a-folder");
        }

        string temporary = Path.Combine(Path.GetDirectoryName(target)!, ".restoring");
        File.Delete(temporary);
        await File.WriteAllBytesAsync(temporary, await File.ReadAllBytesAsync(source, cancellation), cancellation);
        File.SetUnixFileMode(temporary, mode);
        File.Move(temporary, target, overwrite: true);
        return true;
    }

    // A link in place of a folder would send the restored scripts somewhere else.
    private void MakeFolders(string relative)
    {
        string folder = paths.Scripts;
        Directory.CreateDirectory(folder);
        foreach (string part in relative.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            folder = Path.Combine(folder, part);
            FileInfo entry = new(folder);
            if (entry.LinkTarget is not null)
            {
                entry.Delete();
            }
            else if (entry.Exists)
            {
                entry.MoveTo(folder + ".was-a-file", overwrite: true);
            }

            Directory.CreateDirectory(folder);
        }
    }
}
