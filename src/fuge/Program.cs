using fuge.Parsing;

var path = args.Length > 0 ? args[0] : "../../../../../example.fuge";

var tokens = Tokenizer.TokenizeFile(path).ToArray();

// foreach (var token in tokens)
// {
//     Console.WriteLine($"{token.Class,-10} {$"`{token.Value.EscapeControlChars()}`",-20}  {path}{token.Pos}");
// }

if (Grammar.Module(tokens, out var module, out var remaining) && remaining.IsEmpty)
{
    Console.WriteLine("Parsed successfully");
    Console.WriteLine(string.Join("\n", module));
}
else
{
    Console.WriteLine("Failed to parse");
    if (!remaining.IsEmpty)
    {
        Console.WriteLine($"Unexpected token {remaining[0]}");
    }
}
