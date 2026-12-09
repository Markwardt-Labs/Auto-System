namespace Markwardt.ControlScript;

/// <summary>
/// Declares <c>Desktop.Notify</c> and <c>Desktop.Clipboard</c> for a registry that has the host libraries but not the user interface library. Once any <c>Desktop</c> function is registered the analyzer treats the namespace as complete, so the two members that the user interface library implements must be known to it; the declarations are copied from <see cref="UiLibrary"/>, so they cannot drift from it.
/// </summary>
internal sealed class DesktopUiMembers : IBuiltinLibrary
{
    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        IBuiltinRegistry scratch = new IBuiltinRegistry.Factory().Create();
        new UiLibrary(new UiRuntimeAccessor()).Register(scratch);
        foreach (BuiltinFunction function in scratch.Functions.Where(function => function.Owner == "Desktop" || function.Owner.StartsWith("Desktop.", StringComparison.Ordinal)))
        {
            if (registry.FindFunction(function.Owner, function.Name) is null)
            {
                registry.Register(function);
            }
        }

        foreach (BuiltinProperty property in scratch.Properties.Where(property => property.IsStatic && (property.Owner == "Desktop" || property.Owner.StartsWith("Desktop.", StringComparison.Ordinal))))
        {
            if (registry.FindProperty(property.Owner, property.Name) is null)
            {
                registry.Register(property);
            }
        }
    }
}
