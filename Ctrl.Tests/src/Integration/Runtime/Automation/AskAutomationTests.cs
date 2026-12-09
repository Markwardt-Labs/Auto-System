namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class AskAutomationTests
{
    [Fact]
    public async Task ATestAnswersADialogWhileATaskWaitsInAsk()
    {
        await using AutomationHarness harness = new();
        TestReport report = await harness.RunSource("""
            window Confirm(message: String) hidden
              Column
                Text message
                Row
                  Button "Cancel" => thisWindow.Close(false)
                  Button "Delete" => thisWindow.Close(true)

            state deleted = false

            function DeleteAll() -> Boolean
              if Confirm.Ask("Delete everything?") == true
                deleted = true
              deleted

            window MainWindow
              Column
                Button "Clear" => DeleteAll()

            test ATaskStartedByTheTestGetsTheAnswer
              let task = Task.Start(DeleteAll)
              Automation.WaitUntil(() => Automation.Windows().Length == 2)
              Automation.Click(Automation.Windows()[1].DeleteButton)
              Assert(task.Wait())
              AssertEqual(1, Automation.Windows().Length)

            test ABlockedHandlerDoesNotBlockTheTest
              Automation.Click(MainWindow.ClearButton)
              Automation.WaitUntil(() => Automation.Windows().Length == 2)
              let dialog = Automation.Windows()[1]
              Automation.Click(dialog.CancelButton)
              Automation.WaitUntil(() => !dialog.IsOpen)
              AssertEqual(false, dialog.Wait())
              AssertEqual(false, deleted)

            test CancellingTheTaskClosesTheDialog
              let task = Task.Start(DeleteAll)
              Automation.WaitUntil(() => Automation.Windows().Length == 2)
              task.Cancel()
              Automation.WaitUntil(() => Automation.Windows().Length == 1)
              Automation.WaitUntil(() => task.IsCompleted)

            test ATestThatEndsWhileADialogIsOpenStillEnds
              Task.Start(DeleteAll)
              Automation.WaitUntil(() => Automation.Windows().Length == 2)
            """);
        Assert.True(report.Results.All(result => result.Passed), string.Join('\n', report.Results.Select(result => $"{result.Name}: {result.Passed} {result.Message} {result.Location}")));
        Assert.Equal(4, report.Results.Count);
    }
}
