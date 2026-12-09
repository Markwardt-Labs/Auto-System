namespace Markwardt.ControlScript;

/// <summary>
/// A type known to the analyzer. Types are inferred conservatively: whatever cannot be proven is <see cref="Unknown" />, which accepts and is accepted by everything.
/// </summary>
internal sealed class StaticType
{
    /// <summary>
    /// The unknown type.
    /// </summary>
    public static readonly StaticType Unknown = new(StaticTypeKind.Unknown);

    /// <summary>
    /// The null type.
    /// </summary>
    public static readonly StaticType Null = new(StaticTypeKind.Null);

    /// <summary>
    /// The Boolean type.
    /// </summary>
    public static readonly StaticType Boolean = new(StaticTypeKind.Boolean);

    /// <summary>
    /// The integer type.
    /// </summary>
    public static readonly StaticType Integer = new(StaticTypeKind.Integer);

    /// <summary>
    /// The float type.
    /// </summary>
    public static readonly StaticType Float = new(StaticTypeKind.Float);

    /// <summary>
    /// The string type.
    /// </summary>
    public static readonly StaticType String = new(StaticTypeKind.String);

    /// <summary>
    /// The color type.
    /// </summary>
    public static readonly StaticType Color = new(StaticTypeKind.Color);

    /// <summary>
    /// The duration type.
    /// </summary>
    public static readonly StaticType Duration = new(StaticTypeKind.Duration);

    /// <summary>
    /// The percent type.
    /// </summary>
    public static readonly StaticType Percent = new(StaticTypeKind.Percent);

    /// <summary>
    /// The set type.
    /// </summary>
    public static readonly StaticType Set = new(StaticTypeKind.Set);

    /// <summary>
    /// The bytes type.
    /// </summary>
    public static readonly StaticType Bytes = new(StaticTypeKind.Bytes);

    /// <summary>
    /// The range type.
    /// </summary>
    public static readonly StaticType Range = new(StaticTypeKind.Range);

    /// <summary>
    /// The function type.
    /// </summary>
    public static readonly StaticType Function = new(StaticTypeKind.Function);

    /// <summary>
    /// The command type.
    /// </summary>
    public static readonly StaticType Command = new(StaticTypeKind.Command);

    /// <summary>
    /// The error type.
    /// </summary>
    public static readonly StaticType Error = new(StaticTypeKind.Error);

    /// <summary>
    /// The number type, an integer or a float.
    /// </summary>
    public static readonly StaticType Number = Union(Integer, Float);

    /// <summary>
    /// Creates a list type.
    /// </summary>
    /// <param name="element">The element type.</param>
    /// <returns>The type.</returns>
    public static StaticType ListOf(StaticType element)
        => new(StaticTypeKind.List, arguments: [element]);

    /// <summary>
    /// Creates a map type.
    /// </summary>
    /// <param name="value">The value type.</param>
    /// <returns>The type.</returns>
    public static StaticType MapOf(StaticType value)
        => new(StaticTypeKind.Map, arguments: [value]);

    /// <summary>
    /// Creates the type of a function whose parameters are known.
    /// </summary>
    /// <param name="shape">How the function is called.</param>
    /// <returns>The type.</returns>
    public static StaticType FunctionOf(FunctionShape shape)
        => new(StaticTypeKind.Function) { Shape = shape };

    /// <summary>
    /// Creates the type of the members of an enumeration.
    /// </summary>
    /// <param name="name">The enumeration name.</param>
    /// <param name="declaration">The symbol of an enumeration the script declares, which may not be visible by name where the type is used.</param>
    /// <returns>The type.</returns>
    public static StaticType EnumerationOf(string name, Symbol? declaration = null)
        => new(StaticTypeKind.Enumeration, name) { Declaration = declaration };

    /// <summary>
    /// Creates the type of the values of a record.
    /// </summary>
    /// <param name="name">The record name.</param>
    /// <param name="declaration">The symbol of a record the script declares, which may not be visible by name where the type is used.</param>
    /// <returns>The type.</returns>
    public static StaticType RecordOf(string name, Symbol? declaration = null)
        => new(StaticTypeKind.Record, name) { Declaration = declaration };

    /// <summary>
    /// Creates the type of a handle.
    /// </summary>
    /// <param name="name">The handle name.</param>
    /// <returns>The type.</returns>
    public static StaticType HandleOf(string name)
        => new(StaticTypeKind.Handle, name);

    /// <summary>
    /// Creates a union, flattening nested unions and removing duplicates. A union with an unknown member is unknown.
    /// </summary>
    /// <param name="members">The member types.</param>
    /// <returns>The type.</returns>
    public static StaticType Union(params IEnumerable<StaticType> members)
    {
        List<StaticType> flat = [];
        foreach (StaticType member in members)
        {
            foreach (StaticType part in member.Kind == StaticTypeKind.Union ? member.Arguments : [member])
            {
                if (part.Kind == StaticTypeKind.Unknown)
                {
                    return Unknown;
                }

                if (!flat.Exists(existing => existing.Describe() == part.Describe()))
                {
                    flat.Add(part);
                }
            }
        }

        return flat.Count == 1 ? flat[0] : new(StaticTypeKind.Union, arguments: flat);
    }

    /// <summary>
    /// Creates a type.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <param name="name">The name of the enumeration, record or handle.</param>
    /// <param name="arguments">The element types of a list or map, or the members of a union.</param>
    public StaticType(StaticTypeKind kind, string name = "", IReadOnlyList<StaticType>? arguments = null)
    {
        Kind = kind;
        Name = name;
        Arguments = arguments ?? [];
    }

