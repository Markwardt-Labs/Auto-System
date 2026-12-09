namespace Markwardt.ControlScript.Tests;

/// <summary>
/// A stand-in for the instance manager's <c>Runtime</c> library, enough for examples to load and for their windows to run.
/// </summary>
/// <param name="file">The file name.</param>
internal sealed class UiFakeRuntimeLibrary(string file) : IBuiltinLibrary
{
    public List<ScriptValue> Results { get; } = [];

    public void Register(IBuiltinRegistry registry)
    {
        registry.Constant("Runtime", "IsTest", "Whether a test runs.", BooleanValue.False);
        registry.Constant("Runtime", "File", "The module file.", new StringValue(file));
        registry.Constant("Runtime", "Directory", "The module directory.", new StringValue(Path.GetDirectoryName(file) ?? "/"));
        registry.Constant("Runtime", "Version", "The runtime version.", new StringValue("test"));
        registry.Function("Runtime", "SetResult(value)", "Sets the result.", arguments =>
        {
            Results.Add(arguments[0]);
            return NullValue.Instance;
        });
        registry.Function("Runtime", "Instances()", "The running instances.", _ => new ListValue());
    }
}
