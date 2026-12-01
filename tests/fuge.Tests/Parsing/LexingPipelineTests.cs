namespace fuge.Tests.Parsing;

using fuge.Parsing;

public sealed class LexingPipelineTests
{
    [Fact]
    public void CompilationStopsAtLexerDiagnostics()
    {
        var source = "func good() {\nentry:\n  @#$\n  ret\n}\n";
        var compilation = new Compilation(new Source("invalid.fuge", source));

        var lexing = Assert.IsType<Failure<Diagnostics>>(compilation.Lexing.Value);
        var parsing = Assert.IsType<Failure<Diagnostics>>(compilation.Parsing.Value);
        var typeAnalysis = Assert.IsType<Failure<Diagnostics>>(compilation.TypeAnalysis.Value);
        var resolution = Assert.IsType<Failure<Diagnostics>>(compilation.Resolution.Value);
        var verification = Assert.IsType<Failure<Diagnostics>>(compilation.Bound.Value);
        var c = Assert.IsType<Failure<Diagnostics>>(compilation.C.Value);
        var objectResult = Assert.IsType<Failure<Diagnostics>>(
            compilation.CompileToObject().Value);

        var diagnostic = Assert.Single(lexing.Value.Items);
        Assert.Equal("FUGE-LEX-001", diagnostic.Code);
        var start = source.IndexOf("@#$", StringComparison.Ordinal);
        Assert.Equal(new TextSpan(start, start + 3), diagnostic.Span);
        Assert.Equal("invalid.fuge(3,3)", compilation.GetPosition(diagnostic));
        Assert.Same(lexing.Value, parsing.Value);
        Assert.Same(parsing.Value, typeAnalysis.Value);
        Assert.Same(typeAnalysis.Value, resolution.Value);
        Assert.Same(resolution.Value, verification.Value);
        Assert.Same(verification.Value, c.Value);
        Assert.Same(c.Value, objectResult.Value);
    }

    [Fact]
    public void CollectsAllInvalidRuns()
    {
        var result = Lexer.Lex("@ bad #\n€");

        var failure = Assert.IsType<Failure<Diagnostics>>(result.Value);

        Assert.Collection(
            failure.Value.Items,
            diagnostic => Assert.Equal(new TextSpan(0, 1), diagnostic.Span),
            diagnostic => Assert.Equal(new TextSpan(6, 7), diagnostic.Span),
            diagnostic => Assert.Equal(new TextSpan(8, 9), diagnostic.Span));
    }
}
