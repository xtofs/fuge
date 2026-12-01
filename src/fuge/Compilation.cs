namespace fuge;

using fuge.AST;
using fuge.Parsing;


public sealed class Compilation
{
    public Source Source { get; }
    readonly Lazy<LexerResult> _lexerResult;
    readonly Lazy<Module> _ast;
    readonly Lazy<Result<VerifiedModule, Diagnostics>> _bound;

    public LexerResult LexerResult => _lexerResult.Value;
    public Token[] Tokens => LexerResult.Tokens;
    public int[] LineIndex => LexerResult.LineIndex;
    public Module Ast => _ast.Value;
    public Result<VerifiedModule, Diagnostics> Bound => _bound.Value;

    public Compilation(Source source)
    {
        Source = source;
        _lexerResult = new(() => Lexer.Lex(Source));
        _ast = new(() => Grammar.Parse(Tokens));
        _bound = new(() => Verifier.Verify(Ast));
    }

    public string GetPosition(Node node)
    {
        return GetPosition(node.Span);
    }

    public string GetPosition(Diagnostic diagnostic)
    {
        return GetPosition(diagnostic.Span);
    }

    public string GetPosition(TextSpan span)
    {
        var (line, column) = LexerResult.GetLineColumn(span.Start);
        return $"{Source.Path}({line}, {column})";
    }
}
