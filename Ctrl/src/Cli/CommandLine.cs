namespace Markwardt.ControlScript;

/// <summary>
/// Parses a <c>ctrl</c> command line and dispatches it to a command.
/// </summary>
internal interface ICommandLine
{
    /// <summary>
    /// Runs a command line.
    /// </summary>
    /// <param name="arguments">The arguments after the program name.</param>
    /// <param name="streams">The standard streams.</param>
    /// <param name="cancellation">Cancelled on interruption.</param>
    /// <returns>The process exit code.</returns>
    ValueTask<int> Run(IReadOnlyList<string> arguments, CommandStreams streams, CancellationToken cancellation = default);

    /// <summary>
    /// Creates command lines.
    /// </summary>
    internal interface IFactory
    {
        /// <summary>
        /// Creates a command line wired to the real services.
        /// </summary>
        /// <param name="version">The product version.</param>
        /// <param name="environment">The process environment, or null for the real one.</param>
        /// <param name="overrides">Replacements for shared services, or null.</param>
        /// <returns>The command line.</returns>
        ICommandLine Create(string version, ICommandEnvironment? environment = null, CliServiceOverrides? overrides = null);
    }

    /// <inheritdoc />
    internal sealed class Factory : IFactory
    {
        /// <inheritdoc />
        public ICommandLine Create(string version, ICommandEnvironment? environment = null, CliServiceOverrides? overrides = null)
        {
            ICommandEnvironment resolved = environment ?? new ProcessEnvironment();
            ICliServices services = new CliServices(resolved, overrides);
            IArgumentParser parser = new ArgumentParser();
            List<ICommand> commands =
            [
                new CheckCommand(services),
                new FixCommand(services),
                new FmtCommand(services),
                new OutlineCommand(services),
                new ShowCommand(services),
                new UsagesCommand(services),
                new RenameCommand(services),
                new EditCommand(services),
                new DocsCommand(services),
                new RunCommand(services),
                new EvalCommand(services),
                new CallCommand(services),
                new PsCommand(services),
                new StopCommand(services),
                new ReloadCommand(services),
                new LogsCommand(services),
                new InspectCommand(services),
                new ScreenshotCommand(services),
                new InputCommand(services),
                new TestCommand(services),
                new TrustCommand(services),
                new DaemonCommand(services, version),
                new ShutdownCommand(services),
                new StorageCommand(services),
                new StoreCommand(services),
                new VersionCommand(version),
            ];
            HelpCommand help = new(() => commands, parser);
            commands.Add(help);
            return new CommandLine(commands, new ForegroundCommand(services), help, parser, resolved, services, version);
        }
    }
}

/// <inheritdoc />
internal sealed class CommandLine(IReadOnlyList<ICommand> commands, ICommand foreground, HelpCommand help, IArgumentParser parser, ICommandEnvironment environment, ICliServices services, string version) : ICommandLine
{
    private readonly string[] leadingValueFlags = ["--runtime", "--format", "--allow", "--timeout", "--name", "--filter", "--instance", "--window", "--search", "--output", "--count", "--after", "--before", "--text"];

    /// <inheritdoc />
    public async ValueTask<int> Run(IReadOnlyList<string> arguments, CommandStreams streams, CancellationToken cancellation = default)
    {
        try
        {
            return await Dispatch(arguments, streams, cancellation);
        }
        finally
        {
            await services.DisposeAsync();
        }
    }

    private async ValueTask<int> Dispatch(IReadOnlyList<string> arguments, CommandStreams streams, CancellationToken cancellation = default)
    {
        if (arguments.Count == 0)
        {
            streams.Output.Write(help.Overview(commands));
            return (int)ExitCode.Success;
        }

        int index = 0;
        while (index < arguments.Count && arguments[index].StartsWith('-') && arguments[index].Length > 1 && arguments[index] != "--")
        {
            string flag = arguments[index];
            if (flag is "--version" or "-V")
            {
                streams.Output.WriteLine(version);
                return (int)ExitCode.Success;
            }

            if (flag is "--help" or "-h")
            {
                streams.Output.Write(help.Overview(commands));
                return (int)ExitCode.Success;
            }

            index += leadingValueFlags.Contains(flag) ? 2 : 1;
        }

        if (index >= arguments.Count)
        {
            streams.Error.WriteLine("ctrl: missing command or file");
            streams.Error.Write(help.Overview(commands));
            return (int)ExitCode.Usage;
        }

        string word = arguments[index];
        ICommand? command = commands.FirstOrDefault(candidate => candidate.Spec.Name == word);
        List<string> tokens = [.. arguments.Take(index)];
        if (command is not null)
        {
            tokens.AddRange(arguments.Skip(index + 1));
        }
        else if (LooksLikeFile(word))
        {
            command = foreground;
            tokens.AddRange(arguments.Skip(index));
        }
        else
        {
            streams.Error.WriteLine($"ctrl: unknown command '{word}'");
            streams.Error.Write(help.Overview(commands));
            return (int)ExitCode.Usage;
        }

        return await Execute(command, tokens, streams, cancellation);
    }

