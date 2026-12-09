namespace Markwardt.ControlScript.Tests;

internal sealed class FakeItemStream(params ScriptValue[] items) : HandleValue, IScriptStream
{
    private int next;

    public int Closed { get; private set; }

    public CancellationToken LastToken { get; private set; }

    public override string TypeName => "Stream";

    public ValueTask<ScriptValue?> Next(CancellationToken cancellation = default)
    {
        LastToken = cancellation;
        return ValueTask.FromResult<ScriptValue?>(next < items.Length ? items[next++] : null);
    }

    public ValueTask Close()
    {
        Closed++;
        return ValueTask.CompletedTask;
    }
}