    /// <summary>
    /// Gets the kind.
    /// </summary>
    public StaticTypeKind Kind { get; }

    /// <summary>
    /// Gets the name of an enumeration, record or handle.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the element types of a list or map, or the members of a union.
    /// </summary>
    public IReadOnlyList<StaticType> Arguments { get; }

    /// <summary>
    /// Gets how a function of this type is called, or null when that is not known.
    /// </summary>
    public FunctionShape? Shape { get; private init; }

    /// <summary>
    /// Gets the symbol that declares an enumeration or record of the script, or null.
    /// </summary>
    public Symbol? Declaration { get; private init; }

    /// <summary>
    /// Gets a value indicating whether the type is known.
    /// </summary>
    public bool IsKnown => Kind != StaticTypeKind.Unknown;

    /// <summary>
    /// Gets a value indicating whether null is a value of the type.
    /// </summary>
    public bool IsNullable => Kind is StaticTypeKind.Null || (Kind == StaticTypeKind.Union && Arguments.Any(member => member.IsNullable));

    /// <summary>
    /// Gets the element type of a list or the value type of a map, or unknown.
    /// </summary>
    public StaticType Element => Arguments.Count > 0 && Kind is StaticTypeKind.List or StaticTypeKind.Map ? Arguments[0] : Unknown;

    /// <summary>
    /// Gets the type with null added.
    /// </summary>
    /// <returns>The nullable type.</returns>
    public StaticType OrNull()
        => IsKnown ? Union(this, Null) : Unknown;

    /// <summary>
    /// Gets the type with null removed.
    /// </summary>
    /// <returns>The type without null.</returns>
    public StaticType WithoutNull()
        => Kind == StaticTypeKind.Union ? Union(Arguments.Where(member => member.Kind != StaticTypeKind.Null)) : this;

    /// <summary>
    /// Gets the type that a variable without an annotation gets from this one: it may later hold another function, so what one particular function requires is forgotten.
    /// </summary>
    /// <returns>The type.</returns>
    public StaticType Widen()
        => Kind switch
        {
            StaticTypeKind.Function when Shape is { IsAnnotation: false } => Function,
            StaticTypeKind.List when Arguments.Count > 0 => ListOf(Element.Widen()),
            StaticTypeKind.Map when Arguments.Count > 0 => MapOf(Element.Widen()),
            StaticTypeKind.Union => Union(Arguments.Select(member => member.Widen())),
            _ => this,
        };

    /// <summary>
    /// Checks whether a value of another type may be used where this type is expected.
    /// </summary>
    /// <param name="actual">The type of the value.</param>
    /// <returns>True unless the analyzer can prove the value does not fit.</returns>
    public bool Accepts(StaticType actual)
    {
        if (Kind == StaticTypeKind.Unknown || actual.Kind == StaticTypeKind.Unknown)
        {
            return true;
        }

        if (actual.Kind == StaticTypeKind.Union)
        {
            List<StaticType> present = [.. actual.Arguments.Where(member => member.Kind != StaticTypeKind.Null)];
            return (IsNullable || present.Count == 0 ? actual.Arguments : present).All(Accepts);
        }

        if (Kind == StaticTypeKind.Union)
        {
            return Arguments.Any(member => member.Accepts(actual));
        }

        if (Kind == StaticTypeKind.Float && actual.Kind == StaticTypeKind.Integer)
        {
            return true;
        }

        if (Kind is StaticTypeKind.Record or StaticTypeKind.Handle && actual.Kind is StaticTypeKind.Record or StaticTypeKind.Handle)
        {
            return Name == actual.Name;
        }

        if (Kind != actual.Kind)
        {
            return false;
        }

        return Kind switch
        {
            StaticTypeKind.Enumeration or StaticTypeKind.Record or StaticTypeKind.Handle => Name == actual.Name,
            StaticTypeKind.List or StaticTypeKind.Map => Arguments.Count == 0 || actual.Arguments.Count == 0 || Arguments[0].Accepts(actual.Arguments[0]),
            StaticTypeKind.Function => Shape is not { IsAnnotation: true } || actual.Shape is null || Shape.Mismatch(actual.Shape) is null,
            _ => true,
        };
    }

    /// <summary>
    /// Describes the type the way a script writes it.
    /// </summary>
    /// <returns>The description.</returns>
    public string Describe()
        => Kind switch
        {
            StaticTypeKind.Unknown => "Any",
            StaticTypeKind.Enumeration or StaticTypeKind.Record or StaticTypeKind.Handle => Name,
            StaticTypeKind.List => Arguments.Count == 0 || !Arguments[0].IsKnown ? "List" : $"List<{Arguments[0].Describe()}>",
            StaticTypeKind.Map => Arguments.Count == 0 || !Arguments[0].IsKnown ? "Map" : $"Map<{Arguments[0].Describe()}>",
            StaticTypeKind.Union when Arguments.Count == 2 && Arguments.Any(member => member.Kind == StaticTypeKind.Null) => Arguments.First(member => member.Kind != StaticTypeKind.Null).DescribeAsMember() + "?",
            StaticTypeKind.Union => string.Join(" | ", Arguments.Select(member => member.DescribeAsMember())),
            StaticTypeKind.Function when Shape is not null => $"Function({string.Join(", ", Shape.Parameters.Select(parameter => parameter.Describe()))})" + (Shape.Return.IsKnown ? " -> " + Shape.Return.Describe() : string.Empty),
            _ => Kind.ToString(),
        };

    private string DescribeAsMember()
        => Kind == StaticTypeKind.Function && Shape?.Return.IsKnown == true ? $"({Describe()})" : Describe();
}
