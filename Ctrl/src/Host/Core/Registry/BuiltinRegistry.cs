namespace Markwardt.ControlScript;

/// <summary>
/// The registry of every built-in: the single source of truth for execution, <c>ctrl docs</c> and the analyzer's checks of names and named arguments.
/// </summary>
internal interface IBuiltinRegistry
{
    /// <summary>
    /// Gets every registered function and method.
    /// </summary>
    IReadOnlyList<BuiltinFunction> Functions { get; }

    /// <summary>
    /// Gets every registered property and constant.
    /// </summary>
    IReadOnlyList<BuiltinProperty> Properties { get; }

    /// <summary>
    /// Gets every registered enumeration.
    /// </summary>
    IReadOnlyList<EnumerationType> Enumerations { get; }

    /// <summary>
    /// Gets every registered built-in record type.
    /// </summary>
    IReadOnlyList<RecordType> Records { get; }

    /// <summary>
    /// Gets the namespaces: owners of functions or constants that are not methods or instance properties.
    /// </summary>
    IReadOnlyList<string> Namespaces { get; }

    /// <summary>
    /// Gets the names a script may not declare at top level: namespaces, global functions and built-in enumerations and records.
    /// </summary>
    IReadOnlyList<string> ProtectedNames { get; }

    /// <summary>
    /// Registers a function or method.
    /// </summary>
    /// <param name="function">The function.</param>
    void Register(BuiltinFunction function);

    /// <summary>
    /// Registers a property or constant.
    /// </summary>
    /// <param name="property">The property.</param>
    void Register(BuiltinProperty property);

    /// <summary>
    /// Registers an enumeration.
    /// </summary>
    /// <param name="enumeration">The enumeration.</param>
    void Register(EnumerationType enumeration);

    /// <summary>
    /// Registers a built-in record type.
    /// </summary>
    /// <param name="record">The record type.</param>
    void Register(RecordType record);

    /// <summary>
    /// Finds a global function (empty owner) or a namespace function.
    /// </summary>
    /// <param name="owner">The namespace, or an empty string for a global.</param>
    /// <param name="name">The function name.</param>
    /// <returns>The function, or <see langword="null" />.</returns>
    BuiltinFunction? FindFunction(string owner, string name);

    /// <summary>
    /// Finds a method of a type.
    /// </summary>
    /// <param name="typeName">The receiver's type name (<c>Text</c>, <c>List</c>, <c>Record</c>, ...).</param>
    /// <param name="name">The method name.</param>
    /// <returns>The method, or <see langword="null" />.</returns>
    BuiltinFunction? FindMethod(string typeName, string name);

    /// <summary>
    /// Finds a namespace constant such as <c>Math.Pi</c>.
    /// </summary>
    /// <param name="owner">The namespace.</param>
    /// <param name="name">The name.</param>
    /// <returns>The property, or <see langword="null" />.</returns>
    BuiltinProperty? FindProperty(string owner, string name);

    /// <summary>
    /// Finds a property of the values of a type, such as <c>String.Length</c>.
    /// </summary>
    /// <param name="typeName">The receiver's type name.</param>
    /// <param name="name">The name.</param>
    /// <returns>The property, or <see langword="null" />.</returns>
    BuiltinProperty? FindInstanceProperty(string typeName, string name);

    /// <summary>
    /// Finds a registered enumeration.
    /// </summary>
    /// <param name="name">The enumeration name.</param>
    /// <returns>The enumeration, or <see langword="null" />.</returns>
    EnumerationType? FindEnumeration(string name);

    /// <summary>
    /// Finds a registered built-in record type.
    /// </summary>
    /// <param name="name">The record name.</param>
    /// <returns>The record type, or <see langword="null" />.</returns>
    RecordType? FindRecord(string name);

    /// <summary>
    /// Suggests the nearest members of a namespace (functions and constants), or the globals when the owner is empty.
    /// </summary>
    /// <param name="owner">The namespace, or an empty string.</param>
    /// <param name="name">The misspelled name.</param>
    /// <returns>The nearest real names, best first.</returns>
    IReadOnlyList<string> SuggestMembers(string owner, string name);

    /// <summary>
    /// Suggests the nearest methods and properties of a type.
    /// </summary>
    /// <param name="typeName">The receiver's type name.</param>
    /// <param name="name">The misspelled name.</param>
    /// <returns>The nearest real names, best first.</returns>
    IReadOnlyList<string> SuggestInstanceMembers(string typeName, string name);

    /// <summary>
    /// Creates empty registries that already hold the built-in enumerations.
    /// </summary>
    interface IFactory
    {
        /// <summary>
        /// Creates a registry.
        /// </summary>
        /// <returns>The registry.</returns>
        IBuiltinRegistry Create();
    }

