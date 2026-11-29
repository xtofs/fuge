var path = args.Length > 0 ? args[0] : "../../../../../example.fuge";

var tokens = Tokenizer.TokenizeFile(path);
foreach (var token in tokens)
{
    if (token.IsTrivia) { continue; }
    Console.WriteLine($"{token.TokenClass,-10} {$"`{token.Value.EscapeControlChars()}`",-20}  {path}{token.Pos}");
}
