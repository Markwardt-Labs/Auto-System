namespace Markwardt.ControlScript;

/// <summary>
/// One command of the <c>ctrl</c> command line.
/// </summary>
internal interface ICommand
{
    /// <summary>
    /// Gets the shape of the command.
    /// </summary>
    CommandSpec Spec { get; }

    /// <summary>
    /// Runs the command.
    /// </summary>
    /// <param name="invocation">The parsed arguments and streams.</param>
    /// <param name="cancellation">Cancelled on interruption.</param>
    /// <returns>The process exit code.</returns>
    ValueTask<int> Run(CommandInvocation invocation, CancellationToken cancellation = default);
}