    /// <summary>
    /// The default factory.
    /// </summary>
    sealed class Factory : IFactory
    {
        /// <inheritdoc />
        public IBuiltinRegistry Create()
        {
            BuiltinRegistry registry = new();
            foreach (EnumerationType enumeration in BuiltinEnumerations.All)
            {
                registry.Register(enumeration);
            }

            foreach (RecordType record in BuiltinRecords.All)
            {
                registry.Register(record);
            }

            return registry;
        }
    }
}

/// <summary>
/// The default registry implementation.
/// </summary>
internal sealed class BuiltinRegistry : IBuiltinRegistry
{
    private readonly List<BuiltinFunction> functions = [];
    private readonly List<BuiltinProperty> properties = [];
    private readonly List<EnumerationType> enumerations = [];
    private readonly List<RecordType> records = [];
    private readonly Dictionary<(string Owner, string Name), BuiltinFunction> functionIndex = new();
    private readonly Dictionary<(string Owner, string Name), BuiltinFunction> methodIndex = new();
    private readonly Dictionary<(string Owner, string Name), BuiltinProperty> propertyIndex = new();
    private readonly Dictionary<(string Owner, string Name), BuiltinProperty> instancePropertyIndex = new();

    private IReadOnlyList<string>? namespaces;

    /// <inheritdoc />
    public IReadOnlyList<BuiltinFunction> Functions => functions;

    /// <inheritdoc />
    public IReadOnlyList<BuiltinProperty> Properties => properties;

    /// <inheritdoc />
    public IReadOnlyList<EnumerationType> Enumerations => enumerations;

    /// <inheritdoc />
    public IReadOnlyList<RecordType> Records => records;

    /// <inheritdoc />
    public IReadOnlyList<string> Namespaces => namespaces ??= [.. functions.Where(function => !function.IsMethod && function.Owner.Length > 0).Select(function => function.Owner)
        .Concat(properties.Where(property => property.IsStatic).Select(property => property.Owner)).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];

    /// <inheritdoc />
    public IReadOnlyList<string> ProtectedNames => [.. Namespaces
        .Concat(functions.Where(function => function.Owner.Length == 0).Select(function => function.Name))
        .Concat(enumerations.Select(enumeration => enumeration.Name))
        .Concat(records.Select(record => record.Name))
        .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];

    /// <inheritdoc />
    public void Register(BuiltinFunction function)
    {
        Dictionary<(string Owner, string Name), BuiltinFunction> index = function.IsMethod ? methodIndex : functionIndex;
        if (!index.TryAdd((function.Owner, function.Name), function))
        {
            throw new InvalidOperationException($"The built-in {function.QualifiedName} is registered twice");
        }

        functions.Add(function);
        namespaces = null;
    }

    /// <inheritdoc />
    public void Register(BuiltinProperty property)
    {
        Dictionary<(string Owner, string Name), BuiltinProperty> index = property.IsStatic ? propertyIndex : instancePropertyIndex;
        if (!index.TryAdd((property.Owner, property.Name), property))
        {
            throw new InvalidOperationException($"The built-in {property.QualifiedName} is registered twice");
        }

        properties.Add(property);
        namespaces = null;
    }

    /// <inheritdoc />
    public void Register(EnumerationType enumeration)
    {
        if (enumerations.Exists(existing => existing.Name == enumeration.Name))
        {
            throw new InvalidOperationException($"The enumeration {enumeration.Name} is registered twice");
        }

        enumerations.Add(enumeration);
    }

    /// <inheritdoc />
    public void Register(RecordType record)
    {
        if (records.Exists(existing => existing.Name == record.Name))
        {
            throw new InvalidOperationException($"The record {record.Name} is registered twice");
        }

        records.Add(record);
    }

    /// <inheritdoc />
    public BuiltinFunction? FindFunction(string owner, string name)
        => functionIndex.GetValueOrDefault((owner, name));

    /// <inheritdoc />
    public BuiltinFunction? FindMethod(string typeName, string name)
        => methodIndex.GetValueOrDefault((typeName, name));

    /// <inheritdoc />
    public BuiltinProperty? FindProperty(string owner, string name)
        => propertyIndex.GetValueOrDefault((owner, name));

    /// <inheritdoc />
    public BuiltinProperty? FindInstanceProperty(string typeName, string name)
        => instancePropertyIndex.GetValueOrDefault((typeName, name));

    /// <inheritdoc />
    public EnumerationType? FindEnumeration(string name)
        => enumerations.Find(enumeration => enumeration.Name == name);

    /// <inheritdoc />
    public RecordType? FindRecord(string name)
        => records.Find(record => record.Name == name);

