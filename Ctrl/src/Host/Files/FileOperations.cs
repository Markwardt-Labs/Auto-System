#pragma warning disable CA1416 // Unix file modes exist on Linux, the only platform the host layer runs on

namespace Markwardt.ControlScript;

/// <summary>
/// The file system operations behind the <c>FileSystem</c> library. Paths are absolute; permission checks happen in the library. Failures are <c>InputOutputError</c> carrying <c>Path</c> and <c>Operation</c> in their data.
/// </summary>
internal interface IFileOperations
{
    /// <summary>
    /// Reads a file as UTF-8 text.
    /// </summary>
    /// <param name="path">The absolute path.</param>
    /// <param name="cancellation">Cancels the read.</param>
    /// <returns>The text.</returns>
    ValueTask<string> ReadText(string path, CancellationToken cancellation = default);

    /// <summary>
    /// Reads a file as bytes.
    /// </summary>
    /// <param name="path">The absolute path.</param>
    /// <param name="cancellation">Cancels the read.</param>
    /// <returns>The content.</returns>
    ValueTask<ReadOnlyMemory<byte>> ReadBytes(string path, CancellationToken cancellation = default);

    /// <summary>
    /// Computes the digest of a file without loading it into memory.
    /// </summary>
    /// <param name="path">The absolute path.</param>
    /// <param name="algorithm">The <c>HashAlgorithm</c> member name: <c>Md5</c>, <c>Sha1</c>, <c>Sha256</c> or <c>Sha512</c>.</param>
    /// <param name="cancellation">Cancels the read.</param>
    /// <returns>The digest bytes.</returns>
    ValueTask<ReadOnlyMemory<byte>> Digest(string path, string algorithm, CancellationToken cancellation = default);

    /// <summary>
    /// Replaces a file atomically: the data goes to a temporary file in the same folder that is then renamed into place. A created file is readable only by the user, an existing file keeps its permissions, and a symbolic link in the last component is replaced, not followed.
    /// </summary>
    /// <param name="path">The absolute path.</param>
    /// <param name="data">The content.</param>
    /// <param name="cancellation">Cancels the write.</param>
    /// <returns>A task completing when the file is in place.</returns>
    ValueTask WriteBytes(string path, ReadOnlyMemory<byte> data, CancellationToken cancellation = default);

    /// <summary>
    /// Appends to a file, creating it (readable only by the user) and its parent folders. A symbolic link in the last component is refused.
    /// </summary>
    /// <param name="path">The absolute path.</param>
    /// <param name="data">The content.</param>
    /// <param name="cancellation">Cancels the write.</param>
    /// <returns>A task completing when the data is written.</returns>
    ValueTask AppendBytes(string path, ReadOnlyMemory<byte> data, CancellationToken cancellation = default);

    /// <summary>
    /// Tells whether a path exists (a broken symbolic link counts).
    /// </summary>
    /// <param name="path">The absolute path.</param>
    /// <returns>Whether it exists.</returns>
    ValueTask<bool> Exists(string path);

    /// <summary>
    /// Tells whether a path is a file.
    /// </summary>
    /// <param name="path">The absolute path.</param>
    /// <returns>Whether it is a file.</returns>
    ValueTask<bool> IsFile(string path);

    /// <summary>
    /// Tells whether a path is a directory.
    /// </summary>
    /// <param name="path">The absolute path.</param>
    /// <returns>Whether it is a directory.</returns>
    ValueTask<bool> IsDirectory(string path);

    /// <summary>
    /// Lists a directory sorted by path, hidden entries included and symbolic links listed but never followed.
    /// </summary>
    /// <param name="path">The absolute path.</param>
    /// <param name="recursive">Whether to list everything below it.</param>
    /// <param name="cancellation">Cancels the listing.</param>
    /// <returns>The entries.</returns>
    ValueTask<IReadOnlyList<FileEntry>> List(string path, bool recursive, CancellationToken cancellation = default);

    /// <summary>
    /// Describes one path.
    /// </summary>
    /// <param name="path">The absolute path.</param>
    /// <returns>The entry, or <see langword="null" /> when nothing is there.</returns>
    ValueTask<FileEntry?> Describe(string path);