    private bool LooksLikeFile(string word)
        => word.EndsWith(".ctrl", StringComparison.Ordinal) || word.Contains('/', StringComparison.Ordinal) || File.Exists(Path.GetFullPath(word, environment.WorkingDirectory));

    private async ValueTask<int> Execute(ICommand command, IReadOnlyList<string> tokens, CommandStreams streams, CancellationToken cancellation = default)
    {
        try
        {
            if (AsksForHelp(command, tokens))
            {
                streams.Output.WriteLine($"ctrl {command.Spec.Usage}");
                streams.Output.WriteLine(command.Spec.Summary);
                foreach (FlagSpec flag in command.Spec.Flags.Concat(parser.GlobalFlags))
                {
                    streams.Output.WriteLine($"  --{flag.Name}{(flag.TakesValue ? " <value>" : string.Empty)}  {flag.Description}");
                }

                return (int)ExitCode.Success;
            }

            ParsedCommand parsed = parser.Parse(command.Spec, tokens);
            GlobalOptions options = Options(parsed);
            CommandInvocation invocation = new()
            {
                Arguments = parsed,
                Options = options,
                Format = options.Format ?? (streams.OutputIsTerminal ? OutputFormat.Human : OutputFormat.Compact),
                Streams = streams,
                WorkingDirectory = environment.WorkingDirectory,
            };
            return await command.Run(invocation, cancellation);
        }
        catch (UsageException failure)
        {
            streams.Error.WriteLine($"ctrl: {failure.Message}");
            if (failure.Usage is not null)
            {
                streams.Error.WriteLine($"usage: ctrl {failure.Usage}");
            }

            return (int)ExitCode.Usage;
        }
        catch (RuntimeUnreachableException failure)
        {
            streams.Error.WriteLine($"ctrl: {failure.Message}");
            return (int)ExitCode.Unreachable;
        }
        catch (IpcException failure)
        {
            streams.Error.WriteLine($"ctrl: {(failure.Transport ? failure.Message : failure.Message.Untrusted())}");
            return failure.Transport ? (int)ExitCode.Unreachable : failure.Kind == "PermissionError" ? (int)ExitCode.Declined : failure.Code == IpcErrorCode.InvalidParams ? (int)ExitCode.Usage : (int)ExitCode.Failure;
        }
        catch (ScriptException failure)
        {
            streams.Error.WriteLine($"ctrl: {failure.Message.Untrusted()}");
            return (int)ExitCode.Failure;
        }
        catch (OperationCanceledException)
        {
            return 130;
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            streams.Error.WriteLine($"ctrl: {failure.Message}");
            return (int)ExitCode.Failure;
        }
    }

    private bool AsksForHelp(ICommand command, IReadOnlyList<string> tokens)
    {
        foreach (string token in tokens)
        {
            if (token is "--help" or "-h")
            {
                return true;
            }

            if (command.Spec.PassThroughAfterFirst && !token.StartsWith('-'))
            {
                return false;
            }
        }

        return false;
    }

    private GlobalOptions Options(ParsedCommand parsed)
    {
        string runtime = parsed.Value("runtime") ?? environment.Variable("CTRL_RUNTIME") ?? "default";
        if (!services.Locations.IsValidName(runtime))
        {
            throw new UsageException($"'{runtime}' is not a valid runtime name; use lowercase letters, digits and '-', at most 32 characters");
        }

        string? format = parsed.Has("json") ? "json" : parsed.Value("format") ?? environment.Variable("CTRL_FORMAT");
        OutputFormat? resolved = null;
        if (format is not null)
        {
            resolved = Enum.TryParse(format, true, out OutputFormat value) && Enum.IsDefined(value) ? value : throw new UsageException($"'{format}' is not an output format; use human, compact or json");
        }

        return new() { Runtime = runtime, Format = resolved, SharedStorage = parsed.Has("shared-storage") };
    }
}