    /// <inheritdoc />
    public IReadOnlyList<string> SuggestMembers(string owner, string name)
        => functions.Where(function => !function.IsMethod && function.Owner == owner).Select(function => function.Name)
            .Concat(properties.Where(property => property.IsStatic && property.Owner == owner).Select(property => property.Name)).Nearest(name);

    /// <inheritdoc />
    public IReadOnlyList<string> SuggestInstanceMembers(string typeName, string name)
        => functions.Where(function => function.IsMethod && function.Owner == typeName).Select(function => function.Name)
            .Concat(properties.Where(property => !property.IsStatic && property.Owner == typeName).Select(property => property.Name)).Nearest(name);
}

/// <summary>
/// Concise registration helpers used by the libraries.
/// </summary>
internal static class BuiltinRegistryExtensions
{
    private static BuiltinFunction Create(string owner, string signature, string summary, Func<BoundArguments, CancellationToken, ValueTask<ScriptValue>> body, bool isMethod, bool suspends, string? permission, Func<BoundArguments, Slot>? direct = null, Func<BoundArguments, CancellationToken, ValueTask<Slot>>? directTask = null)
    {
        (string name, IReadOnlyList<BuiltinParameter> parameters) = signature.ParseSignature();
        return new BuiltinFunction
        {
            Owner = owner,
            Name = name,
            Parameters = parameters,
            Summary = summary,
            Implementation = body,
            Direct = direct,
            DirectTask = directTask,
            IsMethod = isMethod,
            Suspends = suspends,
            Permission = permission,
        };
    }

    private static ValueTask<ScriptValue> Boxed(ValueTask<Slot> task)
        => task.IsCompletedSuccessfully ? new(task.GetAwaiter().GetResult().Value!) : Await(task);

    private static async ValueTask<ScriptValue> Await(ValueTask<Slot> task)
        => (await task).Value!;

    extension(IBuiltinRegistry registry)
    {
        /// <summary>
        /// Registers a synchronous global or namespace function.
        /// </summary>
        /// <param name="owner">The namespace, or an empty string for a global.</param>
        /// <param name="signature">The signature, such as <c>Split(separator = null, limit = null)</c>.</param>
        /// <param name="summary">The documentation summary.</param>
        /// <param name="body">The implementation.</param>
        /// <param name="permission">The permission it needs, if any.</param>
        public void Function(string owner, string signature, string summary, Func<BoundArguments, ScriptValue> body, string? permission = null)
            => registry.Register(Create(owner, signature, summary, (arguments, _) => ValueTask.FromResult(body(arguments)), false, false, permission, arguments => body(arguments)));

        /// <summary>
        /// Registers a synchronous global or namespace function that returns its result in a slot, so an integer, a number or a condition is never boxed.
        /// </summary>
        /// <param name="owner">The namespace, or an empty string for a global.</param>
        /// <param name="signature">The signature.</param>
        /// <param name="summary">The documentation summary.</param>
        /// <param name="body">The implementation.</param>
        /// <param name="permission">The permission it needs, if any.</param>
        public void FunctionSlot(string owner, string signature, string summary, Func<BoundArguments, Slot> body, string? permission = null)
            => registry.Register(Create(owner, signature, summary, (arguments, _) => ValueTask.FromResult(body(arguments).Value!), false, false, permission, body));

        /// <summary>
        /// Registers an asynchronous global or namespace function.
        /// </summary>
        /// <param name="owner">The namespace, or an empty string for a global.</param>
        /// <param name="signature">The signature.</param>
        /// <param name="summary">The documentation summary.</param>
        /// <param name="body">The implementation.</param>
        /// <param name="suspends">Whether a call is a suspension point.</param>
        /// <param name="permission">The permission it needs, if any.</param>
        public void FunctionTask(string owner, string signature, string summary, Func<BoundArguments, CancellationToken, ValueTask<ScriptValue>> body, bool suspends = false, string? permission = null)
            => registry.Register(Create(owner, signature, summary, body, false, suspends, permission));

        /// <summary>
        /// Registers an asynchronous global or namespace function that returns its result in a slot.
        /// </summary>
        /// <param name="owner">The namespace, or an empty string for a global.</param>
        /// <param name="signature">The signature.</param>
        /// <param name="summary">The documentation summary.</param>
        /// <param name="body">The implementation.</param>
        /// <param name="suspends">Whether a call is a suspension point.</param>
        /// <param name="permission">The permission it needs, if any.</param>
        public void FunctionTaskSlot(string owner, string signature, string summary, Func<BoundArguments, CancellationToken, ValueTask<Slot>> body, bool suspends = false, string? permission = null)
            => registry.Register(Create(owner, signature, summary, (arguments, cancellation) => Boxed(body(arguments, cancellation)), false, suspends, permission, null, body));

