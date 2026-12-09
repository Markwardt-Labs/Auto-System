namespace Markwardt.ControlScript;

/// <summary>
/// Thrown by <c>Automation.Restart</c> to unwind the test body of the instance that is about to stop; the runner restarts the instance and continues the body in the new one. Script code cannot catch it.
/// </summary>
internal sealed class TestRestartException() : Exception("The test restarts its instance");