    /// <summary>
    /// Finds paths matching a glob pattern relative to a base folder.
    /// </summary>
    /// <param name="pattern">The pattern, where <c>*</c> and <c>?</c> stay in one folder and <c>**</c> spans folders.</param>
    /// <param name="baseDirectory">The absolute base folder.</param>
    /// <param name="includeDirectories">Whether directories match too.</param>
    /// <param name="cancellation">Cancels the search.</param>
    /// <returns>The absolute paths, sorted.</returns>
    ValueTask<IReadOnlyList<string>> Glob(string pattern, string baseDirectory, bool includeDirectories, CancellationToken cancellation = default);

    /// <summary>
    /// Creates a directory and its parents.
    /// </summary>
    /// <param name="path">The absolute path.</param>
    /// <returns>A task completing when the directory exists.</returns>
    ValueTask CreateDirectory(string path);

    /// <summary>
    /// Removes a file, link or directory.
    /// </summary>
    /// <param name="path">The absolute path.</param>
    /// <param name="recursive">Whether a non-empty directory may be removed.</param>
    /// <returns>A task completing when it is gone.</returns>
    ValueTask Remove(string path, bool recursive);

    /// <summary>
    /// Moves a path to the desktop trash.
    /// </summary>
    /// <param name="path">The absolute path.</param>
    /// <returns>A task completing when it is in the trash.</returns>
    ValueTask MoveToTrash(string path);

    /// <summary>
    /// Copies a file or a whole folder, keeping modification times and permissions.
    /// </summary>
    /// <param name="source">The absolute source.</param>
    /// <param name="destination">The absolute destination (the new path itself, not its parent).</param>
    /// <param name="overwrite">Whether existing files may be replaced.</param>
    /// <param name="exclude">Patterns of relative paths to skip, as in <c>Path.Matches</c>.</param>
    /// <param name="cancellation">Cancels the copy.</param>
    /// <returns>A task completing when the copy is done.</returns>
    ValueTask Copy(string source, string destination, bool overwrite, IReadOnlyList<string> exclude, CancellationToken cancellation = default);

    /// <summary>
    /// Moves a file or folder, falling back to copy and delete across devices.
    /// </summary>
    /// <param name="source">The absolute source.</param>
    /// <param name="destination">The absolute destination, which must not exist.</param>
    /// <returns>A task completing when it is moved.</returns>
    ValueTask Move(string source, string destination);

    /// <summary>
    /// Creates a new empty temporary folder, readable only by the user.
    /// </summary>
    /// <returns>The absolute path.</returns>
    ValueTask<string> CreateTemporaryDirectory();

    /// <summary>
    /// Starts watching a path.
    /// </summary>
    /// <param name="path">The absolute path.</param>
    /// <param name="recursive">Whether subfolders are watched too.</param>
    /// <returns>The watcher.</returns>
    IFileWatcher Watch(string path, bool recursive);
}

/// <summary>
/// The default file operations on the real file system.
/// </summary>
/// <param name="trash">The desktop trash.</param>
/// <param name="glob">The glob matcher.</param>
internal sealed class FileOperations(IFileTrash trash, IGlobMatcher glob) : IFileOperations
{
    private readonly UnixFileMode privateFile = UnixFileMode.UserRead | UnixFileMode.UserWrite;
    private readonly UnixFileMode privateDirectory = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

    private ScriptException Failure(string path, string operation, Exception exception)
    {
        string reason = exception switch
        {
            FileNotFoundException or DirectoryNotFoundException => "not found",
            UnauthorizedAccessException => "permission denied",
            _ => exception.Message,
        };
        return ScriptException.InputOutputError($"Cannot {operation} '{path}': {reason}", MapValue.Of([new("Path", path), new("Operation", operation)]));
    }

    private ScriptException Refusal(string path, string operation, string reason)
        => ScriptException.InputOutputError($"Cannot {operation} '{path}': {reason}", MapValue.Of([new("Path", path), new("Operation", operation)]));

    private bool IsLink(string path)
        => new FileInfo(path).LinkTarget is not null;

    private bool Present(string path)
        => Path.Exists(path) || IsLink(path);

