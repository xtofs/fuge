namespace fuge.Parsing;

using System.Text.RegularExpressions;

public static class Tokenizer
{
    public static IEnumerable<Token> Tokenize(string input)
    {
        return TokenizeImpl(input).Where(t => !t.IsTrivia);
    }

    private static IEnumerable<Token> TokenizeImpl(string input)
    {
        var line = 1;
        var column = 1;

        var match = Patterns.Tokens.Match(input);
        while (match.Success)
        {
            var group = match.Groups.Values.Skip(1).Single(g => g.Success);
            var klass = Enum.Parse<TokenClass>(group.Name);
            yield return (klass, match.Value, (line, column));

            UpdatePosition(match, ref line, ref column);

            match = match.NextMatch();
        }
    }

    private static void UpdatePosition(Match match, ref int line, ref int column)
    {
        var value = match.ValueSpan;
        var ix = 0;
        while ((ix = value.IndexOf('\n')) >= 0)
        {
            line += 1;
            column = 1;
            value = value[(ix + 1)..];
        }
        column += value.Length;
    }

    public static IEnumerable<Token> TokenizeFile(string path)
    {
        return Tokenize(File.ReadAllText(path));
    }
}
