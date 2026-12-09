#pragma warning disable CA1416 // Unix file modes exist on Linux, the only platform the runtime runs on

namespace Markwardt.ControlScript;

/// <summary>
/// The approvals of one runtime: content hashes the user approved and the folders whose scripts run without approval. The file is read once when the runtime starts, so outside edits are ignored until the user approves through the dialog, and it is written with mode 0600.
/// </summary>
internal interface ITrustStore
{
    /// <summary>
    /// Gets the hash approvals.
    /// </summary>
    IReadOnlyList<TrustRecord> Records { get; }

    /// <summary>
    /// Gets the trusted directories: the valid entries of <c>config.json</c> and those approved through the dialog.
    /// </summary>
    IReadOnlyList<TrustedDirectory> Directories { get; }

    /// <summary>
    /// Finds the approval of a content hash.
    /// </summary>
    /// <param name="hash">The lowercase hexadecimal SHA-256.</param>
    /// <returns>The record, or <see langword="null" />.</returns>
    TrustRecord? Find(string hash);

    /// <summary>
    /// Finds the most recent approval recorded for a path, the last approved version of a file.
    /// </summary>
    /// <param name="path">The absolute path.</param>
    /// <returns>The record, or <see langword="null" />.</returns>
    TrustRecord? FindByPath(string path);

    /// <summary>
    /// Records approvals and saves the file.
    /// </summary>
    /// <param name="records">The approvals.</param>
    /// <param name="cancellation">Cancels the write.</param>
    /// <returns>A task completing when the file is written.</returns>
    ValueTask Add(IEnumerable<TrustRecord> records, CancellationToken cancellation = default);

    /// <summary>
    /// Records an approved directory and saves the file.
    /// </summary>
    /// <param name="directory">The directory.</param>
    /// <param name="cancellation">Cancels the write.</param>
    /// <returns>A task completing when the file is written.</returns>
    ValueTask AddDirectory(TrustedDirectory directory, CancellationToken cancellation = default);

    /// <summary>
    /// Removes approvals by hash, hash prefix or path, and approved directories by path.
    /// </summary>
    /// <param name="hashOrPath">The hash, a prefix of at least 8 characters, or a path.</param>
    /// <param name="cancellation">Cancels the write.</param>
    /// <returns>How many entries were removed.</returns>
    ValueTask<int> Remove(string hashOrPath, CancellationToken cancellation = default);

    /// <summary>
    /// Tells whether a folder may be a trusted directory: it must not be a symbolic link, must not be writable by group or others, and must not be <c>/</c>, <c>/tmp</c> or the home folder itself.
    /// </summary>
    /// <param name="path">The folder.</param>
    /// <returns>Whether it is acceptable.</returns>
    bool IsAcceptableDirectory(string path);
}

