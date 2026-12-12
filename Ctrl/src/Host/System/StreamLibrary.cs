namespace Markwardt.ControlScript;

/// <summary>
/// The methods of the <c>Stream</c> handle: <c>Next()</c> and <c>Close()</c>. Iteration with <c>for</c> goes through <see cref="IScriptStream"/> directly.
/// </summary>
internal sealed class StreamLibrary : IBuiltinLibrary
{
    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        registry.MethodTaskSlot("Stream", "Next()", "The next item, or null at the end of the stream.", async (arguments, cancellation) => await arguments.Self<StreamHandle>().Next(cancellation) ?? NullValue.Instance);
        registry.MethodTaskSlot("Stream", "Close()", "Closes the stream.", async (arguments, _) =>
        {
            await arguments.Self<StreamHandle>().Close();
            return NullValue.Instance;
        });
    }
}
