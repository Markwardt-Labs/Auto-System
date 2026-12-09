namespace Markwardt.ControlScript.Tests;

internal sealed class FakeDbusSubscription : IDbusSubscription
{
    public Channel<DbusMessage> Messages { get; } = Channel.CreateUnbounded<DbusMessage>();

    public bool Disposed { get; private set; }

    public async ValueTask<DbusMessage?> Next(CancellationToken cancellation = default)
    {
        try
        {
            return await Messages.Reader.ReadAsync(cancellation);
        }
        catch (ChannelClosedException)
        {
            return null;
        }
    }

    public ValueTask DisposeAsync()
    {
        Disposed = true;
        Messages.Writer.TryComplete();
        return ValueTask.CompletedTask;
    }
}

internal sealed class FakeDbusTransport : IDbusTransport
{
    public List<(string Bus, DbusCall Call)> Calls { get; } = [];

    public List<(string Bus, DbusMatch Match)> Subscriptions { get; } = [];

    public Func<string, DbusCall, IReadOnlyList<DbusValue>> Handler { get; set; } = (_, _) => [];

    public FakeDbusSubscription Subscription { get; set; } = new();

    public ValueTask<IReadOnlyList<DbusValue>> Call(string bus, DbusCall call, CancellationToken cancellation = default)
    {
        cancellation.ThrowIfCancellationRequested();
        Calls.Add((bus, call));
        return ValueTask.FromResult(Handler(bus, call));
    }

    public ValueTask<IDbusSubscription> Subscribe(string bus, DbusMatch match, CancellationToken cancellation = default)
    {
        Subscriptions.Add((bus, match));
        return ValueTask.FromResult<IDbusSubscription>(Subscription);
    }

    public DbusCall Last => Calls[^1].Call;
}

internal sealed class FakeDesktopBackend : IDesktopBackend
{
    public FakeDesktopBackend(params string[] capabilities)
        => Capabilities = new HashSet<string>(capabilities, StringComparer.Ordinal);

    public List<string> Log { get; } = [];

    public List<DesktopWindowInfo> WindowList { get; } = [];

    public List<DesktopDisplayInfo> DisplayList { get; } = [];

    public DesktopCaptureRequest? LastCapture { get; private set; }

    public string CaptureFile { get; set; } = string.Empty;

    public List<Func<ValueTask>> Hotkeys { get; } = [];

    public int Unregistered { get; private set; }

    public string Name => "fake";

    public IReadOnlySet<string> Capabilities { get; }

    public string? Reason(string capability)
        => Capabilities.Contains(capability) ? null : $"fake lacks {capability}";

    public ValueTask<IReadOnlyList<DesktopDisplayInfo>> Displays(CancellationToken cancellation = default)
        => ValueTask.FromResult<IReadOnlyList<DesktopDisplayInfo>>(DisplayList);

    public ValueTask<IReadOnlyList<DesktopWindowInfo>> Windows(CancellationToken cancellation = default)
        => ValueTask.FromResult<IReadOnlyList<DesktopWindowInfo>>(WindowList);

    public ValueTask Focus(string window, CancellationToken cancellation = default)
        => Record($"focus {window}");

    public ValueTask Close(string window, CancellationToken cancellation = default)
        => Record($"close {window}");

    public ValueTask Minimize(string window, CancellationToken cancellation = default)
        => Record($"minimize {window}");

    public ValueTask Maximize(string window, CancellationToken cancellation = default)
        => Record($"maximize {window}");

    public ValueTask Restore(string window, CancellationToken cancellation = default)
        => Record($"restore {window}");

    public ValueTask Move(string window, int x, int y, int? width, int? height, CancellationToken cancellation = default)
        => Record($"move {window} {x} {y} {width?.ToString() ?? "-"} {height?.ToString() ?? "-"}");

    public ValueTask SendKey(string key, IReadOnlyList<string> modifiers, CancellationToken cancellation = default)
        => Record($"key {string.Join('+', modifiers.Append(key))}");

    public ValueTask TypeText(string text, CancellationToken cancellation = default)
        => Record($"type {text}");

