namespace Markwardt.ControlScript.Tests;

internal sealed class FakeSlowStream : HandleValue, IScriptStream
{
    public TaskCompletionSource<ScriptValue?> Gate { get; } = new();

    public int Closed { get; private set; }

    public override string TypeName => "Stream";

    public async ValueTask<ScriptValue?> Next(CancellationToken cancellation = default)
        => await Gate.Task.WaitAsync(cancellation);

    public ValueTask Close()
    {
        Closed++;
        return ValueTask.CompletedTask;
    }
}
