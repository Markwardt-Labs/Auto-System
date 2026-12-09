#pragma warning disable CA1416 // Unix file modes exist on Linux, the only platform the host layer runs on

namespace Markwardt.ControlScript;

/// <summary>
/// Writes each instance's log as lines of Json in <c>$XDG_STATE_HOME/ctrl/logs/&lt;instance&gt;.log</c> (mode <c>0600</c> in a <c>0700</c> folder), rotating a log that passes 10 MiB to <c>.log.1</c>.
/// </summary>
/// <param name="folders">The runtime folders.</param>
/// <param name="json">The Json format.</param>
internal sealed class FileLogSink(IRuntimeFolders folders, IJsonFormat json) : ILogSink
{
    private readonly long maximumBytes = 10L * 1024 * 1024;
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly Lock subscribersGate = new();
    private List<Action<LogEntry>> subscribers = [];
    private long lastSequence = DateTime.UtcNow.Ticks;

    private string LogDirectory => Path.Combine(folders.StateHome, "ctrl", "logs");

    private string Safe(string instance)
        => new([.. instance.Select(character => char.IsLetterOrDigit(character) || character is '.' or '_' or '-' ? character : '_')]);

    private string FileOf(string instance)
        => Path.Combine(LogDirectory, Safe(instance) + ".log");

    private string Encode(LogEntry entry)
    {
        MapValue map = new();
        map.Entries["time"] = new StringValue(entry.Time.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture));
        map.Entries["sequence"] = new IntegerValue(entry.Sequence);
        map.Entries["instance"] = new StringValue(entry.Instance);
        map.Entries["level"] = new StringValue(entry.Level.ToLowerInvariant());
        map.Entries["message"] = new StringValue(entry.Message);
        map.Entries["kind"] = entry.Kind is null ? NullValue.Instance : new StringValue(entry.Kind);
        map.Entries["file"] = entry.File is null ? NullValue.Instance : new StringValue(entry.File);
        map.Entries["line"] = entry.Line is int lineNumber ? new IntegerValue(lineNumber) : NullValue.Instance;
        map.Entries["column"] = entry.Column is int columnNumber ? new IntegerValue(columnNumber) : NullValue.Instance;
        map.Entries["stack"] = ListValue.Of(entry.StackTrace.Select(frame => (ScriptValue)frame));
        string data;
        try
        {
            data = json.Serialize(entry.Data ?? NullValue.Instance);
        }
        catch (ScriptException)
        {
            data = json.Serialize(new StringValue((entry.Data ?? NullValue.Instance).Describe()));
        }

        map.Entries["data"] = json.Parse(data);
        return json.Serialize(map);
    }

    private LogEntry? Decode(string text)
    {
        try
        {
            if (json.Parse(text) is not MapValue map)
            {
                return null;
            }

            return new LogEntry
            {
                Time = DateTimeOffset.Parse(map.Get("time").ToText(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal),
                Sequence = map.Get("sequence") is IntegerValue sequence ? sequence.Value : 0,
                Instance = map.Get("instance").ToText(),
                Level = char.ToUpperInvariant(map.Get("level").ToText()[0]) + map.Get("level").ToText()[1..],
                Message = map.Get("message").ToText(),
                Kind = map.Get("kind") is StringValue kind ? kind.Text : null,
                File = map.Get("file") is StringValue file ? file.Text : null,
                Line = map.Get("line") is IntegerValue line ? (int)line.Value : null,
                Column = map.Get("column") is IntegerValue column ? (int)column.Value : null,
                StackTrace = map.Get("stack") is ListValue stack ? [.. stack.Items.Select(frame => frame.ToText())] : [],
                Data = map.Get("data"),
            };
        }
        catch (Exception exception) when (exception is ScriptException or FormatException or IndexOutOfRangeException)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public async ValueTask Write(LogEntry entry, CancellationToken cancellation = default)
    {
        await gate.WaitAsync(cancellation);
        try
        {
            entry = entry with { Sequence = ++lastSequence };
            string line = Encode(entry) + "\n";
            try
            {
                string file = FileOf(entry.Instance);
                Directory.CreateDirectory(LogDirectory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
                if (File.Exists(file) && new FileInfo(file).Length + line.Length > maximumBytes)
                {
                    File.Move(file, file + ".1", true);
                }

                await using FileStream stream = new(file, new FileStreamOptions { Mode = FileMode.Append, Access = FileAccess.Write, Share = FileShare.ReadWrite, UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite });
                await stream.WriteAsync(Encoding.UTF8.GetBytes(line), cancellation);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
            }

            List<Action<LogEntry>> snapshot;
            lock (subscribersGate)
            {
                snapshot = subscribers;
            }

            foreach (Action<LogEntry> subscriber in snapshot)
            {
                subscriber(entry);
            }
        }
        finally
        {
            gate.Release();
        }
    }

    /// <inheritdoc />
    public IDisposable Subscribe(Action<LogEntry> handler)
    {
        lock (subscribersGate)
        {
            subscribers = [.. subscribers, handler];
        }

        return new Unsubscribe(() =>
        {
            lock (subscribersGate)
            {
                subscribers = [.. subscribers.Where(existing => existing != handler)];
            }
        });
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<LogEntry>> Read(string instance, int count, CancellationToken cancellation = default)
    {
        string file = FileOf(instance);
        List<string> lines = [];
        await gate.WaitAsync(cancellation);
        try
        {
            if (File.Exists(file + ".1") && count > 0)
            {
                lines.AddRange(await File.ReadAllLinesAsync(file + ".1", cancellation));
            }

            if (File.Exists(file))
            {
                lines.AddRange(await File.ReadAllLinesAsync(file, cancellation));
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
        finally
        {
            gate.Release();
        }

        return [.. lines.Select(Decode).OfType<LogEntry>().TakeLast(Math.Max(0, count))];
    }

    private sealed class Unsubscribe(Action action) : IDisposable
    {
        public void Dispose()
            => action();
    }
}
