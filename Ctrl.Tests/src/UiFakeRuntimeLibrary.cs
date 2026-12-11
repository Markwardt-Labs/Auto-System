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
        registry.Constant("Runtime", "IsTest", "Whether a test runs.", ConditionValue.False);
        registry.Constant("Runtime", "File", "The module file.", new TextValue(file));
        registry.Constant("Runtime", "Directory", "The module directory.", new TextValue(Path.GetDirectoryName(file) ?? "/"));
        registry.Constant("Runtime", "Version", "The runtime version.", new TextValue("test"));
        registry.Function("Runtime", "SetResult(value)", "Sets the result.", arguments =>
        {
            Results.Add(arguments[0]);
            return NullValue.Instance;
        });
        registry.Function("Runtime", "Instances()", "The running instances.", _ => new ListValue());
    }
}
