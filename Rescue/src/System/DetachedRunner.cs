namespace Markwardt.AutoSystem.Rescue;

/// <summary>Runs programs with an input of their own, so that none of them takes keys from the app or changes how its terminal behaves.</summary>
internal sealed class DetachedRunner(IProcessRunner runner) : IProcessRunner
{
    /// <inheritdoc />
    public Task<ProcessResult> Run(string file, IEnumerable<string> arguments, ProcessOptions? options = null, CancellationToken cancellation = default)
        => runner.Run(file, arguments, (options ?? new ProcessOptions()) with { Input = options?.Input ?? "" }, cancellation);
}
