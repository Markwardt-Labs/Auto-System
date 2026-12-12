namespace Markwardt.ControlScript;

/// <summary>
/// Something a script can call: a named function, lambda, built-in or bound method. Calls may suspend, so they are asynchronous.
/// </summary>
internal interface IScriptCallable
{
    /// <summary>
    /// Gets the name shown in descriptions and stack traces.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Calls the callable.
    /// </summary>
    /// <param name="arguments">The arguments.</param>
    /// <param name="cancellation">Cancels a suspended call.</param>
    /// <returns>The result.</returns>
    ValueTask<ScriptValue> Invoke(CallArguments arguments, CancellationToken cancellation = default);
}

/// <summary>
/// Helpers for calling callbacks.
/// </summary>
internal static class ScriptCallableExtensions
{
    private static async ValueTask<Slot> Boxed(ValueTask<ScriptValue> task)
        => Slot.From(await task);

    extension(IScriptCallable callable)
    {
        /// <summary>
        /// Gets how many positional arguments a caller must at least pass, or zero when it is not known.
        /// </summary>
        public int RequiredArgumentCount => callable switch
        {
            TypedCallable typed => typed.Inner.RequiredArgumentCount,
            ScriptFunction function => function.RequiredArgumentCount,
            BuiltinCallable builtin => builtin.Function.Parameters.Count(parameter => parameter.IsRequired),
            _ => 0,
        };

        /// <summary>
        /// Gets how many positional arguments can be passed, or <see cref="int.MaxValue" /> when there is no limit or it is not known.
        /// </summary>
        public int PositionalCapacity => callable switch
        {
            TypedCallable typed => typed.Inner.PositionalCapacity,
            ScriptFunction function => function.PositionalCapacity,
            BuiltinCallable builtin => builtin.Function.Parameters.Any(parameter => parameter.IsRest) ? int.MaxValue : builtin.Function.Parameters.Count(parameter => !parameter.IsNamedCollector),
            _ => int.MaxValue,
        };

        /// <summary>
        /// Calls the callable as a callback with one or two arguments held in slots, which a script function takes and returns without boxing.
        /// </summary>
        /// <param name="first">The first argument.</param>
        /// <param name="second">The second argument.</param>
        /// <param name="count">How many arguments are passed, one or two.</param>
        /// <param name="cancellation">Cancels a suspended call.</param>
        /// <returns>The result.</returns>
        public ValueTask<Slot> InvokeCallback(Slot first, Slot second, int count, CancellationToken cancellation = default)
            => callable switch
            {
                ScriptFunction function => function.InvokeCallback(first, second, count, cancellation),
                _ => Boxed(callable.Invoke(CallArguments.Callback(count == 2 ? [first.Value!, second.Value!] : [first.Value!]), cancellation)),
            };

        /// <summary>
        /// Calls the callable as a callback: extra positional arguments are dropped when it declares fewer parameters.
        /// </summary>
        /// <param name="items">The positional arguments, such as an item and its index.</param>
        /// <param name="cancellation">Cancels a suspended call.</param>
        /// <returns>The result.</returns>
        public ValueTask<ScriptValue> InvokeCallback(IReadOnlyList<ScriptValue> items, CancellationToken cancellation = default)
            => callable.Invoke(CallArguments.Callback([.. items]), cancellation);
    }
}
