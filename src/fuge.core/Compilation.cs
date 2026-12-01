namespace fuge;

using fuge.AST;
using fuge.Lowering;
using fuge.Parsing;
using fuge.Verification;


/// <summary>
/// Implementation of the compilation pipeline. 
/// Each step sets the corresponding property and requests data from previous steps (which are then in turn lasily created).
/// </summary>
public sealed class Compilation
{
    readonly Lazy<LexerResult> _lexerResult;
    readonly Lazy<Module> _ast;
    readonly Lazy<Result<CanonicalModule, Diagnostics>> _typeAnalysis;
    readonly Lazy<Result<ResolvedModule, Diagnostics>> _resolution;
    readonly Lazy<Result<string, Diagnostics>> _c;
    readonly Lazy<Result<VerifiedModule, Diagnostics>> _bound;

    /// <summary>
    /// set in the constructor.
    /// </summary>
    public Source Source { get; }

    /// <summary>
    /// The result of the lexical analysis step created layzily by calling Lexer.Lex on the source.
    /// </summary>
    public LexerResult LexerResult => _lexerResult.Value;

    /// <summary>
    /// The abstract syntax tree produced by the parsing step. 
    /// Lazily created by calling Grammar.Parse on the tokens from the lexical analysis step.
    /// </summary>
    public Module Ast => _ast.Value;

    public Result<CanonicalModule, Diagnostics> TypeAnalysis => _typeAnalysis.Value;

    public Result<ResolvedModule, Diagnostics> Resolution => _resolution.Value;

    public Result<string, Diagnostics> C => _c.Value;

    /// <summary>
    /// The result of the binding and verification step.
    /// Lazily created by calling Verifier.Verify on the abstract syntax tree.
    /// </summary>
    public Result<VerifiedModule, Diagnostics> Bound => _bound.Value;


    public Compilation(Source source)
    {
        Source = source;
        _lexerResult = new(() => Lexer.Lex(Source));
        _ast = new(() => Grammar.Parse(LexerResult.Tokens));
        _typeAnalysis = new(() => TypeCanonicalizer.Canonicalize(Ast));
        _resolution = new(() => Resolve(TypeAnalysis));
        _bound = new(() => Verifier.Verify(Ast));
        _c = new(() => EmitC(Bound, Source.Path));
    }

    private static Result<ResolvedModule, Diagnostics> Resolve(
        Result<CanonicalModule, Diagnostics> typeAnalysis)
    {
        return typeAnalysis.Value switch
        {
            Success<CanonicalModule> success => ResolutionPass.Resolve(success.Value),
            Failure<Diagnostics> failure => new Failure<Diagnostics>(failure.Value),
            _ => throw new InvalidOperationException(),
        };
    }

    private static Result<string, Diagnostics> EmitC(
        Result<VerifiedModule, Diagnostics> verification,
        string sourcePath)
    {
        return verification.Value switch
        {
            Success<VerifiedModule> success => new Success<string>(
                new CEmitter(success.Value.Resolved, sourcePath).Emit()),
            Failure<Diagnostics> failure => new Failure<Diagnostics>(failure.Value),
            _ => throw new InvalidOperationException(),
        };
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
