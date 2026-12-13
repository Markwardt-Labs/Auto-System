namespace Markwardt.ControlScript;

/// <summary>
/// Declares everything a module defines before any of its code runs: imports, enumerations, records, functions, entities and the names of top-level variables, so top-level names can be used before their declaration.
/// </summary>
internal interface IModuleHoister
{
    /// <summary>
    /// Hoists a module.
    /// </summary>
    /// <param name="module">The module whose scope receives the names.</param>
    /// <param name="imports">The resolved imports of the module.</param>
    /// <param name="isEntry">Whether this is the entry module, the only one whose <c>application</c> applies.</param>
    /// <exception cref="ProgramLoadException">A name is declared twice, an import cannot be bound, or an enumeration or record is malformed.</exception>
    void Hoist(ScriptModule module, IReadOnlyList<ModuleImport> imports, bool isEntry);
}

/// <summary>
/// The default hoister.
/// </summary>
/// <param name="evaluator">Creates functions and resolves types.</param>
internal sealed class ModuleHoister(IEvaluator evaluator) : IModuleHoister
{
    private ProgramLoadException Failure(SourceSpan span, string message, string code = "E0401")
        => new($"{span}: {message}", [new Diagnostic { Code = code, Message = message, Span = span }]);

    private void Guard(SourceSpan span, Action action)
    {
        try
        {
            action();
        }
        catch (ScriptException exception)
        {
            throw Failure(span, exception.Message);
        }
    }

    private void Declare(ScriptModule module, Variable variable)
    {
        module.Scope.Add(variable);
        if (!variable.IsPrivate)
        {
            module.AddExport(variable);
        }
    }

    private Variable DeclareValue(ScriptModule module, string name, ScriptValue value, bool isPrivate)
    {
        Variable variable = new(name, VariableKind.Definition) { IsPrivate = isPrivate };
        variable.Initialize(value);
        Declare(module, variable);
        return variable;
    }

    private void CollectNames(PatternSyntax pattern, List<string> names)
    {
        switch (pattern)
        {
            case BindingPatternSyntax binding:
                names.Add(binding.Name);
                break;
            case RestPatternSyntax rest:
                names.Add(rest.Name);
                break;
            case ListPatternSyntax list:
                foreach (PatternSyntax item in list.Items)
                {
                    CollectNames(item, names);
                }

                break;
            case MapPatternSyntax map:
                CollectEntries(map.Entries, names);
                break;
            case RecordPatternSyntax record:
                CollectEntries(record.Entries, names);
                break;
            case AlternativesPatternSyntax alternatives when alternatives.Alternatives.Count > 0:
                CollectNames(alternatives.Alternatives[0], names);
                break;
        }
    }

    private void CollectEntries(IReadOnlyList<PatternEntrySyntax> entries, List<string> names)
    {
        foreach (PatternEntrySyntax entry in entries)
        {
            if (entry.Pattern is null || entry.IsRest)
            {
                names.Add(entry.Name);
            }
            else
            {
                CollectNames(entry.Pattern, names);
            }
        }
    }

    private void BindName(ScriptModule module, string name, Variable export)
    {
        if (module.Scope.FindLocal(name) is { Kind: VariableKind.Import } existing && ReferenceEquals(existing.Target, export))
        {
            return;
        }

        module.Scope.Add(new Variable(name, VariableKind.Import) { Target = export });
    }

    private void BindImport(ScriptModule module, ModuleImport import)
    {
        ImportSyntax syntax = import.Syntax;
        if (syntax.IsStyleRequest)
        {
            return;
        }

        if (syntax.Alias is not null)
        {
            Guard(syntax.Span, () => module.Scope.Declare(syntax.Alias, new ModuleValue(syntax.Alias, import.Module), VariableKind.Import));
            return;
        }

        if (syntax.Names.Count > 0)
        {
            foreach (ImportNameSyntax name in syntax.Names)
            {
                Variable? export = import.Module.FindExport(name.Name);
                if (export is null)
                {
                    bool isPrivate = import.Module.Scope.FindLocal(name.Name) is not null;
                    throw Failure(name.Span, isPrivate
                        ? $"'{name.Name}' is private to {Path.GetFileName(import.Module.Snapshot.Path)} and cannot be imported"
                        : $"{Path.GetFileName(import.Module.Snapshot.Path)} declares no '{name.Name}'.{import.Module.Exports.Select(candidate => candidate.Name).DidYouMean(name.Name)}");
                }

                Guard(name.Span, () => BindName(module, name.Alias ?? name.Name, export));
            }

            return;
        }

        foreach (Variable export in import.Module.Exports)
        {
            Guard(syntax.Span, () => BindName(module, export.Name, export));
        }
    }

