namespace fuge;

using fuge.Parsing;

internal class Program
{
    private static void Main(string[] args)
    {
        var cmd = args.Length > 0 ? args[0] : "parse";
        var path = args.Length > 1 ? args[1] : "../../../../../examples/example1.fuge";

        switch (cmd)
        {
            case "tokenize":
                TokenizeDemo(path);
                break;
            case "parse":
                ParseDemo(path);
                break;

            case "write":
            case "print":
                // WriteDemo(path);
                break;

            case "demo":
                break;
        }

        static void TokenizeDemo(string path)
        {
            var tokens = Tokenizer.TokenizeFile(path).ToArray();
            foreach (var token in tokens)
            {
                Console.WriteLine($"{token.Class,-10} {$"`{token.Value.EscapeControlChars()}`",-20}  {path}{token.Pos}");
            }
        }

        static void ParseDemo(string path)
        {
            var tokens = Tokenizer.TokenizeFile(path).ToArray();
            if (Grammar.Module(tokens, out var module, out var remaining) && remaining.IsEmpty)
            {
                Console.WriteLine("Parsed successfully");
                TreeFormatter.Write(module, Console.Out);
            }
            else
            {
                Console.WriteLine("Failed to parse");
                if (!remaining.IsEmpty)
                {
                    Console.WriteLine($"Unexpected token {remaining[0]}");
                }
            }
        }
    }
}