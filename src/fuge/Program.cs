using fuge.Lowering;
using fuge.Parsing;

var cmd = args.Length > 0 ? args[0] : "tokenize";
var path = args.Length > 1 ? args[1] : "../../../../../example.fuge";

switch (cmd)
{
    case "tokenize":
        TokenizeDemo(path);
        break;
    case "parse":
        ParseDemo(path);
        break;

    case "print":
        WriteDemo(path);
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
}

static void WriteDemo(string path)
{
    var writer = new CPrinter(Console.Out);


    var expr = new CBinary(CBinOp.Mul, new CIntLit(42, CType.Int32), new CBinary(CBinOp.Add, new CLocal("x"), new CIntLit(42, CType.Int32)));
    writer.Expr(expr, 0);
    Console.WriteLine();

    expr = new CBinary(CBinOp.Add, new CIntLit(42, CType.Int32), new CBinary(CBinOp.Add, new CLocal("x"), new CIntLit(42, CType.Int32)));
    writer.Expr(expr, 0);
    Console.WriteLine();
}

