namespace Markwardt.ControlScript;

/// <summary>
/// The stable diagnostic codes of the analyzer. Codes are grouped by phase: 01xx lexical and naming, 02xx names and properties, 03xx types, 04xx structure, modules and safety.
/// </summary>
internal sealed class AnalysisCodes
{
    /// <summary>
    /// A name does not fit the casing of what it declares.
    /// </summary>
    public string Casing { get; } = "W0101";

    /// <summary>
    /// A name is not declared.
    /// </summary>
    public string UnknownName { get; } = "E0201";

    /// <summary>
    /// A name is declared twice in one scope.
    /// </summary>
    public string DuplicateName { get; } = "E0202";

    /// <summary>
    /// A property, member, function, event or node name does not exist on what it is read from.
    /// </summary>
    public string UnknownMember { get; } = "E0204";

    /// <summary>
    /// A field does not exist on a record.
    /// </summary>
    public string UnknownField { get; } = "E0205";

    /// <summary>
    /// A call has unknown, duplicate, missing or too many arguments.
    /// </summary>
    public string BadArguments { get; } = "E0206";

    /// <summary>
    /// A constant or derived value is assigned.
    /// </summary>
    public string ConstantAssignment { get; } = "E0207";

    /// <summary>
    /// A value does not have the expected type, such as a string where an enumeration is expected.
    /// </summary>
    public string TypeMismatch { get; } = "E0301";

    /// <summary>
    /// A condition is neither a Condition nor null.
    /// </summary>
    public string BadCondition { get; } = "E0302";

    /// <summary>
    /// Operands of an operator have types that cannot be combined.
    /// </summary>
    public string MixedTypes { get; } = "E0303";

    /// <summary>
    /// A binding is not pure.
    /// </summary>
    public string ImpureBinding { get; } = "E0304";

    /// <summary>
    /// An import cannot be resolved.
    /// </summary>
    public string BadImport { get; } = "E0401";

    /// <summary>
    /// A top-level name is a protected built-in name.
    /// </summary>
    public string ProtectedName { get; } = "E0402";

    /// <summary>
    /// A top-level name is declared twice in one module.
    /// </summary>
    public string DuplicateTopLevel { get; } = "E0403";

    /// <summary>
    /// A node name collides with another declaration of its window or component.
    /// </summary>
    public string NodeNameCollision { get; } = "E0406";

    /// <summary>
    /// A state is persisted but not top level.
    /// </summary>
    public string MisplacedPersisted { get; } = "E0407";

    /// <summary>
    /// A state is declared where states are not allowed.
    /// </summary>
    public string MisplacedState { get; } = "E0408";

    /// <summary>
    /// A shell command is an interpolated string.
    /// </summary>
    public string ShellInterpolation { get; } = "E0410";

    /// <summary>
    /// An SQL statement is an interpolated string.
    /// </summary>
    public string SqlInterpolation { get; } = "E0411";

    /// <summary>
    /// A secret state is also persisted.
    /// </summary>
    public string SecretPersisted { get; } = "E0412";

    /// <summary>
    /// An enumeration shorthand has no expected type.
    /// </summary>
    public string UnresolvedShorthand { get; } = "E0413";

    /// <summary>
    /// The implicit parameter is misused.
    /// </summary>
    public string BadImplicitParameter { get; } = "E0414";

    /// <summary>
    /// A style, part or style use is invalid.
    /// </summary>
    public string BadStyle { get; } = "E0416";

    /// <summary>
    /// A state is shared and also persisted or secret.
    /// </summary>
    public string SharedConflict { get; } = "E0418";

    /// <summary>
    /// A style extends something that is not a named style, or its bases form a cycle.
    /// </summary>
    public string BadStyleBase { get; } = "E0420";

    /// <summary>
    /// A slot of a component is declared or filled wrongly.
    /// </summary>
    public string BadSlot { get; } = "E0421";

    /// <summary>
    /// A component always contains itself.
    /// </summary>
    public string EndlessComponent { get; } = "E0422";

    /// <summary>
    /// A line of a node body is written where nothing can use it, so it would be ignored.
    /// </summary>
    public string MisplacedNodeLine { get; } = "E0423";

    /// <summary>
    /// A for loop in a node tree has no key.
    /// </summary>
    public string MissingKey { get; } = "W0401";

    /// <summary>
    /// Code can never run.
    /// </summary>
    public string Unreachable { get; } = "W0403";

    /// <summary>
    /// A match has no catch-all arm and is not provably exhaustive.
    /// </summary>
    public string NonExhaustiveMatch { get; } = "W0404";

    /// <summary>
    /// A function with a return type ends in a statement that has no value.
    /// </summary>
    public string MissingReturn { get; } = "W0405";

    /// <summary>
    /// Untrusted text reaches something that acts on it.
    /// </summary>
    public string UntrustedFlow { get; } = "W0410";
}
