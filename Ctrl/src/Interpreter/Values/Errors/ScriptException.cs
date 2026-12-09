namespace Markwardt.ControlScript;

/// <summary>
/// A script error travelling as a C# exception; it carries the <see cref="ErrorValue"/> a <c>catch</c> binds.
/// </summary>
/// <param name="error">The error value.</param>
internal sealed class ScriptException(ErrorValue error) : Exception(error.Message)
{
    /// <summary>
    /// Creates an exception of any kind.
    /// </summary>
    /// <param name="kind">The error kind.</param>
    /// <param name="message">The message.</param>
    /// <param name="data">The attached data.</param>
    /// <returns>The exception.</returns>
    public static ScriptException Of(EnumerationMember kind, string message, ScriptValue? data = null)
        => new(new ErrorValue(kind, message, data));

    /// <summary>
    /// Creates an exception of a built-in kind by name.
    /// </summary>
    /// <param name="kindName">A member name of <c>ErrorKind</c>.</param>
    /// <param name="message">The message.</param>
    /// <param name="data">The attached data.</param>
    /// <returns>The exception.</returns>
    public static ScriptException Of(string kindName, string message, ScriptValue? data = null)
        => Of(BuiltinEnumerations.ErrorKind.Member(kindName), message, data);

    /// <summary>
    /// Wraps a thrown value: an error value is used as it is, anything else becomes a <c>UserError</c> carrying the value in <c>Data</c>.
    /// </summary>
    /// <param name="thrown">The thrown value.</param>
    /// <returns>The exception.</returns>
    public static ScriptException FromThrown(ScriptValue thrown)
        => thrown is ErrorValue error ? new ScriptException(error) : UserError(thrown.ToText(), thrown);

    /// <summary>
    /// Throws a <c>StackError</c> when the native stack is nearly exhausted, to guard recursive walks over values.
    /// </summary>
    public static void EnsureStack()
    {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
        {
            throw StackError("The value is nested too deeply");
        }
    }

    /// <summary>
    /// Creates a <c>TypeError</c>.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="data">The attached data.</param>
    /// <returns>The exception.</returns>
    public static ScriptException TypeError(string message, ScriptValue? data = null)
        => Of("TypeError", message, data);

    /// <summary>
    /// Creates a <c>ValueError</c>.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="data">The attached data.</param>
    /// <returns>The exception.</returns>
    public static ScriptException ValueError(string message, ScriptValue? data = null)
        => Of("ValueError", message, data);

    /// <summary>
    /// Creates an <c>IndexError</c>.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="data">The attached data.</param>
    /// <returns>The exception.</returns>
    public static ScriptException IndexError(string message, ScriptValue? data = null)
        => Of("IndexError", message, data);

    /// <summary>
    /// Creates a <c>ReferenceError</c>.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="data">The attached data.</param>
    /// <returns>The exception.</returns>
    public static ScriptException ReferenceError(string message, ScriptValue? data = null)
        => Of("ReferenceError", message, data);

    /// <summary>
    /// Creates an <c>ArithmeticError</c>.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="data">The attached data.</param>
    /// <returns>The exception.</returns>
    public static ScriptException ArithmeticError(string message, ScriptValue? data = null)
        => Of("ArithmeticError", message, data);

    /// <summary>
    /// Creates a <c>MatchError</c>.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="data">The attached data.</param>
    /// <returns>The exception.</returns>
    public static ScriptException MatchError(string message, ScriptValue? data = null)
        => Of("MatchError", message, data);

    /// <summary>
    /// Creates a <c>StackError</c>.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="data">The attached data.</param>
    /// <returns>The exception.</returns>
    public static ScriptException StackError(string message, ScriptValue? data = null)
        => Of("StackError", message, data);

    /// <summary>
    /// Creates a <c>CycleError</c>.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="data">The attached data.</param>
    /// <returns>The exception.</returns>
    public static ScriptException CycleError(string message, ScriptValue? data = null)
        => Of("CycleError", message, data);

