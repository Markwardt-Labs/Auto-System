namespace Markwardt.ControlScript.Tests;

public sealed class WindowResultAnalysisTests
{
    private readonly LanguageFeatureFixture features = new();

    private readonly string windows = "window Confirm(message: String, count: Integer = 0) hidden\n  Text message\n  Button \"No\" => thisWindow.Close(false)\n  Button \"Bye\" => thisWindow.Close()\n  Button \"Named\" => thisWindow.Close(result: 1)\n\nwindow Main\n  Text \"x\"\n\n";

    [Theory]
    [InlineData("function Go()\n  if Confirm.Ask(\"sure\") == true then Print(1)\n  Print(Confirm.Ask(message: \"a\", count: 2))\n")]
    [InlineData("function Go()\n  let editor = Confirm.Open(\"a\")\n  editor.Close(true)\n  Print(editor.Wait(), Confirm.Wait())\n  Confirm.Close()\n  Main.Close(1)\n  Main.Open()\n")]
    [InlineData("function Go(handle: Window)\n  Print(handle.Wait(), thisWindow)\n  handle.Close(2)\n")]
    public async Task Results_flow_through_Ask_Wait_and_Close(string text)
        => await features.Clean(windows + text);

    [Theory]
    [InlineData("function Go()\n  Main.Ask()\n", "E0204", "only hidden windows have")]
    [InlineData("window Other\n  Button \"a\" => thisWindow.Ask()\n", "E0204", "a window handle has no 'Ask'")]
    [InlineData("function Go()\n  Confirm.Aks(\"a\")\n", "E0204", "did you mean 'Ask'?")]
    [InlineData("function Go()\n  Confirm.Ask()\n", "E0206", "Confirm.Ask is missing the argument 'message'")]
    [InlineData("function Go()\n  Confirm.Ask(\"a\", 1, 2)\n", "E0206", "takes at most 2 arguments")]
    [InlineData("function Go()\n  Confirm.Ask(\"a\", cuont: 1)\n", "E0206", "has no parameter 'cuont'")]
    [InlineData("function Go()\n  Confirm.Ask(5)\n", "E0301", "expected String, found Integer")]
    [InlineData("function Go()\n  Confirm.Open(\"a\", count: \"b\")\n", "E0301", "expected Integer, found String")]
    [InlineData("function Go()\n  Confirm.Open()\n", "E0206", "Confirm.Open is missing")]
    [InlineData("function Go()\n  Confirm.Close(1, 2)\n", "E0206", "Close takes at most 1 argument")]
    [InlineData("function Go()\n  Confirm.Close(value: 1)\n", "E0206", "has no parameter 'value'")]
    [InlineData("window Other\n  Button \"a\" => thisWindow.Close(1, 2)\n", "E0206", "takes at most 1 argument")]
    [InlineData("function Go()\n  Confirm.Wait(1)\n", "E0206", "Wait takes at most 0 arguments")]
    [InlineData("derive answer = Confirm.Ask(\"a\")\n", "E0304", "'Confirm.Ask', which suspends")]
    [InlineData("window Other\n  Text(Answer())\n\nfunction Answer() => \"{Confirm.Ask(\"a\")}\"\n", "E0304", "suspends (Confirm.Ask)")]
    [InlineData("derive answer = Confirm.Wait()\n", "E0304", "'Confirm.Wait', which suspends")]
    [InlineData("window Other\n  Text \"{thisWindow.Wait()}\"\n", "E0304", "which suspends")]
    public async Task Misuses_are_reported(string text, string code, string fragment)
        => await features.Single(windows + text, code, fragment);

    [Fact]
    public async Task Ask_works_through_an_alias()
    {
        await features.Single(LanguageFeatureFixture.Import + "derive answer = Kit.Confirm.Ask(\"a\")\n", "E0304", "suspends");
        await features.Single(LanguageFeatureFixture.Import + "function Go()\n  Kit.Confirm.Ask(1)\n", "E0301", "expected String");
    }

    [Fact]
    public async Task A_function_that_asks_may_not_run_in_a_binding()
        => await features.Single(windows + "derive answer = Check()\nfunction Check()\n  Confirm.Ask(\"a\")\n", "E0304", "must not call 'Check'");
}