/// <inheritdoc />
/// <param name="folders">The runtime folders.</param>
/// <param name="runtimeName">The runtime name, which chooses the file.</param>
/// <param name="catalog">The permission names.</param>
internal sealed class TrustStore(IRuntimeFolders folders, string runtimeName, IPermissionCatalog catalog) : ITrustStore
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly List<TrustRecord> records = [];
    private readonly List<TrustedDirectory> directories = [];
    private bool loaded;

    /// <inheritdoc />
    public IReadOnlyList<TrustRecord> Records
    {
        get
        {
            Load();
            lock (records)
            {
                return [.. records];
            }
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<TrustedDirectory> Directories
    {
        get
        {
            Load();
            lock (records)
            {
                return [.. directories];
            }
        }
    }

    private string TrustFile => Path.Combine(folders.StateHome, "ctrl", runtimeName == "default" ? "trust.json" : $"trust-{runtimeName}.json");

    private string ConfigFile => Path.Combine(folders.ConfigurationHome, "ctrl", "config.json");

    /// <inheritdoc />
    public TrustRecord? Find(string hash)
        => Records.FirstOrDefault(record => record.Hash == hash);

    /// <inheritdoc />
    public TrustRecord? FindByPath(string path)
        => Records.LastOrDefault(record => record.Path == path);

    /// <inheritdoc />
    public async ValueTask Add(IEnumerable<TrustRecord> added, CancellationToken cancellation = default)
    {
        Load();
        lock (records)
        {
            foreach (TrustRecord record in added)
            {
                records.RemoveAll(existing => existing.Hash == record.Hash);
                records.Add(record);
            }
        }

        await Save(cancellation);
    }

    /// <inheritdoc />
    public async ValueTask AddDirectory(TrustedDirectory directory, CancellationToken cancellation = default)
    {
        Load();
        lock (records)
        {
            directories.RemoveAll(existing => existing.Path == directory.Path);
            directories.Add(directory);
        }

        await Save(cancellation);
    }

    /// <inheritdoc />
    public async ValueTask<int> Remove(string hashOrPath, CancellationToken cancellation = default)
    {
        Load();
        int removed;
        lock (records)
        {
            removed = records.RemoveAll(record => record.Path == hashOrPath || record.Hash == hashOrPath || (hashOrPath.Length >= 8 && record.Hash.StartsWith(hashOrPath, StringComparison.Ordinal)));
            removed += directories.RemoveAll(directory => directory.Path == hashOrPath.TrimEnd('/') && !ConfiguredDirectories().Any(configured => configured.Path == directory.Path));
        }

        if (removed > 0)
        {
            await Save(cancellation);
        }

        return removed;
    }

    /// <inheritdoc />
    public bool IsAcceptableDirectory(string path)
    {
        string full = Path.GetFullPath(path).TrimEnd('/');
        if (full.Length == 0 || full == "/tmp" || full == folders.HomeDirectory.TrimEnd('/'))
        {
            return false;
        }

        DirectoryInfo info = new(full);
        if (!info.Exists || info.LinkTarget is not null)
        {
            return false;
        }

        return (File.GetUnixFileMode(full) & (UnixFileMode.GroupWrite | UnixFileMode.OtherWrite)) == 0;
    }

    private void Load()
    {
        lock (records)
        {
            if (loaded)
            {
                return;
            }

            loaded = true;
            directories.AddRange(ConfiguredDirectories());
            try
            {
                if (!File.Exists(TrustFile))
                {
                    return;
                }

                using JsonDocument document = JsonDocument.Parse(File.ReadAllText(TrustFile));
                if (document.RootElement.TryGetProperty("records", out JsonElement list))
                {
                    foreach (JsonElement entry in list.EnumerateArray())
                    {
                        records.Add(new TrustRecord
                        {
                            Hash = entry.GetProperty("hash").GetString() ?? string.Empty,
                            Path = entry.GetProperty("path").GetString() ?? string.Empty,
                            ApprovedAt = entry.TryGetProperty("approvedAt", out JsonElement at) ? at.GetDateTimeOffset() : DateTimeOffset.UnixEpoch,
                            Permissions = entry.TryGetProperty("permissions", out JsonElement permissions) && permissions.ValueKind == JsonValueKind.Array ? [.. permissions.EnumerateArray().Select(item => item.GetString() ?? string.Empty)] : null,
                        });
                    }
                }

                if (document.RootElement.TryGetProperty("directories", out JsonElement approved))
                {
                    foreach (JsonElement entry in approved.EnumerateArray())
                    {
                        string path = entry.GetProperty("path").GetString() ?? string.Empty;
                        if (IsAcceptableDirectory(path) && !directories.Exists(directory => directory.Path == path))
                        {
                            directories.Add(new TrustedDirectory { Path = path, MaximumPermissions = [.. entry.GetProperty("maximumPermissions").EnumerateArray().Select(item => item.GetString() ?? string.Empty)] });
                        }
                    }
                }
            }
            catch (Exception exception) when (exception is JsonException or IOException or KeyNotFoundException or InvalidOperationException or FormatException)
            {
                records.Clear();
            }
        }
    }

    private List<TrustedDirectory> ConfiguredDirectories()
    {
        List<TrustedDirectory> configured = [];
        try
        {
            if (!File.Exists(ConfigFile))
            {
                return configured;
            }

            using JsonDocument document = JsonDocument.Parse(File.ReadAllText(ConfigFile));
            if (!document.RootElement.TryGetProperty("trustedDirs", out JsonElement entries) || entries.ValueKind != JsonValueKind.Array)
            {
                return configured;
            }

            foreach (JsonElement entry in entries.EnumerateArray())
            {
                if (entry.ValueKind != JsonValueKind.Object || !entry.TryGetProperty("path", out JsonElement path) || path.ValueKind != JsonValueKind.String)
                {
                    continue;
                }

                string expanded = path.GetString()!.StartsWith("~/", StringComparison.Ordinal) ? Path.Combine(folders.HomeDirectory, path.GetString()![2..]) : path.GetString()!;
                if (!IsAcceptableDirectory(expanded))
                {
                    continue;
                }

                IReadOnlyList<string> maximum = entry.TryGetProperty("maximumPermissions", out JsonElement list) && list.ValueKind == JsonValueKind.Array
                    ? [.. list.EnumerateArray().Select(item => item.GetString() ?? string.Empty).Where(catalog.All.Contains)]
                    : [.. catalog.DefaultCeiling];
                configured.Add(new TrustedDirectory { Path = Path.GetFullPath(expanded).TrimEnd('/'), MaximumPermissions = maximum, IsSystem = entry.TryGetProperty("system", out JsonElement system) && system.ValueKind == JsonValueKind.True });
            }
        }
        catch (Exception exception) when (exception is JsonException or IOException or InvalidOperationException)
        {
        }

        return configured;
    }

    private async ValueTask Save(CancellationToken cancellation = default)
    {
        await gate.WaitAsync(cancellation);
        try
        {
            string directory = Path.GetDirectoryName(TrustFile)!;
            Directory.CreateDirectory(directory);
            File.SetUnixFileMode(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            HashSet<string> configured = [.. ConfiguredDirectories().Select(entry => entry.Path)];
            object document;
            lock (records)
            {
                document = new
                {
                    records = records.Select(record => new { hash = record.Hash, path = record.Path, approvedAt = record.ApprovedAt, permissions = record.Permissions }).ToList(),
                    directories = directories.Where(entry => !configured.Contains(entry.Path)).Select(entry => new { path = entry.Path, maximumPermissions = entry.MaximumPermissions }).ToList(),
                };
            }

            string temporary = TrustFile + ".tmp";
            await File.WriteAllTextAsync(temporary, JsonSerializer.Serialize(document, new JsonSerializerOptions { WriteIndented = true }), cancellation);
            File.SetUnixFileMode(temporary, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            File.Move(temporary, TrustFile, true);
        }
        finally
        {
            gate.Release();
        }
    }
}