    public ValueTask MovePointer(int x, int y, CancellationToken cancellation = default)
        => Record($"pointer {x} {y}");

    public ValueTask ClickPointer(string button, int count, CancellationToken cancellation = default)
        => Record($"click {button} {count}");

    public ValueTask ScrollPointer(int deltaX, int deltaY, CancellationToken cancellation = default)
        => Record($"scroll {deltaX} {deltaY}");

    public ValueTask<DesktopPoint> PointerPosition(CancellationToken cancellation = default)
        => ValueTask.FromResult(new DesktopPoint(7, 9));

    public ValueTask<string> Screenshot(DesktopCaptureRequest request, CancellationToken cancellation = default)
    {
        LastCapture = request;
        string file = CaptureFile.Length > 0 ? CaptureFile : Path.Combine(Path.GetTempPath(), $"fake-shot-{Guid.NewGuid():N}.png");
        File.WriteAllText(file, "png");
        return ValueTask.FromResult(file);
    }

    public ValueTask<IAsyncDisposable> RegisterHotkey(string key, IReadOnlyList<string> modifiers, Func<ValueTask> pressed, CancellationToken cancellation = default)
    {
        Log.Add($"hotkey {string.Join('+', modifiers.Append(key))}");
        Hotkeys.Add(pressed);
        return ValueTask.FromResult<IAsyncDisposable>(new Release(this));
    }

    private ValueTask Record(string entry)
    {
        Log.Add(entry);
        return ValueTask.CompletedTask;
    }

    private sealed class Release(FakeDesktopBackend owner) : IAsyncDisposable
    {
        public ValueTask DisposeAsync()
        {
            owner.Unregistered++;
            return ValueTask.CompletedTask;
        }
    }
}

internal sealed class FixedDesktopProvider(DesktopProfile profile) : IDesktopProvider
{
    public DesktopProfile Profile { get; } = profile;
}

internal static class DbusAssert
{
    public static void Same(DbusValue expected, DbusValue actual)
    {
        Assert.Equal(expected.Signature, actual.Signature);
        Assert.Equal(expected.Scalar, actual.Scalar);
        Assert.Equal(expected.Items.Count, actual.Items.Count);
        for (int index = 0; index < expected.Items.Count; index++)
        {
            Same(expected.Items[index], actual.Items[index]);
        }
    }
}

internal sealed class FakeDesktopTools : IDesktopTools
{
    public HashSet<string> Installed { get; } = new(StringComparer.Ordinal);

    public List<string> Runs { get; } = [];

    public Func<string, IReadOnlyList<string>, DesktopToolResult> Responder { get; set; } = (_, _) => new DesktopToolResult { ExitCode = 0 };

    public bool Has(string tool)
        => Installed.Contains(tool);

    public ValueTask<DesktopToolResult> Run(string tool, IReadOnlyList<string> arguments, CancellationToken cancellation = default)
    {
        Runs.Add(string.Join(' ', arguments.Prepend(tool)));
        return ValueTask.FromResult(Responder(tool, arguments));
    }
}

internal sealed class FixedDesktopProber : IDesktopProber
{
    public FixedDesktopProber(params string[] capabilities)
        => Capabilities = capabilities.Length == 0 ? ["ListWindows", "ControlWindows", "SendInput", "CaptureScreen", "GlobalHotkeys", "Accessibility", "TrayIcon", "Notifications", "Clipboard", "DoNotDisturb"] : capabilities;

    public IReadOnlyList<string> Capabilities { get; }

    public ValueTask<DesktopProfile> Probe(CancellationToken cancellation = default)
        => ValueTask.FromResult(new DesktopProfile
        {
            Session = new DesktopSession { Kind = "X11", Environment = "Other" },
            Backend = new FakeDesktopBackend(Capabilities.Where(capability => capability is "ListWindows" or "ControlWindows" or "SendInput" or "CaptureScreen" or "GlobalHotkeys").ToArray()),
            Capabilities = new HashSet<string>(Capabilities),
        });
}
