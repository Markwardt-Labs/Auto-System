namespace Markwardt.ControlScript;

internal sealed partial class ModuleChecker
{
    private readonly string[] suspendingWindowMethods = ["Ask", "Wait"];

    /// <summary>
    /// Resolves the members of a window whose calls are checked: <c>Open</c> and <c>Ask</c> against the parameters of the window, and <c>Close</c> and <c>Wait</c>.
    /// </summary>
    /// <param name="window">The window entity.</param>
    /// <param name="name">The member name.</param>
    /// <param name="nameSpan">The span of the name.</param>
    /// <returns>The result, or null when the member is not one of these.</returns>
    private ExprResult? ResolveWindowMethod(Symbol window, string name, SourceSpan nameSpan)
    {
        if (name is not ("Open" or "Ask" or "Close" or "Wait"))
        {
            return null;
        }

        if (name == "Ask" && window.Syntax is WindowSyntax { IsHidden: false })
        {
            Error(codes.UnknownMember, $"window '{window.Name}' has no 'Ask', which only hidden windows have", nameSpan, "Ask opens a new window and waits for its result; mark the window 'hidden', or use Open() and Wait()");
            return ExprResult.Unknown;
        }

        return new() { Type = StaticType.Function, Window = window, WindowMethod = name };
    }

    private Signature? WindowSignature(ExprResult callee)
    {
        switch (callee.WindowMethod)
        {
            case "Open" or "Ask" when callee.Window is { Syntax: WindowSyntax syntax } window:
                return FromParameters(window, syntax.Parameters) with { Name = $"{window.Name}.{callee.WindowMethod}" };
            case "Close":
                return new("Close", [new("result", StaticType.Unknown, false, false, false, null)], false);
            case "Wait":
                return new("Wait", [], false);
            default:
                return null;
        }
    }
}
