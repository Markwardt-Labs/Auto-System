namespace Markwardt.ControlScript;

/// <summary>
/// Parses source text into a <see cref="ParsedSource" /> that also carries tokens and comments.
/// </summary>
internal interface ISourceReader
{
    /// <summary>
    /// Parses a source text as a module.
    /// </summary>
    /// <param name="source">The source text.</param>
    /// <returns>The parsed source.</returns>
    ParsedSource Read(SourceText source);

    /// <summary>
    /// Parses a text as a module.
    /// </summary>
    /// <param name="path">The path used in spans.</param>
    /// <param name="text">The text.</param>
    /// <returns>The parsed source.</returns>
    ParsedSource Read(string path, string text);
}

/// <inheritdoc />
internal sealed class SourceReader(ISourceParser parser, ILexer lexer, ISyntaxWalker walker) : ISourceReader
{
    /// <inheritdoc />
    public ParsedSource Read(SourceText source)
    {
        ParseResult parse = parser.Parse(source, ParseMode.Module);
        LexResult lexed = lexer.Tokenize(source, new DiagnosticCollector());
        return new(source, parse, lexed.Tokens, walker);
    }

    /// <inheritdoc />
    public ParsedSource Read(string path, string text)
        => Read(new SourceText(path, text.TrimStart('﻿')));
}
