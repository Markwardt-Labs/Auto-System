namespace Markwardt.ControlScript;

/// <summary>
/// The <c>FileSystem</c> namespace: value conversion around <see cref="IFileOperations"/>.
/// </summary>
/// <param name="accessor">Finds the calling instance.</param>
/// <param name="files">The file operations.</param>
internal sealed class FileSystemLibrary(IInstanceContextAccessor accessor, IFileOperations files) : IBuiltinLibrary
{
    private string Resolve(string path)
    {
        string full = Path.GetFullPath(path, accessor.Current.WorkingDirectory);
        return full.Length > 1 ? full.TrimEnd('/') : full;
    }

    private ScriptValue Entry(FileEntry entry)
        => HostRecords.DirectoryEntry.Create([entry.Name, entry.Path, entry.IsFile, entry.IsDirectory, entry.IsSymbolicLink, entry.Size, entry.Modified], []);

    private ReadOnlyMemory<byte> Payload(BoundArguments arguments, int index)
        => arguments[index] switch
        {
            TextValue text => Encoding.UTF8.GetBytes(text.Text),
            BytesValue bytes => bytes.Data,
            _ => throw arguments.Mismatch(index, "Text or Bytes"),
        };

    private IReadOnlyList<string> Excludes(BoundArguments arguments, int index)
        => [.. arguments.As<ListValue>(index).Items.Select(item => item is TextValue text ? text.Text : throw arguments.Mismatch(index, "a List of Text"))];

