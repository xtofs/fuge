namespace fuge.Parsing;

using System.Text.RegularExpressions;

internal static partial class Patterns
{
    private const string PATTERNS = """
    \G((?<WHITESPACE>[\ \t]+)
      |(?<COMMENT> ;[^\n]*)
      |(?<NEWLINE> (\n|\r\n))
      |(?<FLOAT>   [-]?[0-9]+\.[0-9]+([eE][+-]?[0-9]+)?)
      |(?<INT>     0x[0-9a-fA-F]+|[-]?[0-9]+)
      |(?<QNAME>   [a-zA-Z_][a-zA-Z0-9_]*(::[a-zA-Z_][a-zA-Z0-9_]*(\.([su]))?|\.([su])))
      |(?<IDENT>   [a-zA-Z_][a-zA-Z0-9_]*)
      |(?<PUNCT>   [{}()\[\],:=]|->)
      |(?<ERROR>   (?:[^a-zA-Z0-9_\ \t\r\n;{}()\[\],:=-]|-(?!>|[0-9])|\r(?!\n))+)
    )
    """;

    [GeneratedRegex(PATTERNS, RegexOptions.ExplicitCapture | RegexOptions.IgnorePatternWhitespace)]
    public static partial Regex Tokens { get; }
}
