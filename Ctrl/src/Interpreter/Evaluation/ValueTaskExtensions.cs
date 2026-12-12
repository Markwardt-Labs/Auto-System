namespace Markwardt.ControlScript;

/// <summary>
/// Helpers for running evaluation that must not suspend, such as bindings and derived values.
/// </summary>
internal static class ValueTaskExtensions
{
    extension(ValueTask<Slot> task)
    {
        /// <summary>
        /// Gets the result of an evaluation that is required to finish without suspending, keeping an integer, a number or a condition unboxed.
        /// </summary>
        /// <returns>The value.</returns>
        /// <exception cref="ScriptException">A <c>ValueError</c> when the evaluation suspended, as bindings may not.</exception>
        public Slot CompleteSynchronously()
            => task.IsCompleted
                ? task.GetAwaiter().GetResult()
                : throw ScriptException.ValueError("A binding, derived value or synchronous callback cannot suspend");
    }

    extension(ValueTask<ScriptValue> task)
    {
        /// <summary>
        /// Gets the result of an evaluation that is required to finish without suspending.
        /// </summary>
        /// <returns>The value.</returns>
        /// <exception cref="ScriptException">A <c>ValueError</c> when the evaluation suspended, as bindings may not.</exception>
        public ScriptValue CompleteSynchronously()
            => task.IsCompleted
                ? task.GetAwaiter().GetResult()
                : throw ScriptException.ValueError("A binding, derived value or synchronous callback cannot suspend");
    }
}
