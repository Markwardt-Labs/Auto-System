namespace Markwardt.ControlScript;

/// <summary>
/// A name bound in a scope. Closures capture the variable itself, so every holder sees assignments.
/// </summary>
/// <param name="name">The declared name.</param>
/// <param name="kind">What the name was declared as.</param>
/// <param name="type">The annotation checked on every assignment, or <see langword="null" />.</param>
internal sealed class Variable(string name, VariableKind kind, ScriptType? type = null)
{
    private Slot slot;
    private List<WeakReference<Variable>>? superseded;

    /// <summary>
    /// Gets the declared name.
    /// </summary>
    public string Name { get; } = name;

    /// <summary>
    /// Gets what the name was declared as.
    /// </summary>
    public VariableKind Kind { get; } = kind;

    /// <summary>
    /// Gets the annotation checked on assignment.
    /// </summary>
    public ScriptType? Type { get; set; } = type;

    /// <summary>
    /// Gets whether other modules may not import the name.
    /// </summary>
    public bool IsPrivate { get; init; }

    /// <summary>
    /// Gets whether the value of the state is masked in dumps and logs.
    /// </summary>
    public bool IsSecret { get; set; }

    /// <summary>
    /// Gets the variable an import refers to, or <see langword="null" />.
    /// </summary>
    public Variable? Target { get; set; }

    /// <summary>
    /// Gets the reactive cell of a state.
    /// </summary>
    public IStateCell? State { get; private set; }

    /// <summary>
    /// Gets the reactive cell of a derived value.
    /// </summary>
    public IDerivedCell? Derived { get; private set; }

    /// <summary>
    /// Gets whether the variable has a value (a hoisted top-level name has none until its declaration runs).
    /// </summary>
    public bool IsInitialized => Target?.IsInitialized ?? (State is not null || Derived is not null || !slot.IsEmpty);

    /// <summary>
    /// Reads the current value.
    /// </summary>
    /// <returns>The value.</returns>
    /// <exception cref="ScriptException">A <c>ReferenceError</c> when the declaration has not run yet.</exception>
    public ScriptValue Read()
        => ReadSlot().Value!;

    /// <summary>
    /// Reads the current value without boxing an integer, a number or a condition.
    /// </summary>
    /// <returns>The value.</returns>
    /// <exception cref="ScriptException">A <c>ReferenceError</c> when the declaration has not run yet.</exception>
    public Slot ReadSlot()
    {
        if (Target is not null)
        {
            return Target.ReadSlot();
        }

        if (State is not null)
        {
            return State.ReadSlot();
        }

        if (Derived is not null)
        {
            return Derived.ReadSlot();
        }

        return slot.IsEmpty ? throw ScriptException.ReferenceError($"'{Name}' is read before its declaration has run") : slot;
    }

    /// <summary>
    /// Makes this variable stand for the one that declares the same name after a hot reload, so that code still running here reads and writes that one. Variables that stood for this one move on with it.
    /// </summary>
    /// <param name="newer">The variable of the new program.</param>
    public void Supersede(Variable newer)
    {
        List<WeakReference<Variable>> moved = newer.superseded ??= [];
        foreach (WeakReference<Variable> reference in superseded ?? [])
        {
            if (reference.TryGetTarget(out Variable? earlier))
            {
                earlier.Target = newer;
                moved.Add(reference);
            }
        }

        // Held weakly: the newest program must not keep every earlier one alive.
        moved.Add(new(this));
        superseded = null;
        Target = newer;
    }

    /// <summary>
    /// Gives a hoisted or new variable its first value.
    /// </summary>
    /// <param name="initial">The value, already checked against the annotation.</param>
    public void Initialize(ScriptValue initial)
        => slot = Slot.From(initial);

    /// <summary>
    /// Gives a hoisted or new variable its first value, held without boxing.
    /// </summary>
    /// <param name="initial">The value, already checked against the annotation.</param>
    public void Initialize(Slot initial)
        => slot = initial;

    /// <summary>
    /// Attaches the reactive cell of a state.
    /// </summary>
    /// <param name="cell">The cell.</param>
    public void Attach(IStateCell cell)
        => State = cell;

    /// <summary>
    /// Attaches the reactive cell of a derived value.
    /// </summary>
    /// <param name="cell">The cell.</param>
    public void Attach(IDerivedCell cell)
        => Derived = cell;

    /// <summary>
    /// Assigns a new value, checking mutability and the annotation.
    /// </summary>
    /// <param name="newValue">The value.</param>
    /// <exception cref="ScriptException">A <c>ReferenceError</c> for a constant, derived or imported name, a <c>TypeError</c> for a value that violates the annotation.</exception>
    public void Assign(ScriptValue newValue)
        => Assign(Slot.From(newValue));

    /// <summary>
    /// Assigns a new value held in a slot, checking mutability and the annotation.
    /// </summary>
    /// <param name="newValue">The value.</param>
    /// <exception cref="ScriptException">A <c>ReferenceError</c> for a constant, derived or imported name, a <c>TypeError</c> for a value that violates the annotation.</exception>
    public void Assign(Slot newValue)
    {
        switch (Kind)
        {
            case VariableKind.Constant:
                throw ScriptException.ReferenceError($"Cannot assign to the constant '{Name}'");
            case VariableKind.Derive:
                throw ScriptException.ReferenceError($"Cannot assign to the derived value '{Name}'");
            case VariableKind.Definition:
                throw ScriptException.ReferenceError($"Cannot assign to '{Name}', it is a declaration");
            case VariableKind.Import:
                throw ScriptException.ReferenceError($"Cannot assign to the imported name '{Name}'");
        }

        if (Target is not null)
        {
            Target.Assign(newValue);
            return;
        }

        if (!IsInitialized)
        {
            throw ScriptException.ReferenceError($"'{Name}' is assigned before its declaration has run");
        }

        Slot checkedValue = Type is null ? newValue : Type.Coerce(newValue);
        if (State is not null)
        {
            State.AssignSlot(checkedValue);
            return;
        }

        slot = checkedValue;
    }
}
