namespace Markwardt.ControlScript;

/// <summary>
/// A loaded program: the modules of an entry file and everything it imports, parsed from one snapshot, with their definitions hoisted. It is also the single instance of those modules: <see cref="Initialize"/> runs the imports and top-level code once.
/// </summary>
internal interface IScriptProgram : IDisposable
{
    /// <summary>
    /// Gets the resolved absolute path of the entry file.
    /// </summary>
    string EntryPath { get; }

    /// <summary>
    /// Gets the entry module.
    /// </summary>
    IScriptModule Entry { get; }

    /// <summary>
    /// Gets every module in dependency order: imports before their importers, the entry last. Each carries the hash of its snapshot for the trust check.
    /// </summary>
    IReadOnlyList<IScriptModule> Modules { get; }

    /// <summary>
    /// Gets the modules whose top-level type styles apply to the whole instance, weakest first: starting at the entry, the modules a module requests with <c>import styles from</c> (in line order, each with its own requests first) come before the module itself, and a module counts once at the first place it is reached. The entry is last.
    /// </summary>
    IReadOnlyList<IScriptModule> StyleModules { get; }

    /// <summary>
    /// Gets every definition of every module, in module order.
    /// </summary>
    IReadOnlyList<Definition> Definitions { get; }

    /// <summary>
    /// Gets the <c>application</c> metadata of the entry file with every property evaluated, or <see langword="null" /> before <see cref="Initialize"/> or when the file declares none.
    /// </summary>
    ApplicationDefinition? Application { get; }

    /// <summary>
    /// Gets the evaluator, which later layers use to run entity bodies, handlers and expressions in the scope a definition carries.
    /// </summary>
    IEvaluator Evaluator { get; }

    /// <summary>
    /// Gets the root scope, where a runtime can define globals such as <c>thisWindow</c>.
    /// </summary>
    GlobalScope Globals { get; }

    /// <summary>
    /// Gets whether <see cref="Initialize"/> has run.
    /// </summary>
    bool IsInitialized { get; }

    /// <summary>
    /// Evaluates the <c>application</c> properties alone, so the host can read the permissions and the name before any other top-level code runs. <see cref="Initialize"/> does it when it has not happened yet.
    /// </summary>
    /// <param name="cancellation">Cancels the evaluation.</param>
    /// <returns>The metadata, or <see langword="null" /> when the entry file declares none.</returns>
    ValueTask<ApplicationDefinition?> EvaluateApplication(CancellationToken cancellation = default);

    /// <summary>
    /// Evaluates the application metadata, then runs the modules depth first: top-level <c>let</c>, <c>constant</c>, <c>state</c> and <c>derive</c> initializers and statements in file order, and finally creates the top-level effects. Calling it again does nothing. <c>Exit</c> surfaces as <see cref="ExitRequestedException"/>.
    /// </summary>
    /// <param name="cancellation">Cancels the run.</param>
    /// <returns>A task that completes when the top-level code has run.</returns>
    ValueTask Initialize(CancellationToken cancellation = default);

    /// <summary>
    /// Runs <c>Main</c> with the program arguments bound to its parameters (see <see cref="ICommandLineBinder"/>).
    /// </summary>
    /// <param name="cancellation">Cancels the run.</param>
    /// <returns>The outcome: exit code, result or usage text.</returns>
    ValueTask<MainResult> RunMain(CancellationToken cancellation = default);

    /// <summary>
    /// Finds a function declared at the top level of the entry module.
    /// </summary>
    /// <param name="name">The function name.</param>
    /// <returns>The function value, or <see langword="null" />.</returns>
    FunctionValue? FindFunction(string name);

    /// <summary>
    /// Calls a function declared at the top level of the entry module by name.
    /// </summary>
    /// <param name="name">The function name.</param>
    /// <param name="arguments">The arguments.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>The result.</returns>
    /// <exception cref="ScriptException">A <c>ReferenceError</c> when there is no such function.</exception>
    ValueTask<ScriptValue> CallFunction(string name, CallArguments arguments, CancellationToken cancellation = default);
}

/// <summary>
/// The default program.
/// </summary>
/// <param name="entry">The entry module.</param>
/// <param name="modules">Every module in dependency order.</param>
/// <param name="evaluator">The evaluator.</param>
/// <param name="globals">The root scope.</param>
/// <param name="binder">Binds command line arguments.</param>
/// <param name="options">The load options.</param>
internal sealed class ScriptProgram(IScriptModule entry, IReadOnlyList<IScriptModule> modules, IEvaluator evaluator, GlobalScope globals, ICommandLineBinder binder, ProgramLoadOptions options) : IScriptProgram
{
    private readonly List<IDisposable> effects = [];
    private readonly SemaphoreSlim initialization = new(1, 1);
    private IReadOnlyList<IScriptModule>? styleModules;

    /// <inheritdoc />
    public string EntryPath => Entry.Snapshot.Path;

    /// <inheritdoc />
    public IScriptModule Entry { get; } = entry;

    /// <inheritdoc />
    public IReadOnlyList<IScriptModule> Modules { get; } = modules;

    /// <inheritdoc />
    public IReadOnlyList<IScriptModule> StyleModules => styleModules ??= OrderStyles(Entry, new HashSet<IScriptModule>(ReferenceEqualityComparer.Instance), []);

    /// <inheritdoc />
    public IReadOnlyList<Definition> Definitions { get; } = [.. modules.SelectMany(module => module.Definitions)];

    /// <inheritdoc />
    public ApplicationDefinition? Application { get; private set; }

