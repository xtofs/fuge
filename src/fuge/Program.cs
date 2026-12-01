using fuge;
using fuge.Parsing;
using fuge.Verification;


var cmd = args.Length > 0 ? args[0] : "parse";
var path = args.Length > 1 ? args[1] : "../../../../../examples/pointer-example.fuge";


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

    case "types":
        TypesDemo(compilation);
        break;

    case "resolve":
        ResolveDemo(compilation);
        break;

    case "emit":
    case "c":
        EmitDemo(compilation);
        break;

    case "compile":
        CompileDemo(compilation, args.Length > 2 ? args[2] : null);
        break;

    default:
        Console.WriteLine($"Unknown command: {cmd}");
        break;
}

static void LexDemo(Compilation compilation)
{
    if (compilation.Lexing.Value is Failure<Diagnostics> failure)
    {
        PrintDiagnostics(compilation, failure.Value);
        Environment.ExitCode = 1;
        return;
    }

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
    if (compilation.Parsing.Value is Failure<Diagnostics> failure)
    {
        PrintDiagnostics(compilation, failure.Value);
        Environment.ExitCode = 1;
        return;
    }

    var module = compilation.Ast;
    {
        TreeFormatter.Write(module, Console.Out, compilation);
    }

}

static void PrintDiagnostics(Compilation compilation, Diagnostics diagnostics)
{
    foreach (var diagnostic in diagnostics.Items)
    {
        Console.Error.WriteLine(
            $"{compilation.GetPosition(diagnostic)}: "
            + $"{diagnostic.Code} {diagnostic.Severity}: {diagnostic.Message}");
    }
}

static void TypesDemo(Compilation compilation)
{
    switch (compilation.TypeAnalysis.Value)
    {
        case Success<CanonicalModule> success:
            foreach (var aggregate in success.Value.Aggregates.Values.OrderBy(type => type.Name))
            {
                Console.WriteLine($"{aggregate.Kind} {aggregate.DisplayName}");
            }

            foreach (var (function, signature) in success.Value.Functions)
            {
                var parameters = string.Join(", ", signature.Parameters.Select(type => type.DisplayName));
                var result = signature.ReturnType?.DisplayName ?? "void";
                Console.WriteLine($"func {function.Name}({parameters}) -> {result}");
            }
            break;

        case Failure<Diagnostics> failure:
            foreach (var diagnostic in failure.Value.Items)
            {
                Console.WriteLine(
                    $"{compilation.GetPosition(diagnostic)}: "
                    + $"{diagnostic.Code} {diagnostic.Severity}: {diagnostic.Message}");
            }
            break;
    }
}

static void ResolveDemo(Compilation compilation)
{
    switch (compilation.Resolution.Value)
    {
        case Success<ResolvedModule> success:
            Console.WriteLine($"Resolved {success.Value.References.Count} references.");
            break;
        case Failure<Diagnostics> failure:
            foreach (var diagnostic in failure.Value.Items)
            {
                Console.WriteLine(
                    $"{compilation.GetPosition(diagnostic)}: "
                    + $"{diagnostic.Code} {diagnostic.Severity}: {diagnostic.Message}");
            }
            break;
    }
}

static void EmitDemo(Compilation compilation)
{
    switch (compilation.C.Value)
    {
        case Success<string> success:
            Console.Write(success.Value);
            break;
        case Failure<Diagnostics> failure:
            foreach (var diagnostic in failure.Value.Items)
            {
                Console.Error.WriteLine(
                    $"{compilation.GetPosition(diagnostic)}: "
                    + $"{diagnostic.Code} {diagnostic.Severity}: {diagnostic.Message}");
            }
            Environment.ExitCode = 1;
            break;
    }
}

static void CompileDemo(Compilation compilation, string? outputPath)
{
    var result = compilation.CompileObject(outputPath);
    if (result.Value is Failure<Diagnostics> failure)
    {
        foreach (var diagnostic in failure.Value.Items)
        {
            Console.Error.WriteLine(
                $"{compilation.GetPosition(diagnostic)}: "
                + $"{diagnostic.Code} {diagnostic.Severity}: {diagnostic.Message}");
        }

        Environment.ExitCode = 1;
        return;
    }

    var compilationResult = ((Success<ObjectCompilationResult>)result.Value).Value;
    Console.Out.Write(compilationResult.StandardOutput);
    Console.Error.Write(compilationResult.StandardError);
    Environment.ExitCode = compilationResult.ExitCode;
    if (compilationResult.ExitCode == 0)
    {
        Console.WriteLine($"Compiled: {compilationResult.ObjectPath}");
    }
}