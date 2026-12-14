namespace Markwardt.ControlScript;

/// <summary>
/// Loads a program: reads the entry file and everything it imports into one snapshot, parses it, resolves the imports and hoists the definitions. No script code runs.
/// </summary>
internal interface IProgramLoader
{
    /// <summary>
    /// Loads a program.
    /// </summary>
    /// <param name="entryPath">The entry file, absolute or relative to the working directory.</param>
    /// <param name="options">What the program needs from its host.</param>
    /// <param name="cancellation">Cancels the load.</param>
    /// <returns>The program, ready for <see cref="IScriptProgram.Initialize"/>.</returns>
    /// <exception cref="ProgramLoadException">A file cannot be read or has syntax errors, an import cannot be resolved, imports form a cycle, or names collide.</exception>
    ValueTask<IScriptProgram> Load(string entryPath, ProgramLoadOptions options, CancellationToken cancellation = default);

    /// <summary>
    /// Creates loaders.
    /// </summary>
    interface IFactory
    {
        /// <summary>
        /// Creates a loader that reads files from disk and parses with the default parser.
        /// </summary>
        /// <param name="registry">The built-in registry.</param>
        /// <param name="operations">The operators and value-level operations.</param>
        /// <param name="paths">Resolves the working directory, the home directory and symbolic links.</param>
        /// <returns>The loader.</returns>
        IProgramLoader Create(IBuiltinRegistry registry, IValueOperations operations, IPathContext paths);
    }

    /// <summary>
    /// The default factory.
    /// </summary>
    sealed class Factory : IFactory
    {
        /// <inheritdoc />
        public IProgramLoader Create(IBuiltinRegistry registry, IValueOperations operations, IPathContext paths)
        {
            FileModuleSource source = new();
            return new ProgramLoader(source, new ISourceParser.Factory().Create(), registry, operations, new ImportResolver(source, paths), paths);
        }
    }
}

/// <summary>
/// The default loader.
/// </summary>
/// <param name="source">Reads module files.</param>
/// <param name="parser">Parses module text.</param>
/// <param name="registry">The built-in registry.</param>
/// <param name="operations">The operators and value-level operations.</param>
/// <param name="resolver">Resolves import paths.</param>
/// <param name="paths">Resolves the working directory and symbolic links.</param>
internal sealed class ProgramLoader(IModuleSource source, ISourceParser parser, IBuiltinRegistry registry, IValueOperations operations, IImportResolver resolver, IPathContext paths) : IProgramLoader
{
    /// <inheritdoc />
    public async ValueTask<IScriptProgram> Load(string entryPath, ProgramLoadOptions options, CancellationToken cancellation = default)
    {
        string entry = paths.ResolveSymbolicLinks(Path.GetFullPath(entryPath, paths.WorkingDirectory));
        ReadOnlyMemory<byte>? bytes = await source.Read(entry, cancellation) ?? throw new ProgramLoadException($"Cannot read the file '{entry}'");
        LoadState state = new();
        LoadedModule root;
        try
        {
            root = await LoadModule(entry, bytes.Value, state, options, cancellation);
        }
        catch (ProgramLoadException exception)
        {
            exception.Files = [.. state.Considered];
            throw;
        }

        ISecretMask secrets = options.SecretMask ?? new SecretMask();
        GlobalScope globals = new(registry, options.Reactive, secrets, options.Arguments);
        Evaluator evaluator = new(operations, registry, options.Reactive, new CallStack(), new TypeResolver(registry), secrets, options.StateStore, options.Handoff, options.Policies, options.Interrupt) { Compiles = options.Compiles };
        ModuleHoister hoister = new(evaluator);
        Dictionary<LoadedModule, ScriptModule> built = [];
        List<IScriptModule> modules = [];
        try
        {
            foreach (LoadedModule loaded in state.Order)
            {
                List<ModuleImport> imports = [.. loaded.Imports.Select(import => new ModuleImport { Syntax = import.Syntax, Module = built[import.Module] })];
                ScriptModule module = new(loaded.Snapshot, loaded.Syntax, new ScriptScope(globals), [.. imports.Select(import => import.Module).Distinct()], [.. imports.Where(import => import.Syntax.IsStyleRequest).Select(import => import.Module)]);
                hoister.Hoist(module, imports, ReferenceEquals(loaded, root));
                built[loaded] = module;
                modules.Add(module);
            }
        }
        catch (ProgramLoadException exception)
        {
            exception.Files = [.. state.Considered];
            throw;
        }

        return new ScriptProgram(built[root], modules, evaluator, globals, new CommandLineBinder(evaluator), options);
    }

    private async ValueTask<LoadedModule> LoadModule(string path, ReadOnlyMemory<byte> bytes, LoadState state, ProgramLoadOptions options, CancellationToken cancellation = default)
    {
        state.Considered.Add(path);
        ReadOnlySpan<byte> span = bytes.Span;
        ReadOnlySpan<byte> content = span.StartsWith(new byte[] { 0xEF, 0xBB, 0xBF }) ? span[3..] : span;
        string text = new UTF8Encoding(false).GetString(content);
        ModuleSnapshot snapshot = new() { Path = path, Hash = Convert.ToHexString(SHA256.HashData(span)).ToLowerInvariant(), Text = text };
        ParseResult parsed = parser.Parse(new SourceText(path, text), ParseMode.Module);
        if (parsed.HasErrors)
        {
            List<Diagnostic> errors = [.. parsed.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)];
            throw new ProgramLoadException($"{path} has {errors.Count} syntax error{(errors.Count == 1 ? string.Empty : "s")}:\n{string.Join('\n', errors.Select(error => error.ToString()))}", errors);
        }

        LoadedModule module = new(snapshot, (ModuleSyntax)parsed.Tree);
        state.Loaded[path] = module;
        state.Stack.Add(path);
        foreach (ImportSyntax import in module.Syntax.Statements.OfType<ImportSyntax>())
        {
            module.Imports.Add((import, await LoadImport(import, path, state, options, cancellation)));
        }

        state.Stack.RemoveAt(state.Stack.Count - 1);
        state.Order.Add(module);
        return module;
    }

    private async ValueTask<LoadedModule> LoadImport(ImportSyntax import, string importer, LoadState state, ProgramLoadOptions options, CancellationToken cancellation = default)
    {
        IReadOnlyList<string> candidates;
        try
        {
            candidates = await resolver.Candidates(import.Path, importer, options.LibraryDirectory, cancellation);
        }
        catch (ProgramLoadException exception)
        {
            throw new ProgramLoadException($"{import.Span}: {exception.Message}");
        }

        foreach (string candidate in candidates)
        {
            string path = paths.ResolveSymbolicLinks(candidate);
            if (state.Stack.Contains(path))
            {
                int start = state.Stack.IndexOf(path);
                throw new ProgramLoadException($"{import.Span}: Import cycle: {string.Join(" -> ", state.Stack.Skip(start).Append(path))}");
            }

            if (state.Loaded.TryGetValue(path, out LoadedModule? existing))
            {
                return existing;
            }

            ReadOnlyMemory<byte>? bytes = await source.Read(path, cancellation);
            if (bytes is not null)
            {
                return await LoadModule(path, bytes.Value, state, options, cancellation);
            }

            state.Considered.Add(path);
        }

        throw new ProgramLoadException($"{import.Span}: The import \"{import.Path}\" was not found; looked for {string.Join(", ", candidates)}");
    }
}
