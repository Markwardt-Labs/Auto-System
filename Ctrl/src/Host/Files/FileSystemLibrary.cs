namespace Markwardt.ControlScript;

/// <summary>
/// The <c>FileSystem</c> namespace: permission checks and value conversion around <see cref="IFileOperations"/>.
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

    private string ForRead(BoundArguments arguments, int index, string operation)
    {
        string path = Resolve(arguments.Text(index));
        accessor.Current.Permissions.RequireRead(path, operation);
        return path;
    }

    private string ForWrite(BoundArguments arguments, int index, string operation, bool followFinalLink = true)
    {
        string path = Resolve(arguments.Text(index));
        accessor.Current.Permissions.RequireWrite(path, operation, followFinalLink);
        return path;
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
        registry.FunctionTaskSlot(owner, "ReadText(path)", "Reads a file as UTF-8 text.", async (arguments, cancellation) => await files.ReadText(ForRead(arguments, 0, "Reading"), cancellation), true, "ReadFiles");
        registry.FunctionTaskSlot(owner, "ReadLines(path)", "Reads a file as a list of lines.", async (arguments, cancellation) => ListValue.Of(Lines(await files.ReadText(ForRead(arguments, 0, "Reading"), cancellation)).Select(line => (ScriptValue)line)), true, "ReadFiles");
        registry.FunctionTaskSlot(owner, "ReadBytes(path)", "Reads a file as Bytes.", async (arguments, cancellation) => new BytesValue((await files.ReadBytes(ForRead(arguments, 0, "Reading"), cancellation)).Span), true, "ReadFiles");
        registry.FunctionTaskSlot(owner, "WriteText(path, text)", "Atomically replaces a file with text, creating parent folders.", async (arguments, cancellation) =>
        {
            await files.WriteBytes(ForWrite(arguments, 0, "Writing"), Encoding.UTF8.GetBytes(arguments.Text(1)), cancellation);
            return NullValue.Instance;
        }, true, "WriteFiles");
        registry.FunctionTaskSlot(owner, "AppendText(path, text)", "Appends text to a file, creating it and parent folders.", async (arguments, cancellation) =>
        {
            await files.AppendBytes(ForWrite(arguments, 0, "Appending to"), Encoding.UTF8.GetBytes(arguments.Text(1)), cancellation);
            return NullValue.Instance;
        }, true, "WriteFiles");
        registry.FunctionTaskSlot(owner, "WriteBytes(path, data)", "Atomically replaces a file with bytes (or text), creating parent folders.", async (arguments, cancellation) =>
        {
            await files.WriteBytes(ForWrite(arguments, 0, "Writing"), Payload(arguments, 1), cancellation);
            return NullValue.Instance;
        }, true, "WriteFiles");
        registry.FunctionTaskSlot(owner, "Exists(path)", "Whether the path exists.", async (arguments, _) => await files.Exists(ForRead(arguments, 0, "Inspecting")), true, "ReadFiles");
        registry.FunctionTaskSlot(owner, "IsFile(path)", "Whether the path is a file.", async (arguments, _) => await files.IsFile(ForRead(arguments, 0, "Inspecting")), true, "ReadFiles");
        registry.FunctionTaskSlot(owner, "IsDirectory(path)", "Whether the path is a directory.", async (arguments, _) => await files.IsDirectory(ForRead(arguments, 0, "Inspecting")), true, "ReadFiles");
        registry.FunctionTaskSlot(owner, "ListDirectory(path, recursive = false)", "Lists a directory as DirectoryEntry records sorted by path.", async (arguments, cancellation) =>
            ListValue.Of((await files.List(ForRead(arguments, 0, "Listing"), arguments.Condition(1), cancellation)).Select(Entry)), true, "ReadFiles");
        registry.FunctionTaskSlot(owner, "Glob(pattern, baseDirectory = null, includeDirectories = false)", "Absolute paths matching a glob pattern relative to a base folder.", async (arguments, cancellation) =>
        {
            string baseDirectory = arguments.IsNull(1) ? accessor.Current.WorkingDirectory : Resolve(arguments.Text(1));
            accessor.Current.Permissions.RequireRead(baseDirectory, "Searching");
            IReadOnlyList<string> matches = await files.Glob(arguments.Text(0), baseDirectory, arguments.Condition(2), cancellation);
            return ListValue.Of(matches.Select(path => (ScriptValue)path));
        }, true, "ReadFiles");
        registry.FunctionTaskSlot(owner, "GetInformation(path)", "One DirectoryEntry, or null when the path does not exist.", async (arguments, _) =>
            await files.Describe(ForRead(arguments, 0, "Inspecting")) is FileEntry entry ? Entry(entry) : NullValue.Instance, true, "ReadFiles");
        registry.FunctionTaskSlot(owner, "CreateDirectory(path)", "Creates a directory and its parents.", async (arguments, _) =>
        {
            await files.CreateDirectory(ForWrite(arguments, 0, "Creating"));
            return NullValue.Instance;
        }, true, "WriteFiles");
        registry.FunctionTaskSlot(owner, "Remove(path, recursive = false)", "Removes a file or directory.", async (arguments, _) =>
        {
            await files.Remove(ForWrite(arguments, 0, "Removing", false), arguments.Condition(1));
            return NullValue.Instance;
        }, true, "WriteFiles");
        registry.FunctionTaskSlot(owner, "MoveToTrash(path)", "Moves a file or directory to the desktop trash.", async (arguments, _) =>
        {
            await files.MoveToTrash(ForWrite(arguments, 0, "Trashing", false));
            return NullValue.Instance;
        }, true, "WriteFiles");
        registry.FunctionTaskSlot(owner, "Copy(source, destination, overwrite = false, exclude = [])", "Copies a file or folder.", async (arguments, cancellation) =>
        {
            string source = ForRead(arguments, 0, "Copying");
            string destination = ForWrite(arguments, 1, "Copying to");
            await files.Copy(source, destination, arguments.Condition(2), Excludes(arguments, 3), cancellation);
            return NullValue.Instance;
        }, true, "WriteFiles");
        registry.FunctionTaskSlot(owner, "Move(source, destination)", "Moves a file or folder.", async (arguments, _) =>
        {
            string source = ForWrite(arguments, 0, "Moving", false);
            string destination = ForWrite(arguments, 1, "Moving to");
            await files.Move(source, destination);
            return NullValue.Instance;
        }, true, "WriteFiles");
        registry.FunctionTaskSlot(owner, "CreateTemporaryDirectory()", "A new temporary directory, removed when the instance ends.", async (_, _) =>
        {
            accessor.Current.Permissions.Require("WriteFiles", "Creating a temporary directory");
            string path = await files.CreateTemporaryDirectory();
            accessor.Current.Resources.Track(new TemporaryDirectory(path));
            return path;
        }, true, "WriteFiles");
        registry.FunctionTaskSlot(owner, "Watch(path, recursive = false)", "A Stream of FileChange records, coalesced over 50 milliseconds.", (arguments, _) =>
        {
            IInstanceContext context = accessor.Current;
            string path = ForRead(arguments, 0, "Watching");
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
        }, false, "ReadFiles");
    }
}
