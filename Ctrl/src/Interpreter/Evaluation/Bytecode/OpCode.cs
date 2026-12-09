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

    /// <summary>Parameter <c>B</c>, in register <c>A</c>, takes its default when no argument was passed.</summary>
    Default,

    /// <summary>Parameter <c>B</c>, in register <c>A</c>, is checked against its annotation.</summary>
    CoerceParameter,

    /// <summary>Register <c>A</c> takes <c>B + C</c>.</summary>
    Add,

    /// <summary>Register <c>A</c> takes <c>B - C</c>.</summary>
    Subtract,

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

    /// <summary>Iterator <c>A</c> is closed.</summary>
    Close,

    /// <summary>Register <c>A</c> is thrown.</summary>
    Throw,

    /// <summary>An error that is known when compiling is thrown.</summary>
    Fail,

    /// <summary>Register <c>A</c> takes the value of an expression the interpreter evaluates.</summary>
    Evaluate,

    /// <summary>Register <c>A</c> takes the value of a statement the interpreter executes.</summary>
    Execute,
}
