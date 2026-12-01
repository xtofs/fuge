namespace fuge.Parsing;

public record struct Token(TokenClass Class, string Value, TextSpan Span)
{
    public static implicit operator (TokenClass TokenClass, string Value, TextSpan Span)(Token value)
    {
        return (value.Class, value.Value, value.Span);
    }

    public static implicit operator Token((TokenClass TokenClass, string Value, TextSpan Span) value)
    {
        return new Token(value.TokenClass, value.Value, value.Span);
    }

    public readonly bool IsTrivia => Class is TokenClass.WHITESPACE or TokenClass.COMMENT;
}