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
        var (Line, Column) = LexerResult.GetLineColumn(node.Span.Start);
        return $"{Source.Path}({Line}, {Column})";
    }
}
