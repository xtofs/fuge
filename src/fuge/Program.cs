using fuge;
using fuge.Parsing;
using fuge.Verification;
using System.Diagnostics;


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
    if (compilation.C.Value is Failure<Diagnostics> failure)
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

    var success = (Success<string>)compilation.C.Value;
    var cPath = Path.GetTempFileName();
    var compiler = Environment.GetEnvironmentVariable("FUGE_CC")
        ?? Environment.GetEnvironmentVariable("CC")
        ?? "cc";
    var executable = outputPath
        ?? Path.Combine(
            Environment.CurrentDirectory,
            $"{Path.GetFileNameWithoutExtension(compilation.Source.Path)}.o");

    try
    {
        File.WriteAllText(cPath, success.Value);
        var startInfo = new ProcessStartInfo
        {
            FileName = compiler,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        startInfo.ArgumentList.Add("-std=c11");
        startInfo.ArgumentList.Add("-c");
        startInfo.ArgumentList.Add("-fwrapv");
        startInfo.ArgumentList.Add("-fno-strict-aliasing");
        startInfo.ArgumentList.Add("-fno-delete-null-pointer-checks");
        startInfo.ArgumentList.Add("-x");
        startInfo.ArgumentList.Add("c");
        startInfo.ArgumentList.Add(cPath);
        startInfo.ArgumentList.Add("-o");
        startInfo.ArgumentList.Add(executable);

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException($"Could not start C compiler '{compiler}'.");
        var standardOutput = process.StandardOutput.ReadToEndAsync();
        var standardError = process.StandardError.ReadToEndAsync();
        process.WaitForExit();
        Console.Out.Write(standardOutput.GetAwaiter().GetResult());
        Console.Error.Write(standardError.GetAwaiter().GetResult());

        Environment.ExitCode = process.ExitCode;
        if (process.ExitCode == 0)
        {
            Console.WriteLine($"Compiled: {executable}");
        }
    }
    finally
    {
        File.Delete(cPath);
    }
}