    /// <summary>
    /// Creates a <c>ParseError</c>.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="data">The attached data, such as the line and column.</param>
    /// <returns>The exception.</returns>
    public static ScriptException ParseError(string message, ScriptValue? data = null)
        => Of("ParseError", message, data);

    /// <summary>
    /// Creates an <c>InputOutputError</c>.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="data">The attached data.</param>
    /// <returns>The exception.</returns>
    public static ScriptException InputOutputError(string message, ScriptValue? data = null)
        => Of("InputOutputError", message, data);

    /// <summary>
    /// Creates a <c>ProcessError</c>.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="data">The attached data.</param>
    /// <returns>The exception.</returns>
    public static ScriptException ProcessError(string message, ScriptValue? data = null)
        => Of("ProcessError", message, data);

    /// <summary>
    /// Creates a <c>PermissionError</c>.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="data">The attached data.</param>
    /// <returns>The exception.</returns>
    public static ScriptException PermissionError(string message, ScriptValue? data = null)
        => Of("PermissionError", message, data);

    /// <summary>
    /// Creates a <c>TimeoutError</c>.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="data">The attached data.</param>
    /// <returns>The exception.</returns>
    public static ScriptException TimeoutError(string message, ScriptValue? data = null)
        => Of("TimeoutError", message, data);

    /// <summary>
    /// Creates a <c>CancelledError</c>.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="data">The attached data.</param>
    /// <returns>The exception.</returns>
    public static ScriptException CancelledError(string message, ScriptValue? data = null)
        => Of("CancelledError", message, data);

    /// <summary>
    /// Creates a <c>NetworkError</c>.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="data">The attached data.</param>
    /// <returns>The exception.</returns>
    public static ScriptException NetworkError(string message, ScriptValue? data = null)
        => Of("NetworkError", message, data);

    /// <summary>
    /// Creates a <c>DatabaseError</c>.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="data">The attached data.</param>
    /// <returns>The exception.</returns>
    public static ScriptException DatabaseError(string message, ScriptValue? data = null)
        => Of("DatabaseError", message, data);

    /// <summary>
    /// Creates an <c>UnsupportedError</c>.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="data">The attached data.</param>
    /// <returns>The exception.</returns>
    public static ScriptException UnsupportedError(string message, ScriptValue? data = null)
        => Of("UnsupportedError", message, data);

    /// <summary>
    /// Creates a <c>NotFoundError</c>.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="data">The attached data.</param>
    /// <returns>The exception.</returns>
    public static ScriptException NotFoundError(string message, ScriptValue? data = null)
        => Of("NotFoundError", message, data);

    /// <summary>
    /// Creates an <c>AssertionError</c>.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="data">The attached data.</param>
    /// <returns>The exception.</returns>
    public static ScriptException AssertionError(string message, ScriptValue? data = null)
        => Of("AssertionError", message, data);

    /// <summary>
    /// Creates a <c>UserError</c>.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="data">The attached data.</param>
    /// <returns>The exception.</returns>
    public static ScriptException UserError(string message, ScriptValue? data = null)
        => Of("UserError", message, data);

    /// <summary>
    /// Gets the error value a <c>catch</c> binds.
    /// </summary>
    public ErrorValue Error { get; } = error;

    /// <summary>
    /// Creates a new exception for the same script error, to be thrown in place of this one. .NET copies the stack trace of
    /// an exception at every <c>await</c> that passes it on, and that trace only grows, so an error leaving thousands of
    /// script frames costs at least the square of the depth: a record whose default creates the same record never finished
    /// failing. A fresh exception starts a fresh .NET trace; what scripts see lives in <see cref="Error"/>.
    /// </summary>
    /// <returns>The new exception.</returns>
    public ScriptException Relayed()
    {
        ScriptException relayed = new(Error);
        foreach (System.Collections.DictionaryEntry entry in Data)
        {
            relayed.Data[entry.Key] = entry.Value;
        }

        return relayed;
    }
}
