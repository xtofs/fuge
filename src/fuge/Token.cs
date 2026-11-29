public record struct Token(TokenClass TokenClass, string Value, (int Line, int Column) Pos)
{
    public static implicit operator (TokenClass TokenClass, string Value, (int Line, int Column) Pos)(Token value)
    {
        return (value.TokenClass, value.Value, value.Pos);
    }

    public static implicit operator Token((TokenClass TokenClass, string Value, (int Line, int Column) Pos) value)
    {
        return new Token(value.TokenClass, value.Value, value.Pos);
    }

    public readonly bool IsTrivia => TokenClass is TokenClass.WHITESPACE or TokenClass.COMMENT or TokenClass.NEWLINE;
}