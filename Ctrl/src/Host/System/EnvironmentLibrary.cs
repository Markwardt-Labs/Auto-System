namespace Markwardt.ControlScript;

/// <summary>
/// The <c>Environment</c> namespace: the instance's variables, which never change the runtime's own environment.
/// </summary>
/// <param name="accessor">Finds the calling instance.</param>
internal sealed class EnvironmentLibrary(IInstanceContextAccessor accessor) : IBuiltinLibrary
{
    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        string owner = "Environment";
        registry.FunctionSlot(owner, "Get(name, default = null)", "An environment variable, or the default.", arguments =>
        {
            IInstanceContext context = accessor.Current;
            context.Permissions.Require("Environment", "Reading the environment");
            return context.Environment.Get(arguments.Text(0)) is string value ? new TextValue(value) : arguments[1];
        }, "Environment");
        registry.FunctionSlot(owner, "Set(name, value)", "Sets a variable for processes this instance starts later.", arguments =>
        {
            IInstanceContext context = accessor.Current;
            context.Permissions.Require("Environment", "Changing the environment");
            if (arguments.Text(0).Length == 0 || arguments.Text(0).Contains('=', StringComparison.Ordinal) || arguments.Text(0).Contains('\0', StringComparison.Ordinal))
            {
                throw ScriptException.ValueError($"'{arguments.Text(0)}' is not a valid variable name");
            }

            context.Environment.Set(arguments.Text(0), arguments.Text(1));
            return NullValue.Instance;
        }, "Environment");
        registry.FunctionSlot(owner, "GetAll()", "A map of the instance's environment without secret-looking names.", arguments =>
        {
            IInstanceContext context = accessor.Current;
            context.Permissions.Require("Environment", "Reading the environment");
            return context.Environment.GetAll().ToMapValue();
        }, "Environment");
    }
}
