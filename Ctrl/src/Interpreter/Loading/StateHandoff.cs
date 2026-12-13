namespace Markwardt.ControlScript;

/// <summary>
/// Carries the states of a running version of a program over to the declarations of a new version (hot reload), so a state keeps its cell, and with it its value and every task and binding that holds it.
/// </summary>
internal interface IStateHandoff
{
    /// <summary>
    /// Offers the cell of an earlier state for a declaration.
    /// </summary>
    /// <param name="declaration">The declaration that is about to create its state.</param>
    /// <param name="scope">The scope the declaration runs in.</param>
    /// <returns>The earlier cell, or <see langword="null" /> when the declaration is new and starts from its initializer.</returns>
    IStateCell? Take(StateDeclarationSyntax declaration, IScriptScope scope);

    /// <summary>
    /// Reports that the earlier value could not be kept and the state starts from its initializer.
    /// </summary>
    /// <param name="declaration">The declaration.</param>
    /// <param name="scope">The scope the declaration runs in.</param>
    /// <param name="reason">Why the value could not be converted.</param>
    void Reset(StateDeclarationSyntax declaration, IScriptScope scope, string reason);

    /// <summary>
    /// Gets the type to declare for an enumeration of the new program: the earlier one when its members are the same.
    /// </summary>
    /// <param name="modulePath">The declaring file.</param>
    /// <param name="declared">The type just read from the new source.</param>
    /// <returns>The type to use.</returns>
    EnumerationType Keep(string modulePath, EnumerationType declared);

    /// <summary>
    /// Brings a value of the earlier program to the records and enumerations of the new one.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The value, converted where a declaration changed.</returns>
    ScriptValue Upgrade(ScriptValue value);
}
