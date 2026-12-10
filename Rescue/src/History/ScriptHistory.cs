namespace Markwardt.AutoSystem.Rescue;

/// <summary>Keeps earlier versions of every script, one file at a time, so that the space it takes grows with what is edited and not with how many scripts there are.</summary>
internal interface IScriptHistory
{
    /// <summary>Saves every script that differs from its newest saved version, marks the ones that are gone and drops what exceeds the limits.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>The versions that were added.</returns>
    Task<IReadOnlyList<ScriptVersion>> Record(CancellationToken cancellation = default);

    /// <summary>Lists the newest versions of all scripts, newest first.</summary>
    /// <param name="count">The most to list.</param>
    IReadOnlyList<ScriptVersion> Recent(int count);

    /// <summary>Lists the saved versions of a script, newest first.</summary>
    /// <param name="script">The script, relative to the scripts folder.</param>
    IReadOnlyList<ScriptVersion> Versions(string script);
}

/// <inheritdoc />
internal sealed class ScriptHistory(RescuePaths paths, HistoryLimits limits, IScriptTree tree, TimeProvider clock) : IScriptHistory
{
    private readonly string format = "yyyy-MM-dd_HH-mm-ss.fff";
    private readonly string deletedSuffix = ".deleted";
    private readonly SemaphoreSlim gate = new(1, 1);

    /// <inheritdoc />
    public async Task<IReadOnlyList<ScriptVersion>> Record(CancellationToken cancellation = default)
    {
        await gate.WaitAsync(cancellation);
        try
        {
            await using FileStream held = await Lock(cancellation);
            List<ScriptVersion> added = [];
            HashSet<string> present = new(StringComparer.Ordinal);
            foreach (string script in tree.Files(paths.Scripts).Where(IsScript))
            {
                present.Add(script);
                if (await Save(script, cancellation) is ScriptVersion version)
                {
                    added.Add(version);
                }
            }

            foreach (string script in Recorded().Where(script => !present.Contains(script) && !File.Exists(Path.Combine(paths.Scripts, script))).ToList())
            {
                if (Versions(script) is [{ Deleted: false } newest, ..])
                {
                    string marker = Path.Combine(Folder(script), Stamp(Next(newest)) + deletedSuffix);
                    await File.WriteAllBytesAsync(marker, Array.Empty<byte>(), cancellation);
                    added.Add(Read(script, marker)!);
                }
            }

            Prune();
            return added;
        }
        finally
        {
            gate.Release();
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<ScriptVersion> Recent(int count)
        => [.. Recorded().SelectMany(Versions).OrderByDescending(version => version.Time).ThenBy(version => version.Script, StringComparer.Ordinal).Take(count)];

    /// <inheritdoc />
    public IReadOnlyList<ScriptVersion> Versions(string script)
        => Directory.Exists(Folder(script))
            ? [.. Directory.EnumerateFiles(Folder(script)).Select(file => Read(script, file)).OfType<ScriptVersion>().OrderByDescending(version => version.Time)]
            : [];

    private bool IsScript(string script)
        => script.EndsWith(".ctrl", StringComparison.Ordinal) && new FileInfo(Path.Combine(paths.Scripts, script)).Length <= limits.FileBytes;

    private string Folder(string script)
        => Path.Combine(paths.History, script);

    private string Stamp(DateTimeOffset time)
        => time.UtcDateTime.ToString(format, CultureInfo.InvariantCulture);

    // The clock of a computer can go back; the order of the versions must not.
    private DateTimeOffset Next(ScriptVersion? newest)
    {
        DateTimeOffset now = clock.GetUtcNow();
        return newest is null || now >= newest.Time.AddMilliseconds(1) ? now : newest.Time.AddMilliseconds(1);
    }

    private ScriptVersion? Read(string script, string file)
    {
        string name = Path.GetFileName(file);
        bool deleted = name.EndsWith(deletedSuffix, StringComparison.Ordinal);
        string stamp = name.Length > format.Length ? name[..format.Length] : "";
        string rest = name.Length > format.Length ? name[format.Length..] : "";
        return (deleted ? rest == deletedSuffix : rest == ".ctrl")
            && DateTimeOffset.TryParseExact(stamp, format, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out DateTimeOffset time)
                ? new ScriptVersion(script, time, file, deleted)
                : null;
    }

    private IEnumerable<string> Recorded()
        => Directory.Exists(paths.History)
            ? Directory.EnumerateDirectories(paths.History, "*.ctrl", SearchOption.AllDirectories).Select(folder => Path.GetRelativePath(paths.History, folder))
            : [];

    private async Task<FileStream> Lock(CancellationToken cancellation = default)
    {
        Directory.CreateDirectory(paths.History);
        string file = Path.Combine(paths.History, ".lock");
        int attempts = 0;
        while (true)
        {
            try
            {
                return new FileStream(file, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException) when (++attempts < 200)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(50), cancellation);
            }
        }
    }

    private async Task<ScriptVersion?> Save(string script, CancellationToken cancellation = default)
    {
        byte[] content;
        try
        {
            content = await File.ReadAllBytesAsync(Path.Combine(paths.Scripts, script), cancellation);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        ScriptVersion? newest = Versions(script).FirstOrDefault();
        if (newest is { Deleted: false })
        {
            byte[] saved = await File.ReadAllBytesAsync(newest.File, cancellation);
            if (content.AsSpan().SequenceEqual(saved))
            {
                return null;
            }
        }

        Directory.CreateDirectory(Folder(script));
        string target = Path.Combine(Folder(script), Stamp(Next(newest)) + ".ctrl");
        string temporary = Path.Combine(Folder(script), ".writing");
        await File.WriteAllBytesAsync(temporary, content, cancellation);
        File.Move(temporary, target, overwrite: true);
        return Read(script, target);
    }

    private void Prune()
    {
        DateTimeOffset now = clock.GetUtcNow();
        List<(ScriptVersion Version, bool Newest)> kept = [];
        foreach (string script in Recorded().ToList())
        {
            IReadOnlyList<ScriptVersion> versions = Versions(script);
            if (versions is [{ Deleted: true } marker, ..] && now - marker.Time > limits.Deleted)
            {
                Directory.Delete(Folder(script), true);
                continue;
            }

            HashSet<DateTime> days = [];
            ScriptVersion? content = versions.FirstOrDefault(candidate => !candidate.Deleted);
            for (int i = 0; i < versions.Count; i++)
            {
                ScriptVersion version = versions[i];
                bool lastOfDay = !version.Deleted && days.Add(version.Time.UtcDateTime.Date);
                if (i < limits.Newest || version == content || (lastOfDay && now - version.Time <= limits.Daily))
                {
                    kept.Add((version, version == content));
                }
                else
                {
                    File.Delete(version.File);
                }
            }
        }

        long total = kept.Sum(entry => new FileInfo(entry.Version.File).Length);
        foreach ((ScriptVersion version, bool newest) in kept.OrderBy(entry => entry.Version.Time))
        {
            if (total <= limits.Bytes)
            {
                break;
            }

            if (!newest)
            {
                total -= new FileInfo(version.File).Length;
                File.Delete(version.File);
            }
        }
    }
}
