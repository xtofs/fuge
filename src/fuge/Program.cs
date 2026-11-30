using fuge.Parsing;

var path = args.Length > 0 ? args[0] : "../../../../../example.fuge";

var tokens = Tokenizer.TokenizeFile(path);
foreach (var token in tokens)
{
    if (token.IsTrivia) { continue; }
    Console.WriteLine($"{token.Class,-10} {$"`{token.Value.EscapeControlChars()}`",-20}  {path}{token.Pos}");
}

var all = tokens.Where(t => !t.IsTrivia).ToArray();
if (Grammar.Module(all, out var module, out var remaining))
{
    Console.WriteLine("Parsed successfully");
    Console.WriteLine(string.Join("\n", module));
}
else
{
    Console.WriteLine("Failed to parse");
}
