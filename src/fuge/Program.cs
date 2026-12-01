namespace fuge;

using fuge.Parsing;

internal class Program
{
    private static void Main(string[] args)
    {
        var cmd = args.Length > 0 ? args[0] : "parse";
        var path = args.Length > 1 ? args[1] : "../../../../../examples/example1.fuge";


        var compilation = new Compilation(Source.FromFile(path));

        switch (cmd)
        {
            case "tokenize":
            case "lex":
                LexDemo(compilation);
                break;

            case "parse":
            case "ast":
                ParseDemo(compilation);
                break;

            default:
                Console.WriteLine($"Unknown command: {cmd}");
                break;
        }

        static void LexDemo(Compilation compilation)
        {
            var path = compilation.Source.Path;
            var result = compilation.LexerResult;
            foreach (var token in result.Tokens)
            {
                var (line, column) = result.GetLineColumn(token.Span.Start);
                Console.WriteLine($"{token.Class,-10} {$"`{token.Value.EscapeControlChars()}`",-20}  {path}({line}, {column})");
            }
        }

        static void ParseDemo(Compilation compilation)
        {
            // TODO: Handle parse errors and diagnostics properly.

            var module = compilation.Ast;
            {
                TreeFormatter.Write(module, Console.Out, compilation);
            }
        }
    }
}