    private IEnumerable<string> Lines(string text)
    {
        string[] lines = text.Split('\n');
        int count = lines.Length > 0 && lines[^1].Length == 0 ? lines.Length - 1 : lines.Length;
        return lines.Take(count).Select(line => line.EndsWith('\r') ? line[..^1] : line);
    }

    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        string owner = "FileSystem";
        registry.Register(HostRecords.DirectoryEntry);
        registry.Register(HostRecords.FileChange);
        registry.FunctionTaskSlot(owner, "ReadText(path)", "Reads a file as UTF-8 text.", async (arguments, cancellation) => await files.ReadText(Resolve(arguments.Text(0)), cancellation), true);
        registry.FunctionTaskSlot(owner, "ReadLines(path)", "Reads a file as a list of lines.", async (arguments, cancellation) => ListValue.Of(Lines(await files.ReadText(Resolve(arguments.Text(0)), cancellation)).Select(line => (ScriptValue)line)), true);
        registry.FunctionTaskSlot(owner, "ReadBytes(path)", "Reads a file as Bytes.", async (arguments, cancellation) => new BytesValue((await files.ReadBytes(Resolve(arguments.Text(0)), cancellation)).Span), true);
        registry.FunctionTaskSlot(owner, "WriteText(path, text)", "Atomically replaces a file with text, creating parent folders.", async (arguments, cancellation) =>
        {
            await files.WriteBytes(Resolve(arguments.Text(0)), Encoding.UTF8.GetBytes(arguments.Text(1)), cancellation);
            return NullValue.Instance;
        }, true);
        registry.FunctionTaskSlot(owner, "AppendText(path, text)", "Appends text to a file, creating it and parent folders.", async (arguments, cancellation) =>
        {
            await files.AppendBytes(Resolve(arguments.Text(0)), Encoding.UTF8.GetBytes(arguments.Text(1)), cancellation);
            return NullValue.Instance;
        }, true);
        registry.FunctionTaskSlot(owner, "WriteBytes(path, data)", "Atomically replaces a file with bytes (or text), creating parent folders.", async (arguments, cancellation) =>
        {
            await files.WriteBytes(Resolve(arguments.Text(0)), Payload(arguments, 1), cancellation);
            return NullValue.Instance;
        }, true);
        registry.FunctionTaskSlot(owner, "Exists(path)", "Whether the path exists.", async (arguments, _) => await files.Exists(Resolve(arguments.Text(0))), true);
        registry.FunctionTaskSlot(owner, "IsFile(path)", "Whether the path is a file.", async (arguments, _) => await files.IsFile(Resolve(arguments.Text(0))), true);
        registry.FunctionTaskSlot(owner, "IsDirectory(path)", "Whether the path is a directory.", async (arguments, _) => await files.IsDirectory(Resolve(arguments.Text(0))), true);
        registry.FunctionTaskSlot(owner, "ListDirectory(path, recursive = false)", "Lists a directory as DirectoryEntry records sorted by path.", async (arguments, cancellation) =>
            ListValue.Of((await files.List(Resolve(arguments.Text(0)), arguments.Condition(1), cancellation)).Select(Entry)), true);
        registry.FunctionTaskSlot(owner, "Glob(pattern, baseDirectory = null, includeDirectories = false)", "Absolute paths matching a glob pattern relative to a base folder.", async (arguments, cancellation) =>
        {
            string baseDirectory = arguments.IsNull(1) ? accessor.Current.WorkingDirectory : Resolve(arguments.Text(1));
            IReadOnlyList<string> matches = await files.Glob(arguments.Text(0), baseDirectory, arguments.Condition(2), cancellation);
            return ListValue.Of(matches.Select(path => (ScriptValue)path));
        }, true);
        registry.FunctionTaskSlot(owner, "GetInformation(path)", "One DirectoryEntry, or null when the path does not exist.", async (arguments, _) =>
            await files.Describe(Resolve(arguments.Text(0))) is FileEntry entry ? Entry(entry) : NullValue.Instance, true);
        registry.FunctionTaskSlot(owner, "CreateDirectory(path)", "Creates a directory and its parents.", async (arguments, _) =>
        {
            await files.CreateDirectory(Resolve(arguments.Text(0)));
            return NullValue.Instance;
        }, true);
        registry.FunctionTaskSlot(owner, "Remove(path, recursive = false)", "Removes a file or directory.", async (arguments, _) =>
        {
            await files.Remove(Resolve(arguments.Text(0)), arguments.Condition(1));
            return NullValue.Instance;
        }, true);
        registry.FunctionTaskSlot(owner, "MoveToTrash(path)", "Moves a file or directory to the desktop trash.", async (arguments, _) =>
        {
            await files.MoveToTrash(Resolve(arguments.Text(0)));
            return NullValue.Instance;
        }, true);
        registry.FunctionTaskSlot(owner, "Copy(source, destination, overwrite = false, exclude = [])", "Copies a file or folder.", async (arguments, cancellation) =>
        {
            string source = Resolve(arguments.Text(0));
            string destination = Resolve(arguments.Text(1));
            await files.Copy(source, destination, arguments.Condition(2), Excludes(arguments, 3), cancellation);
            return NullValue.Instance;
        }, true);
        registry.FunctionTaskSlot(owner, "Move(source, destination)", "Moves a file or folder.", async (arguments, _) =>
        {
            string source = Resolve(arguments.Text(0));
            string destination = Resolve(arguments.Text(1));
            await files.Move(source, destination);
            return NullValue.Instance;
        }, true);
        registry.FunctionTaskSlot(owner, "CreateTemporaryDirectory()", "A new temporary directory, removed when the instance ends.", async (_, _) =>
        {
            string path = await files.CreateTemporaryDirectory();
            accessor.Current.Resources.Track(new TemporaryDirectory(path));
            return path;
        }, true);
        registry.FunctionTaskSlot(owner, "Watch(path, recursive = false)", "A Stream of FileChange records, coalesced over 50 milliseconds.", (arguments, _) =>
        {
            IInstanceContext context = accessor.Current;
            string path = Resolve(arguments.Text(0));
            IFileWatcher watcher = files.Watch(path, arguments.Condition(1));
            context.Resources.Track(watcher);
            StreamHandle stream = new(async cancellation =>
            {
                FileChangeEvent? change = await watcher.Next(cancellation);
                return change is null ? null : HostRecords.FileChange.Create([BuiltinEnumerations.Find("FileChangeKind")!.Member(change.Kind), change.Path], []);
            }, async () =>
            {
                context.Resources.Release(watcher);
                await watcher.DisposeAsync();
            });
            return ValueTask.FromResult<Slot>(stream);
        }, false);
    }
}