    /// <inheritdoc />
    public void Hoist(ScriptModule module, IReadOnlyList<ModuleImport> imports, bool isEntry)
    {
        foreach (ModuleImport import in imports)
        {
            BindImport(module, import);
        }

        foreach (EnumerationSyntax enumeration in module.Syntax.Statements.OfType<EnumerationSyntax>())
        {
            Guard(enumeration.Span, () => HoistEnumeration(module, enumeration));
        }

        foreach (RecordSyntax record in module.Syntax.Statements.OfType<RecordSyntax>())
        {
            Guard(record.Span, () => HoistRecord(module, record));
        }

        bool hasApplication = false;
        foreach (StatementSyntax statement in module.Syntax.Statements)
        {
            if (statement is ApplicationSyntax application)
            {
                if (isEntry && hasApplication)
                {
                    throw Failure(application.Span, "A file has at most one application");
                }

                hasApplication = true;
                continue;
            }

            Guard(statement.Span, () => HoistStatement(module, statement));
        }
    }

    private void HoistEnumeration(ScriptModule module, EnumerationSyntax syntax)
    {
        EnumerationType type = evaluator.KeepEnumeration(module.Snapshot.Path, new(syntax.Name, syntax.Members.Select(member => new KeyValuePair<string, ScriptValue?>(member.Name, member.Value is null ? null : evaluator.EvaluateLiteral(member.Value)))));
        DeclareValue(module, syntax.Name, type, syntax.IsPrivate);
        module.AddDefinition(new EnumerationDefinition { Name = syntax.Name, ModulePath = module.Snapshot.Path, Scope = module.Scope, IsPrivate = syntax.IsPrivate, Documentation = syntax.Documentation, Span = syntax.Span, Syntax = syntax, Type = type });
    }

    private void HoistRecord(ScriptModule module, RecordSyntax syntax)
    {
        List<RecordField> fields = [];
        foreach (RecordFieldSyntax field in syntax.Fields)
        {
            ScriptType type = evaluator.ResolveType(field.Type, module.Scope);
            fields.Add(new RecordField
            {
                Name = field.Name,
                Type = type,
                IsKey = field.IsKey,
                Default = field.Default is null ? null : evaluator.CreateThunk(field.Default, module.Scope, type),
                FormerlyNames = field.FormerName is null ? [] : [field.FormerName],
                Summary = field.Documentation ?? string.Empty,
            });
        }

        RecordType record = new(syntax.Name, fields) { Declaration = $"{module.Snapshot.Path}::{syntax.Name}" };
        evaluator.RegisterRecord(record, syntax, module.Scope);
        DeclareValue(module, syntax.Name, record, syntax.IsPrivate);
        module.AddDefinition(new RecordDefinition { Name = syntax.Name, ModulePath = module.Snapshot.Path, Scope = module.Scope, IsPrivate = syntax.IsPrivate, Documentation = syntax.Documentation, Span = syntax.Span, Syntax = syntax, Type = record });
    }

    private void DeclareEntity(ScriptModule module, Definition definition)
    {
        if (definition.Name.Length > 0)
        {
            DeclareValue(module, definition.Name, new EntityValue(definition), definition.IsPrivate);
        }

        module.AddDefinition(definition);
    }

