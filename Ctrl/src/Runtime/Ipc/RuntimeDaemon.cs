namespace Markwardt.ControlScript;

/// <summary>
/// The runtime process: composes the runtime, serves the socket until a shutdown or a signal, then stops every instance.
/// </summary>
internal interface IRuntimeDaemon
{
    /// <summary>
    /// Runs the runtime to its end.
    /// </summary>
    /// <param name="options">The runtime name and mode.</param>
    /// <param name="cancellation">Cancelled to stop the runtime, as a signal does.</param>
    /// <returns>The process exit code.</returns>
    ValueTask<int> Run(RuntimeHostOptions options, CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class RuntimeDaemon(IRuntimeHostFactory hosts, IRuntimeLocations locations, IProcessHardening hardening, TextWriter error, string version) : IRuntimeDaemon
{
    /// <inheritdoc />
    public async ValueTask<int> Run(RuntimeHostOptions options, CancellationToken cancellation = default)
    {
        string socketPath;
        try
        {
            socketPath = locations.SocketPath(options.RuntimeName);
        }
        catch (InvalidOperationException exception)
        {
            await error.WriteLineAsync(exception.Message);
            return (int)ExitCode.Unreachable;
        }

        hardening.Apply();
        await using IRuntimeHost host = hosts.Create(options);
        IRuntimeLifetime lifetime = new RuntimeLifetime();
        IIpcMethodTable table = new IpcMethodTable();
        foreach (IIpcMethodGroup group in Groups(options, host, lifetime))
        {
            group.Register(table);
        }

        IIpcWire wire = new IpcWire();
        await using IpcServer server = new(table, new RemoteControlPolicy(options.Headless, await RemoteControlEnabled()), new PeerCredentials(), wire, new IpcLimits());
        try
        {
            server.Start(socketPath);
        }
        catch (Exception exception) when (exception is InvalidOperationException or SocketException or IOException)
        {
            await error.WriteLineAsync($"The runtime '{options.RuntimeName}' could not listen on {socketPath}: {exception.Message}");
            return (int)ExitCode.Failure;
        }

        using CancellationTokenRegistration registration = cancellation.Register(lifetime.RequestStop);
        await lifetime.StopRequested;
        await Task.Delay(100, CancellationToken.None);
        await server.Stop(CancellationToken.None);
        return (int)ExitCode.Success;
    }

    private IEnumerable<IIpcMethodGroup> Groups(RuntimeHostOptions options, IRuntimeHost host, IRuntimeLifetime lifetime)
    {
        IScriptChecker checker = new ScriptChecker(host.Tooling, locations);
        yield return new HelloMethods(new IpcLimits(), version, options.RuntimeName, options.Headless);
        yield return new ToolingMethods(host.Tooling, checker, host.Encoder);
        yield return new InstanceMethods(host.Gateway, lifetime, host.Encoder);
        yield return new ExecMethods(new ProgramRunner(host.Manager, host.Host.Log, host.Tooling, new TextFiles()), options.Headless);
        yield return new LogMethods(host.Gateway, host.Encoder);
        yield return new UiMethods(host.Gateway, new UiInputParser());
        yield return new StoreMethods(host.Store);
    }

    private async ValueTask<bool> RemoteControlEnabled()
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(await File.ReadAllTextAsync(locations.ConfigurationFile));
            return document.RootElement.TryGetProperty("remoteControl", out JsonElement value) && value.ValueKind == JsonValueKind.True;
        }
        catch (Exception exception) when (exception is IOException or JsonException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
