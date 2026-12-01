namespace fuge.Parsing;

public static class Lexer
{
    public static Result<LexerResult, Diagnostics> Lex(Source source)
    {
        return Lex(source.Text);
    }

    public static Result<LexerResult, Diagnostics> Lex(string input)
    {
        var allTokens = TokenizeImpl(input).ToArray();
        var tokens = allTokens.Where(token => !token.IsTrivia && token.Class != TokenClass.ERROR).ToArray();
        var lineIndex = Enumerable.Range(0, input.Length)
            .Where(index => input[index] == '\n')
            .ToArray();
        var errors = allTokens
            .Where(token => token.Class == TokenClass.ERROR)
            .Select(token => new Diagnostic(
                "FUGE-LEX-001",
                DiagnosticSeverity.Error,
                $"Invalid character sequence '{token.Value.EscapeControlChars()}'.",
                token.Span))
            .ToArray();
        var result = new LexerResult(tokens, lineIndex);

        return errors.Length == 0
            ? new Success<LexerResult>(result)
            : new Failure<Diagnostics>(new Diagnostics(errors));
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
