namespace Markwardt.ControlScript;

/// <summary>
/// Compiles function bodies to bytecode.
/// </summary>
internal interface IBytecodeCompiler
{
    /// <summary>
    /// Compiles a body, once for each declaration.
    /// </summary>
    /// <param name="parameters">The parameters.</param>
    /// <param name="body">The statement body, or <see langword="null" />.</param>
    /// <param name="expression">The expression body of a lambda, or <see langword="null" />.</param>
    /// <returns>The compiled body, or <see langword="null" /> when the interpreter has to run it.</returns>
    CompiledBody? Compile(IReadOnlyList<ParameterSyntax> parameters, BodySyntax? body, ExpressionSyntax? expression);
}

/// <summary>
/// The default compiler.
/// </summary>
/// <param name="evaluator">Gives the values of literals.</param>
/// <param name="walker">Looks through the syntax.</param>
internal sealed class BytecodeCompiler(IEvaluator evaluator, ISyntaxWalker walker) : IBytecodeCompiler
{
    private readonly ConcurrentDictionary<SyntaxNode, CompiledBody?> cache = new(ReferenceEqualityComparer.Instance);

    /// <inheritdoc />
    public CompiledBody? Compile(IReadOnlyList<ParameterSyntax> parameters, BodySyntax? body, ExpressionSyntax? expression)
    {
        SyntaxNode key = (SyntaxNode?)body ?? expression!;
        if (!cache.TryGetValue(key, out CompiledBody? compiled))
        {
            compiled = cache.GetOrAdd(key, Build(parameters, body, expression));
        }

        // A _ lambda gets its parameter list anew each time it is made, so lists are compared by what they hold.
        return compiled is null || ReferenceEquals(compiled.Parameters, parameters) || compiled.Parameters.SequenceEqual(parameters) ? compiled : Build(parameters, body, expression);
    }

    private CompiledBody? Build(IReadOnlyList<ParameterSyntax> parameters, BodySyntax? body, ExpressionSyntax? expression)
    {
        HashSet<string> captured = new(StringComparer.Ordinal);
        while (true)
        {
            int known = captured.Count;
            BytecodeEmitter emitter = new(evaluator, walker, captured);
            CompiledBody? compiled = emitter.Emit(parameters, body, expression);

            // A name found to be captured after it was given a register means compiling again with a cell for it.
            if (compiled is null || captured.Count == known)
            {
                return compiled;
            }
        }
    }
}
