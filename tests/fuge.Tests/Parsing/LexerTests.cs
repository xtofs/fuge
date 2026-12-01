namespace fuge.Tests.Parsing;

using fuge.Parsing;

public sealed class LexerTests
{
    [Fact]
    public void LexTracksTokenSpansAndNewLines()
    {
        var result = Lex("alpha\r\nbeta\ngamma");

        Assert.Equal([6, 11], result.LineIndex);
        Assert.Collection(
            result.Tokens,
            token =>
            {
                Assert.Equal(TokenClass.IDENT, token.Class);
                Assert.Equal("alpha", token.Value);
                Assert.Equal(new TextSpan(0, 5), token.Span);
            },
            token =>
            {
                Assert.Equal(TokenClass.NEWLINE, token.Class);
                Assert.Equal(new TextSpan(5, 7), token.Span);
            },
            token =>
            {
                Assert.Equal(TokenClass.IDENT, token.Class);
                Assert.Equal("beta", token.Value);
                Assert.Equal(new TextSpan(7, 11), token.Span);
            },
            token =>
            {
                Assert.Equal(TokenClass.NEWLINE, token.Class);
                Assert.Equal(new TextSpan(11, 12), token.Span);
            },
            token =>
            {
                Assert.Equal(TokenClass.IDENT, token.Class);
                Assert.Equal("gamma", token.Value);
                Assert.Equal(new TextSpan(12, 17), token.Span);
            });
    }

    [Theory]
    [InlineData(0, 1, 1)]
    [InlineData(5, 1, 6)]
    [InlineData(6, 1, 7)]
    [InlineData(7, 2, 1)]
    [InlineData(11, 2, 5)]
    [InlineData(12, 3, 1)]
    [InlineData(17, 3, 6)]
    public void GetLineColumnMapsCharacterIndex(int index, int expectedLine, int expectedColumn)
    {
        var result = Lex("alpha\r\nbeta\ngamma");

        Assert.Equal((expectedLine, expectedColumn), result.GetLineColumn(index));
    }

    [Fact]
    public void GetLineColumnRejectsNegativeCharacterIndex()
    {
        var result = Lex(string.Empty);

        Assert.Throws<ArgumentOutOfRangeException>(() => result.GetLineColumn(-1));
    }

    [Fact]
    public void LexReturnsErrorTokensAndContinues()
    {
        var lexing = Lexer.Lex("alpha @#$\nbeta €");
        var failure = Assert.IsType<Failure<Diagnostics>>(lexing.Value);

        Assert.Collection(
            failure.Value.Items,
            diagnostic =>
            {
                Assert.Equal("FUGE-LEX-001", diagnostic.Code);
                Assert.Contains("@#$", diagnostic.Message);
                Assert.Equal(new TextSpan(6, 9), diagnostic.Span);
            },
            diagnostic =>
            {
                Assert.Equal("FUGE-LEX-001", diagnostic.Code);
                Assert.Contains("€", diagnostic.Message);
                Assert.Equal(new TextSpan(15, 16), diagnostic.Span);
            });
    }

    [Theory]
    [InlineData("-x", "-", 0, 1)]
    [InlineData("\0name", "\0", 0, 1)]
    [InlineData("\rname", "\r", 0, 1)]
    public void LexDoesNotStopAtMalformedValidStart(
        string source,
        string expectedValue,
        int expectedStart,
        int expectedEnd)
    {
        var failure = Assert.IsType<Failure<Diagnostics>>(Lexer.Lex(source).Value);
        var token = failure.Value.Items[0];

        Assert.Equal("FUGE-LEX-001", token.Code);
        Assert.Contains(expectedValue.EscapeControlChars(), token.Message);
        Assert.Equal(new TextSpan(expectedStart, expectedEnd), token.Span);
        Assert.Equal(DiagnosticSeverity.Error, token.Severity);
    }

    [Fact]
    public void LexGroupsMalformedStartWithAdjacentInvalidCharacters()
    {
        var failure = Assert.IsType<Failure<Diagnostics>>(Lexer.Lex("@-#name").Value);
        var diagnostic = Assert.Single(failure.Value.Items);
        Assert.Contains("@-#", diagnostic.Message);
        Assert.Equal(new TextSpan(0, 3), diagnostic.Span);
    }

    private static LexerResult Lex(string source)
    {
        return Assert.IsType<Success<LexerResult>>(Lexer.Lex(source).Value).Value;
    }
}
