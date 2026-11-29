using System.Text.RegularExpressions;


public enum TokenClass
{
    WHITESPACE,
    NEWLINE,
    COMMENT,
    INT,
    FLOAT,
    IDENT,
    PUNCT,
}

// WHITESPACE  = (U+0020 | U+0009)+
// COMMENT     = ";" (any character except U+000A)*
// NEWLINE     = U+000A | U+000D U+000A

// WORD        = name ("::" name)? ("." ("s" | "u"))?
// INT         = "-"? digits | "0x" hexdigit+
// FLOAT       = "-"? digits "." digits (("e" | "E") ("+" | "-")? digits)?
// PUNCTUATOR  = "{" | "}" | "(" | ")" | "[" | "]" | "," | ":" | "=" | "->"

// fragment name     = (letter | "_") (letter | digit | "_")*
// fragment digits   = digit+
// fragment letter   = "A".."Z" | "a".."z"
// fragment digit    = "0".."9"
// fragment hexdigit = digit | "A".."F" | "a".."f"


internal static partial class Patterns
{
    private const string PATTERNS = """
    \G((?<WHITESPACE>[\ \t]+)
      |(?<COMMENT> ;[^\n]*)
      |(?<NEWLINE> (\n|\r\n))
      |(?<IDENT>   [a-zA-Z_][a-zA-Z0-9_]*(::[a-zA-Z_][a-zA-Z0-9_]*)?(\.([su]))?)    
      |(?<INT>     [-]?[0-9]+|0x[0-9a-fA-F]+)
      |(?<FLOAT>   [-]?[0-9]+\.[0-9]+([eE][+-]?[0-9]+)?)
      |(?<PUNCT>   [{}()\[\],:=]|->)
    )
    """;

    [GeneratedRegex(PATTERNS, RegexOptions.ExplicitCapture | RegexOptions.IgnorePatternWhitespace)]
    public static partial Regex Tokens { get; }
}