        /// <summary>
        /// Declares that global or namespace functions, registered before, keep no reference to their arguments once they return and never call back into a script, so that the bytecode machine may use one
        /// arguments object for call after call. A function that stores its arguments, captures them in something that outlives the call or calls a script must not be named here.
        /// </summary>
        /// <param name="owner">The namespace, or an empty string for a global.</param>
        /// <param name="names">The function names.</param>
        public void TransientFunctions(string owner, IReadOnlyList<string> names)
        {
            foreach (string name in names)
            {
                (registry.FindFunction(owner, name) ?? throw new InvalidOperationException($"There is no built-in function {name} to declare transient")).IsTransient = true;
            }
        }

        /// <summary>
        /// Declares that methods, registered before, keep no reference to their arguments once they return and never call back into a script, as <c>TransientFunctions</c> does for functions.
        /// </summary>
        /// <param name="type">The receiver's type name.</param>
        /// <param name="names">The method names.</param>
        public void TransientMethods(string type, IReadOnlyList<string> names)
        {
            foreach (string name in names)
            {
                (registry.FindMethod(type, name) ?? throw new InvalidOperationException($"There is no built-in method {name} of {type} to declare transient")).IsTransient = true;
            }
        }

        /// <summary>
        /// Registers a synchronous method.
        /// </summary>
        /// <param name="type">The receiver's type name.</param>
        /// <param name="signature">The signature.</param>
        /// <param name="summary">The documentation summary.</param>
        /// <param name="body">The implementation; the receiver is <see cref="BoundArguments.Receiver"/>.</param>
        public void Method(string type, string signature, string summary, Func<BoundArguments, ScriptValue> body)
            => registry.Register(Create(type, signature, summary, (arguments, _) => ValueTask.FromResult(body(arguments)), true, false, null, arguments => body(arguments)));

        /// <summary>
        /// Registers a synchronous method that returns its result in a slot, so an integer, a number or a condition is never boxed.
        /// </summary>
        /// <param name="type">The receiver's type name.</param>
        /// <param name="signature">The signature.</param>
        /// <param name="summary">The documentation summary.</param>
        /// <param name="body">The implementation; the receiver is <see cref="BoundArguments.Receiver"/>.</param>
        public void MethodSlot(string type, string signature, string summary, Func<BoundArguments, Slot> body)
            => registry.Register(Create(type, signature, summary, (arguments, _) => ValueTask.FromResult(body(arguments).Value!), true, false, null, body));

        /// <summary>
        /// Registers an asynchronous method (one that calls callbacks, which may suspend).
        /// </summary>
        /// <param name="type">The receiver's type name.</param>
        /// <param name="signature">The signature.</param>
        /// <param name="summary">The documentation summary.</param>
        /// <param name="body">The implementation.</param>
        public void MethodTask(string type, string signature, string summary, Func<BoundArguments, CancellationToken, ValueTask<ScriptValue>> body)
            => registry.Register(Create(type, signature, summary, body, true, false, null));

        /// <summary>
        /// Registers an asynchronous method that returns its result in a slot.
        /// </summary>
        /// <param name="type">The receiver's type name.</param>
        /// <param name="signature">The signature.</param>
        /// <param name="summary">The documentation summary.</param>
        /// <param name="body">The implementation.</param>
        public void MethodTaskSlot(string type, string signature, string summary, Func<BoundArguments, CancellationToken, ValueTask<Slot>> body)
            => registry.Register(Create(type, signature, summary, (arguments, cancellation) => Boxed(body(arguments, cancellation)), true, false, null, null, body));

        /// <summary>
        /// Registers a property of the values of a type.
        /// </summary>
        /// <param name="type">The receiver's type name.</param>
        /// <param name="name">The property name.</param>
        /// <param name="summary">The documentation summary.</param>
        /// <param name="getter">Reads the property from the value.</param>
        public void Property(string type, string name, string summary, Func<ScriptValue, Slot> getter)
            => registry.Register(new BuiltinProperty { Owner = type, Name = name, Summary = summary, Getter = value => getter(value!).Value!, SlotGetter = value => getter(value!) });

        /// <summary>
        /// Registers a constant of a namespace.
        /// </summary>
        /// <param name="owner">The namespace.</param>
        /// <param name="name">The constant name.</param>
        /// <param name="summary">The documentation summary.</param>
        /// <param name="value">The value.</param>
        public void Constant(string owner, string name, string summary, ScriptValue value)
            => registry.Register(new BuiltinProperty { Owner = owner, Name = name, Summary = summary, IsStatic = true, Getter = _ => value, SlotGetter = _ => Slot.From(value) });
    }
}