    private void HoistStatement(ScriptModule module, StatementSyntax statement)
    {
        string path = module.Snapshot.Path;
        IScriptScope scope = module.Scope;
        switch (statement)
        {
            case FunctionDeclarationSyntax function:
                ScriptFunction created = evaluator.CreateFunction(function, scope);
                DeclareValue(module, function.Name, new FunctionValue(created), function.IsPrivate);
                module.AddDefinition(new FunctionDefinition
                {
                    Name = function.Name,
                    ModulePath = path,
                    Scope = scope,
                    IsPrivate = function.IsPrivate,
                    Documentation = function.Documentation,
                    Span = function.Span,
                    Syntax = function,
                    Function = created,
                    IsExclusive = created.IsExclusive,
                    IsQueued = created.IsQueued,
                    DebounceDelay = created.DebounceDelay,
                });
                break;
            case WindowSyntax window:
                DeclareEntity(module, new WindowDefinition { Name = window.Name, ModulePath = path, Scope = scope, IsPrivate = window.IsPrivate, Documentation = window.Documentation, Span = window.Span, Syntax = window });
                break;
            case ComponentSyntax component:
                DeclareEntity(module, new ComponentDefinition { Name = component.Name, ModulePath = path, Scope = scope, IsPrivate = component.IsPrivate, Documentation = component.Documentation, Span = component.Span, Syntax = component });
                break;
            case StyleSyntax style:
                DeclareEntity(module, new StyleDefinition { Name = style.Name ?? string.Empty, ModulePath = path, Scope = scope, IsPrivate = style.IsPrivate, Documentation = style.Documentation, Span = style.Span, Syntax = style });
                break;
            case ThemeSyntax theme:
                DeclareEntity(module, new ThemeDefinition { Name = theme.Name, ModulePath = path, Scope = scope, IsPrivate = theme.IsPrivate, Documentation = theme.Documentation, Span = theme.Span, Syntax = theme });
                break;
            case TimerSyntax timer:
                DeclareEntity(module, new TimerDefinition { Name = timer.Name, ModulePath = path, Scope = scope, IsPrivate = timer.IsPrivate, Documentation = timer.Documentation, Span = timer.Span, Syntax = timer });
                break;
            case ServiceSyntax service:
                DeclareEntity(module, new ServiceDefinition { Name = service.Name, ModulePath = path, Scope = scope, IsPrivate = service.IsPrivate, Documentation = service.Documentation, Span = service.Span, Syntax = service });
                break;
            case TraySyntax tray:
                DeclareEntity(module, new TrayDefinition { Name = tray.Name, ModulePath = path, Scope = scope, IsPrivate = tray.IsPrivate, Documentation = tray.Documentation, Span = tray.Span, Syntax = tray });
                break;
            case TestSyntax test:
                DeclareEntity(module, new TestDefinition { Name = test.Name, ModulePath = path, Scope = scope, Documentation = test.Documentation, Span = test.Span, Syntax = test });
                break;
            case HandlerSyntax handler:
                module.AddDefinition(new HandlerDefinition { Name = handler.EventName, ModulePath = path, Scope = scope, Span = handler.Span, Syntax = handler });
                break;
            case EffectSyntax effect:
                module.AddDefinition(new EffectDefinition { Name = string.Empty, ModulePath = path, Scope = scope, Span = effect.Span, Syntax = effect });
                break;
            case VariableDeclarationSyntax declaration:
                List<string> names = [];
                CollectNames(declaration.Pattern, names);
                foreach (string name in names)
                {
                    Declare(module, new Variable(name, declaration.IsConstant ? VariableKind.Constant : VariableKind.Let) { IsPrivate = declaration.IsPrivate });
                }

                break;
            case StateDeclarationSyntax state:
                Variable stateVariable = new(state.Name, VariableKind.State) { IsPrivate = state.IsPrivate };
                Declare(module, stateVariable);
                module.AddDefinition(new StateDefinition { Name = state.Name, ModulePath = path, Scope = scope, IsPrivate = state.IsPrivate, Documentation = state.Documentation, Span = state.Span, Syntax = state, Variable = stateVariable });
                break;
            case DeriveDeclarationSyntax derive:
                Variable deriveVariable = new(derive.Name, VariableKind.Derive) { IsPrivate = derive.IsPrivate };
                Declare(module, deriveVariable);
                module.AddDefinition(new DeriveDefinition { Name = derive.Name, ModulePath = path, Scope = scope, IsPrivate = derive.IsPrivate, Documentation = derive.Documentation, Span = derive.Span, Syntax = derive, Variable = deriveVariable });
                break;
        }
    }
}
