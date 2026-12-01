namespace fuge.Parsing;

public static class Lexer
{
    public static LexerResult Lex(Source source)
    {
        return Lex(source.Text);
    }

    public static LexerResult Lex(string input)
    {
        var tokens = TokenizeImpl(input).Where(token => !token.IsTrivia).ToArray();
        var lineIndex = Enumerable.Range(0, input.Length)
            .Where(index => input[index] == '\n')
            .ToArray();

        return new LexerResult(tokens, lineIndex);
    }

    private static IEnumerable<Token> TokenizeImpl(string input)
    {
        var match = Patterns.Tokens.Match(input);
        while (match.Success)
        {
            var group = match.Groups.Values.Skip(1).Single(g => g.Success);
            var klass = Enum.Parse<TokenClass>(group.Name);
            var span = new TextSpan(match.Index, match.Index + match.Length);
            yield return new Token(klass, match.Value, span);

            match = match.NextMatch();
        }
    }
}
