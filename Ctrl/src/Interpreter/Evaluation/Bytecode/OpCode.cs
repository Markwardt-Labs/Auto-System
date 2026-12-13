namespace Markwardt.ControlScript;

/// <summary>
/// What an <see cref="Instruction"/> does. <c>A</c>, <c>B</c> and <c>C</c> name registers, cells, iterators or jump targets, as noted on each.
/// </summary>
internal enum OpCode
{
    /// <summary>Register <c>A</c> takes the constant operand.</summary>
    Constant,

    /// <summary>Register <c>A</c> takes null.</summary>
    Null,

    /// <summary>Register <c>A</c> takes register <c>B</c>.</summary>
    Move,

    /// <summary>Register <c>A</c> takes the value of the variable in cell <c>B</c>.</summary>
    LoadCell,

    /// <summary>The variable in cell <c>B</c> is assigned register <c>A</c>.</summary>
    StoreCell,

    /// <summary>A new variable holding register <c>A</c> is declared in the current scope and kept in cell <c>B</c>.</summary>
    DeclareCell,

    /// <summary>Register <c>A</c> takes the value of a name that is not local to the function.</summary>
    LoadName,

    /// <summary>Cell <c>B</c> takes the variable of a name that is not local to the function, to assign it.</summary>
    FindName,

    /// <summary>Register <c>A</c> is checked against the annotation of a declaration.</summary>
    CoerceDeclared,

    /// <summary>Register <c>A</c> is checked against the annotation of the local it is about to be assigned to.</summary>
    CoerceAssigned,

    /// <summary>Parameter <c>B</c>, in register <c>A</c>, is checked against its annotation.</summary>
    CoerceParameter,

    /// <summary>Register <c>A</c> takes <c>B + C</c>.</summary>
    Add,

    /// <summary>Register <c>A</c> takes <c>B - C</c>.</summary>
    Subtract,

    /// <summary>Register <c>A</c> takes register <c>B</c> plus the integer <c>C</c> itself.</summary>
    AddInteger,

    /// <summary>Register <c>A</c> takes register <c>B</c> minus the integer <c>C</c> itself.</summary>
    SubtractInteger,

    /// <summary>Register <c>A</c> takes <c>B * C</c>.</summary>
    Multiply,

    /// <summary>Register <c>A</c> takes <c>B / C</c>.</summary>
    Divide,

    /// <summary>Register <c>A</c> takes <c>B % C</c>.</summary>
    Remainder,

    /// <summary>Register <c>A</c> takes <c>B ** C</c>.</summary>
    Power,

    /// <summary>Register <c>A</c> takes <c>B &lt; C</c>.</summary>
    Less,

    /// <summary>Register <c>A</c> takes <c>B &lt;= C</c>.</summary>
    LessOrEqual,

    /// <summary>Register <c>A</c> takes <c>B &gt; C</c>.</summary>
    Greater,

    /// <summary>Register <c>A</c> takes <c>B &gt;= C</c>.</summary>
    GreaterOrEqual,

    /// <summary>Register <c>A</c> takes <c>B == C</c>.</summary>
    Equal,

    /// <summary>Register <c>A</c> takes <c>B != C</c>.</summary>
    NotEqual,

    /// <summary>Register <c>A</c> takes <c>B in C</c>.</summary>
    In,

    /// <summary>Register <c>A</c> takes <c>-B</c>.</summary>
    Negate,

    /// <summary>Register <c>A</c> takes <c>!B</c>.</summary>
    Not,

    /// <summary>Register <c>A</c> takes the truth of condition <c>B</c>.</summary>
    Truth,

    /// <summary>Execution continues at <c>A</c>.</summary>
    Jump,

    /// <summary>Execution continues at <c>A</c> when condition <c>B</c> is false.</summary>
    JumpIfFalse,

    /// <summary>Execution continues at <c>A</c> unless <c>B &lt; C</c>.</summary>
    JumpUnlessLess,

    /// <summary>Execution continues at <c>A</c> unless <c>B &lt;= C</c>.</summary>
    JumpUnlessLessOrEqual,

    /// <summary>Execution continues at <c>A</c> unless <c>B &gt; C</c>.</summary>
    JumpUnlessGreater,

    /// <summary>Execution continues at <c>A</c> unless <c>B &gt;= C</c>.</summary>
    JumpUnlessGreaterOrEqual,

    /// <summary>Execution continues at <c>A</c> unless <c>B == C</c>.</summary>
    JumpUnlessEqual,

    /// <summary>Execution continues at <c>A</c> unless <c>B != C</c>.</summary>
    JumpUnlessNotEqual,

    /// <summary>Execution continues at <c>A</c> when register <c>B</c> is not null.</summary>
    JumpIfNotNull,

    /// <summary>Register <c>A</c> takes the text of register <c>B</c>.</summary>
    Text,

    /// <summary>Register <c>A</c> takes the text of <c>C</c> parts, those that are not constant starting at register <c>B</c>.</summary>
    Interpolate,

    /// <summary>Register <c>A</c> takes a new empty list.</summary>
    NewList,

    /// <summary>The list in register <c>A</c> gets register <c>B</c>.</summary>
    ListAdd,

    /// <summary>Register <c>A</c> takes a range from register <c>B</c> to register <c>C</c>, either of them -1 when open.</summary>
    Range,

