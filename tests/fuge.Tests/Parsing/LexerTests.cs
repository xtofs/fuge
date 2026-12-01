namespace fuge.Tests.Parsing;

using fuge.Parsing;

public sealed class LexerTests
{
    [Fact]
    public void LexTracksTokenSpansAndNewLines()
    {
        var result = Lexer.Lex("alpha\r\nbeta\ngamma");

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
        var result = Lexer.Lex("alpha\r\nbeta\ngamma");

        Assert.Equal((expectedLine, expectedColumn), result.GetLineColumn(index));
    }

    [Fact]
    public void GetLineColumnRejectsNegativeCharacterIndex()
    {
        var result = Lexer.Lex(string.Empty);

        Assert.Throws<ArgumentOutOfRangeException>(() => result.GetLineColumn(-1));
    }
}
