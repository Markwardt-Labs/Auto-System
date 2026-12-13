namespace Markwardt.ControlScript;

/// <summary>
/// The parts of a running instance that a hot reload works on.
/// </summary>
internal interface IReloadTarget : IEntityContext
{
    /// <summary>
    /// Gets the resolved absolute path of the entry file.
    /// </summary>
    string File { get; }

    /// <summary>
    /// Gets or sets the running program.
    /// </summary>
    IScriptProgram Program { get; set; }

    /// <summary>
    /// Gets or sets the evaluated <c>application</c> entity of the running program.
    /// </summary>
    ApplicationDefinition? Application { get; set; }

    /// <summary>
    /// Gets the grant the instance is enforced with, which a reload cannot widen.
    /// </summary>
    PermissionGrant Grant { get; }

    /// <summary>
    /// Gets the loader that reads the files again.
    /// </summary>
    IProgramLoader Loader { get; }

    /// <summary>
    /// Gets the load options of the instance.
    /// </summary>
    ProgramLoadOptions LoadOptions { get; }

    /// <summary>
    /// Gets the entities of the instance.
    /// </summary>
    IEntityHost Entities { get; }

    /// <summary>
    /// Gets the UI runtime of the running program.
    /// </summary>
    IUiRuntime? Ui { get; }

    /// <summary>
    /// Gets whether the runtime is headless and never approves anything by itself.
    /// </summary>
    bool NeverApproves { get; }

    /// <summary>
    /// Analyzes a loaded program from its snapshot.
    /// </summary>
    /// <param name="program">The program.</param>
    /// <param name="cancellation">Cancels the analysis.</param>
    /// <returns>The analysis.</returns>
    ValueTask<AnalysisResult> Analyze(IScriptProgram program, CancellationToken cancellation = default);

    /// <summary>
    /// Evaluates the <c>application</c> entity of a program in a context without permissions.
    /// </summary>
    /// <param name="program">The program.</param>
    /// <param name="cancellation">Cancels the evaluation.</param>
    /// <returns>The entity, or <see langword="null" />.</returns>
    ValueTask<ApplicationDefinition?> EvaluateApplication(IScriptProgram program, CancellationToken cancellation = default);

    /// <summary>
    /// Creates the UI runtime of a program.
    /// </summary>
    /// <param name="program">The program.</param>
    /// <returns>The runtime, which has not opened anything.</returns>
    IUiRuntime CreateUi(IScriptProgram program);

    /// <summary>
    /// Makes a UI runtime the current one.
    /// </summary>
    /// <param name="ui">The runtime.</param>
    void UseUi(IUiRuntime ui);

    /// <summary>
    /// Asks the user to approve a new version while the running one stays active.
    /// </summary>
    /// <param name="decision">The trust decision.</param>
    /// <param name="declared">The permissions the new version declares, or <see langword="null" /> when it declares none.</param>
    /// <param name="reason">Why approval is needed.</param>
    /// <param name="isReload">Whether this is a reload.</param>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>Whether the user approved.</returns>
    ValueTask<bool> RequestApproval(TrustDecision decision, IReadOnlyList<string>? declared, string reason, bool isReload, CancellationToken cancellation = default);

    /// <summary>
    /// Writes a log entry.
    /// </summary>
    /// <param name="level">The member name of <c>LogLevel</c>.</param>
    /// <param name="message">The message.</param>
    /// <param name="error">The error behind an error entry, or <see langword="null" />.</param>
    void Log(string level, string message, ErrorValue? error = null);
}