    /// <inheritdoc />
    public IEvaluator Evaluator { get; } = evaluator;

    /// <inheritdoc />
    public GlobalScope Globals { get; } = globals;

    /// <inheritdoc />
    public bool IsInitialized { get; private set; }

    /// <inheritdoc />
    public async ValueTask Initialize(CancellationToken cancellation = default)
    {
        await initialization.WaitAsync(cancellation);
        try
        {
            if (IsInitialized)
            {
                return;
            }

            await EvaluateApplication(cancellation);
            List<(EffectSyntax Effect, IScriptScope Scope)> pending = [];
            foreach (IScriptModule module in Modules)
            {
                List<StatementSyntax> runnable = [];
                foreach (StatementSyntax statement in module.Syntax.Statements)
                {
                    if (statement is EffectSyntax effect)
                    {
                        pending.Add((effect, module.Scope));
                    }
                    else
                    {
                        runnable.Add(statement);
                    }
                }

                await Evaluator.Execute(runnable, module.Scope, $"module {Path.GetFileName(module.Snapshot.Path)}", cancellation);
            }

            foreach ((EffectSyntax effect, IScriptScope scope) in pending)
            {
                effects.Add(Evaluator.CreateEffect(effect, scope));
            }

            IsInitialized = true;
        }
        finally
        {
            initialization.Release();
        }
    }

    /// <inheritdoc />
    public async ValueTask<ApplicationDefinition?> EvaluateApplication(CancellationToken cancellation = default)
    {
        if (Application is not null)
        {
            return Application;
        }

        ApplicationSyntax? syntax = Entry.Syntax.Statements.OfType<ApplicationSyntax>().FirstOrDefault();
        if (syntax is null)
        {
            return null;
        }

        Dictionary<string, ScriptValue> values = [];
        foreach (PropertyItemSyntax property in syntax.Properties)
        {
            ScriptType? expected = property.Name == "Permissions" ? ScriptType.ListOf(ScriptType.ForEnumeration(BuiltinEnumerations.Permission)) : null;
            values[property.Name] = await Evaluator.Evaluate(property.Value, Entry.Scope, expected, "application", cancellation);
        }

        Application = new ApplicationDefinition { Name = "application", ModulePath = EntryPath, Scope = Entry.Scope, Span = syntax.Span, Documentation = syntax.Documentation, Syntax = syntax, Values = values };
        return Application;
    }

    /// <inheritdoc />
    public async ValueTask<MainResult> RunMain(CancellationToken cancellation = default)
    {
        if (FindFunction("Main")?.Callable is not ScriptFunction main)
        {
            return new MainResult { Outcome = MainOutcome.NoMain };
        }

        ScriptValue?[]? bound = null;
        if (main.Parameters.Count > 0)
        {
            CommandLineBinding binding = binder.Bind(main, options.Arguments, options.ProgramName ?? Path.GetFileNameWithoutExtension(EntryPath));
            if (binding.IsHelp)
            {
                return new MainResult { Outcome = MainOutcome.Help, UsageText = binding.UsageText };
            }

            if (!binding.IsSuccess)
            {
                return new MainResult { Outcome = MainOutcome.UsageError, ExitCode = (int)((IntegerValue)BuiltinEnumerations.ExitCode.Member("UsageError").Value).Value, UsageText = binding.UsageText, ErrorMessage = binding.Error };
            }

            bound = binding.Values;
        }

        try
        {
            ScriptValue result = bound is null ? await main.Invoke(CallArguments.Empty, cancellation) : await main.InvokeBound(bound, cancellation);
            switch (result)
            {
                case IntegerValue code:
                    return code.Value is >= 0 and <= 255
                        ? new MainResult { Outcome = MainOutcome.Completed, ExitCode = (int)code.Value }
                        : throw ScriptException.ValueError($"The exit code returned by Main is from 0 to 255 but is {code.Value}");
                case EnumerationMember { Value: IntegerValue member } when ReferenceEquals(((EnumerationMember)result).Type, BuiltinEnumerations.ExitCode):
                    return new MainResult { Outcome = MainOutcome.Completed, ExitCode = (int)member.Value };
                default:
                    return new MainResult { Outcome = MainOutcome.Completed, Result = result };
            }
        }
        catch (ExitRequestedException exit)
        {
            return new MainResult { Outcome = MainOutcome.ExitRequested, ExitCode = exit.Code };
        }
    }

    /// <inheritdoc />
    public FunctionValue? FindFunction(string name)
        => Entry.Scope.FindLocal(name) is { IsInitialized: true } variable && variable.Read() is FunctionValue { Callable: ScriptFunction } function ? function : null;

    /// <inheritdoc />
    public ValueTask<ScriptValue> CallFunction(string name, CallArguments arguments, CancellationToken cancellation = default)
        => FindFunction(name) is FunctionValue function
            ? function.Callable.Invoke(arguments, cancellation)
            : throw ScriptException.ReferenceError($"The program declares no function '{name}'.{Entry.Exports.Select(export => export.Name).DidYouMean(name)}");

    private List<IScriptModule> OrderStyles(IScriptModule module, HashSet<IScriptModule> reached, List<IScriptModule> ordered)
    {
        if (reached.Add(module))
        {
            foreach (IScriptModule requested in module.StyleRequests)
            {
                OrderStyles(requested, reached, ordered);
            }

            ordered.Add(module);
        }

        return ordered;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (IDisposable effect in effects)
        {
            effect.Dispose();
        }

        effects.Clear();
        initialization.Dispose();
    }
}