    /// <summary>Register <c>A</c> takes whether register <c>B</c> is of the type.</summary>
    IsType,

    /// <summary>Register <c>A</c> takes member <c>operand</c> of register <c>B</c>.</summary>
    GetMember,

    /// <summary>Member <c>operand</c> of register <c>B</c> is set to register <c>C</c>.</summary>
    SetMember,

    /// <summary>Register <c>A</c> takes <c>B[C]</c>.</summary>
    GetIndex,

    /// <summary><c>A[B]</c> is set to register <c>C</c>.</summary>
    SetIndex,

    /// <summary>Register <c>A</c> takes a lambda closing over the current scope.</summary>
    Lambda,

    /// <summary>Register <c>A</c> takes the lambda a call argument that uses <c>_</c> stands for.</summary>
    ImplicitLambda,

    /// <summary>A nested function is declared in the current scope and kept in cell <c>A</c>.</summary>
    Function,

    /// <summary>Register <c>B</c> must be something that can be called.</summary>
    CheckCallable,

    /// <summary>Register <c>A</c> takes the member to call when register <c>B</c> is a type, and null otherwise.</summary>
    PrepareMethod,

    /// <summary>Register <c>A</c> takes the result of calling register <c>B</c> with the arguments from register <c>C</c>.</summary>
    Call,

    /// <summary>Register <c>A</c> takes the result of calling a method of register <c>B</c> with the arguments from register <c>C</c>.</summary>
    CallMethod,

    /// <summary>The function returns register <c>A</c>.</summary>
    Return,

    /// <summary>A nested scope becomes the current one.</summary>
    EnterScope,

    /// <summary>The <c>A</c> innermost scopes are left.</summary>
    LeaveScope,

    /// <summary>The task must not be cancelled.</summary>
    CheckCancellation,

    /// <summary>Iterator <c>A</c> starts over register <c>B</c>.</summary>
    Iterate,

    /// <summary>Register <c>B</c> takes the next item of iterator <c>A</c>, or execution continues at <c>C</c> when there is none.</summary>
    Next,

    /// <summary>Registers <c>A</c> and <c>A + 1</c> take the first value and the number of values of the range from register <c>B</c> to register <c>C</c>.</summary>
    CountStart,

    /// <summary>While register <c>A + 1</c> says values remain, register <c>B</c> takes the one in register <c>A</c> and execution continues at <c>C</c>.</summary>
    CountNext,

    /// <summary>Iterator <c>A</c> is closed.</summary>
    Close,

    /// <summary>Register <c>A</c> is thrown.</summary>
    Throw,

    /// <summary>An error that is known when compiling is thrown.</summary>
    Fail,

    /// <summary>Execution continues at <c>A</c> when register <c>B</c> holds <c>null</c>.</summary>
    JumpIfNull,

    /// <summary>Cell <c>B</c> is bound to the variable the operand names, which interpreted syntax has just declared in the scope.</summary>
    BindCell,

    /// <summary>The items of register <c>B</c> are appended to the list in <c>A</c>.</summary>
    ListSpread,

    /// <summary>Hidden slot <c>A</c> starts the arguments of a call that has a spread.</summary>
    NewArguments,

    /// <summary>Register <c>B</c> is added to the arguments in hidden slot <c>A</c>, with the name in the operand when it has one.</summary>
    AddArgument,

    /// <summary>The items of register <c>B</c> (the entries, for a map or record) are added to the arguments in hidden slot <c>A</c>.</summary>
    SpreadArgument,

    /// <summary>Register <c>A</c> takes the result of calling <c>B</c> with the arguments in hidden slot <c>C</c>.</summary>
    CallSpread,

    /// <summary>Register <c>A</c> takes the result of calling a method of <c>B</c> with the arguments in hidden slot <c>C</c>.</summary>
    CallMethodSpread,

    /// <summary>Register <c>A</c> takes register <c>B</c> as quoted shell words.</summary>
    Quote,

    /// <summary>Register <c>A</c> takes the command made of the texts in the registers from <c>B</c> and the literal parts in the operand.</summary>
    Command,

    /// <summary>Register <c>A</c> takes the result of the pattern step in the operand on register <c>B</c>.</summary>
    Pattern,

    /// <summary>Register <c>A</c> held a value that no pattern matched, which is an error worded as the operand says.</summary>
    NoMatch,

    /// <summary>Hidden slot <c>A</c> takes the scope in use, which an error caught in the region goes back to.</summary>
    SaveScope,

    /// <summary>Register <c>A</c> takes the error that hidden slot <c>B</c> holds.</summary>
    CatchError,

    /// <summary>The failure that hidden slot <c>A</c> holds is thrown again.</summary>
    Rethrow,

    /// <summary>Register <c>A</c> takes the enumeration member a shorthand names, resolved against the type that is expected.</summary>
    Shorthand,

    /// <summary>Register <c>A</c> takes a lambda made where a callback type is expected.</summary>
    TypedLambda,

    /// <summary>Execution continues at <c>A</c> when register <c>B</c> holds a value, which a parameter that was passed does.</summary>
    JumpIfFilled,

    /// <summary>Register <c>A</c> takes the value of a statement the interpreter executes.</summary>
    Execute,
}