    private void EnsureParent(string path)
    {
        string? parent = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(parent))
        {
            Directory.CreateDirectory(parent);
        }
    }

    private FileEntry? Build(string path)
    {
        FileInfo link = new(path);
        bool isLink = link.LinkTarget is not null;
        if (!isLink && !Path.Exists(path))
        {
            return null;
        }

        bool isDirectory = Directory.Exists(path);
        bool isFile = !isDirectory && File.Exists(path) && (!isLink || link.ResolveLinkTarget(true)?.Exists == true);
        long size = 0;
        if (isFile)
        {
            try
            {
                size = new FileInfo(path).Length;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                size = 0;
            }
        }

        return new FileEntry
        {
            Name = Path.GetFileName(path.TrimEnd('/')) is { Length: > 0 } name ? name : path,
            Path = path,
            IsFile = isFile,
            IsDirectory = isDirectory,
            IsSymbolicLink = isLink,
            Size = size,
            Modified = new DateTimeOffset(link.LastWriteTimeUtc).ToUnixTimeMilliseconds(),
        };
    }

    private void Collect(string directory, bool recursive, List<FileEntry> entries, CancellationToken cancellation = default)
    {
        foreach (string child in Directory.EnumerateFileSystemEntries(directory, "*", new EnumerationOptions { AttributesToSkip = 0, IgnoreInaccessible = false, ReturnSpecialDirectories = false }))
        {
            cancellation.ThrowIfCancellationRequested();
            FileEntry? entry = Build(child);
            if (entry is null)
            {
                continue;
            }

            entries.Add(entry);
            if (recursive && entry.IsDirectory && !entry.IsSymbolicLink)
            {
                Collect(child, true, entries, cancellation);
            }
        }
    }

    private void Walk(string directory, string root, Func<string, bool, bool> visit, CancellationToken cancellation = default)
    {
        IEnumerable<string> children;
        try
        {
            children = Directory.EnumerateFileSystemEntries(directory, "*", new EnumerationOptions { AttributesToSkip = 0, IgnoreInaccessible = true, ReturnSpecialDirectories = false });
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return;
        }

        foreach (string child in children)
        {
            cancellation.ThrowIfCancellationRequested();
            bool isLink = IsLink(child);
            bool isDirectory = Directory.Exists(child);
            string relative = Path.GetRelativePath(root, child).Replace('\\', '/');
            bool descend = visit(relative, isDirectory);
            if (isDirectory && !isLink && descend)
            {
                Walk(child, root, visit, cancellation);
            }
        }
    }

    private void CopyTree(string source, string destination, string root, bool overwrite, IReadOnlyList<string> exclude, CancellationToken cancellation = default)
    {
        cancellation.ThrowIfCancellationRequested();
        FileInfo info = new(source);
        if (info.LinkTarget is string target)
        {
            if (Present(destination))
            {
                if (!overwrite)
                {
                    throw Refusal(destination, "copy", "the destination exists");
                }

                File.Delete(destination);
            }

            File.CreateSymbolicLink(destination, target);
            return;
        }

        if (Directory.Exists(source))
        {
            if (Present(destination) && !Directory.Exists(destination))
            {
                throw Refusal(destination, "copy", "the destination exists and is not a folder");
            }

            Directory.CreateDirectory(destination);
            foreach (string child in Directory.EnumerateFileSystemEntries(source, "*", new EnumerationOptions { AttributesToSkip = 0, ReturnSpecialDirectories = false }))
            {
                string relative = Path.GetRelativePath(root, child).Replace('\\', '/');
                if (exclude.Any(pattern => glob.Matches(pattern, relative)))
                {
                    continue;
                }

                CopyTree(child, Path.Combine(destination, Path.GetFileName(child)), root, overwrite, exclude, cancellation);
            }

            File.SetUnixFileMode(destination, File.GetUnixFileMode(source));
            Directory.SetLastWriteTimeUtc(destination, Directory.GetLastWriteTimeUtc(source));
            return;
        }

        if (Present(destination) && !overwrite)
        {
            throw Refusal(destination, "copy", "the destination exists");
        }

        File.Copy(source, destination, overwrite);
        File.SetUnixFileMode(destination, File.GetUnixFileMode(source));
        File.SetLastWriteTimeUtc(destination, File.GetLastWriteTimeUtc(source));
    }

    private void DeleteTree(string path)
    {
        if (IsLink(path) || !Directory.Exists(path))
        {
            File.Delete(path);
            return;
        }

        foreach (string child in Directory.EnumerateFileSystemEntries(path, "*", new EnumerationOptions { AttributesToSkip = 0 }))
        {
            DeleteTree(child);
        }

        Directory.Delete(path);
    }

    private void MoveByCopy(string source, string destination)
    {
        CopyTree(source, destination, source, false, [], default);
        DeleteTree(source);
    }

    /// <inheritdoc />
    public async ValueTask<string> ReadText(string path, CancellationToken cancellation = default)
    {
        try
        {
            return await File.ReadAllTextAsync(path, Encoding.UTF8, cancellation);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw Failure(path, "read", exception);
        }
    }

    /// <inheritdoc />
    public async ValueTask<ReadOnlyMemory<byte>> ReadBytes(string path, CancellationToken cancellation = default)
    {
        try
        {
            return await File.ReadAllBytesAsync(path, cancellation);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw Failure(path, "read", exception);
        }
    }

    /// <inheritdoc />
    public async ValueTask<ReadOnlyMemory<byte>> Digest(string path, string algorithm, CancellationToken cancellation = default)
    {
        try
        {
            await using FileStream stream = new(path, new FileStreamOptions { Mode = FileMode.Open, Access = FileAccess.Read, Share = FileShare.ReadWrite, Options = FileOptions.Asynchronous | FileOptions.SequentialScan });
            return algorithm switch
            {
                "Md5" => await MD5.HashDataAsync(stream, cancellation),
                "Sha1" => await SHA1.HashDataAsync(stream, cancellation),
                "Sha512" => await SHA512.HashDataAsync(stream, cancellation),
                _ => await SHA256.HashDataAsync(stream, cancellation),
            };
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw Failure(path, "read", exception);
        }
    }

    /// <inheritdoc />
    public async ValueTask WriteBytes(string path, ReadOnlyMemory<byte> data, CancellationToken cancellation = default)
    {
        string? temporary = null;
        try
        {
            EnsureParent(path);
            if (Directory.Exists(path) && !IsLink(path))
            {
                throw Refusal(path, "write", "it is a directory");
            }

            UnixFileMode? existing = !IsLink(path) && File.Exists(path) ? File.GetUnixFileMode(path) : null;
            temporary = Path.Combine(Path.GetDirectoryName(path)!, $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");
            await using (FileStream stream = new(temporary, new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None, UnixCreateMode = privateFile, Options = FileOptions.Asynchronous }))
            {
                await stream.WriteAsync(data, cancellation);
                await stream.FlushAsync(cancellation);
                stream.Flush(true);
            }

            if (existing is UnixFileMode mode)
            {
                File.SetUnixFileMode(temporary, mode);
            }

            File.Move(temporary, path, true);
            temporary = null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw Failure(path, "write", exception);
        }
        finally
        {
            if (temporary is not null)
            {
                try
                {
                    File.Delete(temporary);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                }
            }
        }
    }

    /// <inheritdoc />
    public async ValueTask AppendBytes(string path, ReadOnlyMemory<byte> data, CancellationToken cancellation = default)
    {
        try
        {
            if (IsLink(path))
            {
                throw Refusal(path, "append to", "it is a symbolic link");
            }

            EnsureParent(path);
            await using FileStream stream = new(path, new FileStreamOptions { Mode = FileMode.Append, Access = FileAccess.Write, Share = FileShare.ReadWrite, UnixCreateMode = privateFile, Options = FileOptions.Asynchronous });
            await stream.WriteAsync(data, cancellation);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw Failure(path, "append to", exception);
        }
    }

    /// <inheritdoc />
    public ValueTask<bool> Exists(string path)
        => ValueTask.FromResult(Present(path));

    /// <inheritdoc />
    public ValueTask<bool> IsFile(string path)
        => ValueTask.FromResult(File.Exists(path));

    /// <inheritdoc />
    public ValueTask<bool> IsDirectory(string path)
        => ValueTask.FromResult(Directory.Exists(path));

    /// <inheritdoc />
    public ValueTask<IReadOnlyList<FileEntry>> List(string path, bool recursive, CancellationToken cancellation = default)
    {
        try
        {
            List<FileEntry> entries = [];
            Collect(path, recursive, entries, cancellation);
            entries.Sort((left, right) => string.CompareOrdinal(left.Path, right.Path));
            return ValueTask.FromResult<IReadOnlyList<FileEntry>>(entries);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw Failure(path, "list", exception);
        }
    }

    /// <inheritdoc />
    public ValueTask<FileEntry?> Describe(string path)
    {
        try
        {
            return ValueTask.FromResult(Build(path));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw Failure(path, "inspect", exception);
        }
    }

    /// <inheritdoc />
    public ValueTask<IReadOnlyList<string>> Glob(string pattern, string baseDirectory, bool includeDirectories, CancellationToken cancellation = default)
    {
        string normalized = pattern.StartsWith("./", StringComparison.Ordinal) ? pattern[2..] : pattern;
        string root = baseDirectory;
        if (normalized.StartsWith('/'))
        {
            root = "/";
            normalized = normalized.TrimStart('/');
        }

        List<string> literal = [];
        string[] segments = normalized.Split('/');
        int index = 0;
        while (index < segments.Length - 1 && segments[index].IndexOfAny(['*', '?']) < 0)
        {
            literal.Add(segments[index]);
            index++;
        }

        string start = literal.Count == 0 ? root : Path.GetFullPath(Path.Combine([root, .. literal]));
        string matchPattern = "/" + normalized;
        List<string> results = [];
        if (Directory.Exists(start))
        {
            Walk(start, root, (relative, isDirectory) =>
            {
                if ((!isDirectory || includeDirectories) && glob.Matches(matchPattern, "/" + relative))
                {
                    results.Add(Path.GetFullPath(Path.Combine(root, relative)));
                }

                return true;
            }, cancellation);
        }

        results.Sort(StringComparer.Ordinal);
        return ValueTask.FromResult<IReadOnlyList<string>>(results);
    }

    /// <inheritdoc />
    public ValueTask CreateDirectory(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
            return ValueTask.CompletedTask;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw Failure(path, "create the directory", exception);
        }
    }

    /// <inheritdoc />
    public ValueTask Remove(string path, bool recursive)
    {
        try
        {
            if (!Present(path))
            {
                throw Refusal(path, "remove", "not found");
            }

            if (IsLink(path) || !Directory.Exists(path))
            {
                File.Delete(path);
            }
            else if (recursive)
            {
                DeleteTree(path);
            }
            else if (Directory.EnumerateFileSystemEntries(path).Any())
            {
                throw Refusal(path, "remove", "the directory is not empty");
            }
            else
            {
                Directory.Delete(path);
            }

            return ValueTask.CompletedTask;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw Failure(path, "remove", exception);
        }
    }

    /// <inheritdoc />
    public ValueTask MoveToTrash(string path)
    {
        try
        {
            if (!Present(path))
            {
                throw Refusal(path, "move to the trash", "not found");
            }

            trash.Trash(path);
            return ValueTask.CompletedTask;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw Failure(path, "move to the trash", exception);
        }
    }

    /// <inheritdoc />
    public ValueTask Copy(string source, string destination, bool overwrite, IReadOnlyList<string> exclude, CancellationToken cancellation = default)
    {
        try
        {
            if (!Present(source))
            {
                throw Refusal(source, "copy", "not found");
            }

            string sourceFull = Path.GetFullPath(source).TrimEnd('/');
            if (Directory.Exists(source) && !IsLink(source) && (destination == sourceFull || destination.StartsWith(sourceFull + "/", StringComparison.Ordinal)))
            {
                throw Refusal(source, "copy", "a folder cannot be copied into itself");
            }

            EnsureParent(destination);
            CopyTree(source, destination, source, overwrite, exclude, cancellation);
            return ValueTask.CompletedTask;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw Failure(source, "copy", exception);
        }
    }

    /// <inheritdoc />
    public ValueTask Move(string source, string destination)
    {
        try
        {
            if (!Present(source))
            {
                throw Refusal(source, "move", "not found");
            }

            if (Present(destination))
            {
                throw Refusal(destination, "move", "the destination exists");
            }

            EnsureParent(destination);
            try
            {
                if (Directory.Exists(source) && !IsLink(source))
                {
                    Directory.Move(source, destination);
                }
                else
                {
                    File.Move(source, destination);
                }
            }
            catch (IOException) when (Present(source) && !Present(destination))
            {
                MoveByCopy(source, destination);
            }

            return ValueTask.CompletedTask;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw Failure(source, "move", exception);
        }
    }

    /// <inheritdoc />
    public ValueTask<string> CreateTemporaryDirectory()
    {
        try
        {
            DirectoryInfo directory = Directory.CreateTempSubdirectory("ctrl-");
            File.SetUnixFileMode(directory.FullName, privateDirectory);
            return ValueTask.FromResult(directory.FullName);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw Failure(Path.GetTempPath(), "create a temporary directory", exception);
        }
    }

    /// <inheritdoc />
    public IFileWatcher Watch(string path, bool recursive)
    {
        try
        {
            if (!Present(path))
            {
                throw Refusal(path, "watch", "not found");
            }

            return new FileWatcher(path, recursive, TimeSpan.FromMilliseconds(50));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            throw Failure(path, "watch", exception);
        }
    }
}
