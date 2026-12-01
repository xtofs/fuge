namespace fuge.Parsing;

public readonly record struct LexerResult(Token[] Tokens, int[] LineIndex)
{
    public (int Line, int Column) GetLineColumn(int characterIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(characterIndex);

        var match = Array.BinarySearch(LineIndex, characterIndex);
        var newLinesBefore = match >= 0 ? match : ~match;
        var previousNewLine = newLinesBefore > 0 ? LineIndex[newLinesBefore - 1] : -1;

        return (newLinesBefore + 1, characterIndex - previousNewLine);
    }
}
