namespace fuge;

using System.Diagnostics;
using fuge.AST;
using fuge.Lowering;
using fuge.Parsing;
using fuge.Verification;


/// <summary>
/// Implementation of the compilation pipeline.
/// Each step exposes the corresponding result and lazily requests data from
/// preceding stages.
/// </summary>
public sealed class Compilation
{
    readonly Lazy<Result<LexerResult, Diagnostics>> _lexing;
    readonly Lazy<Result<Module, Diagnostics>> _parsing;
    readonly Lazy<Result<CanonicalModule, Diagnostics>> _typeAnalysis;
    readonly Lazy<Result<ResolvedModule, Diagnostics>> _resolution;
    readonly Lazy<Result<string, Diagnostics>> _c;
    readonly Lazy<Result<VerifiedModule, Diagnostics>> _bound;

    /// <summary>
    /// set in the constructor.
    /// </summary>
    public Source Source { get; }

    /// <summary>
    /// The result of the lexical analysis step created layzily by calling Lexer.Lex on the source.
    /// </summary>
    public Result<LexerResult, Diagnostics> Lexing => _lexing.Value;

    public LexerResult LexerResult => Lexing.Value switch
    {
        Success<LexerResult> success => success.Value,
        _ => throw new InvalidOperationException("Lexer diagnostics must be handled before accessing tokens."),
    };

    /// <summary>
    /// The abstract syntax tree produced by the parsing step. 
    /// Lazily created by calling Grammar.Parse on the tokens from the lexical analysis step.
    /// </summary>
    public Result<Module, Diagnostics> Parsing => _parsing.Value;

    public Module Ast => Parsing.Value switch
    {
        Success<Module> success => success.Value,
        _ => throw new InvalidOperationException("Parser diagnostics must be handled before accessing the AST."),
    };

    public Result<CanonicalModule, Diagnostics> TypeAnalysis => _typeAnalysis.Value;

    public Result<ResolvedModule, Diagnostics> Resolution => _resolution.Value;

    public Result<string, Diagnostics> C => _c.Value;

    /// <summary>
    /// The result of the binding and verification step.
    /// Lazily created by calling Verifier.Verify on the abstract syntax tree.
    /// </summary>
    public Result<VerifiedModule, Diagnostics> Bound => _bound.Value;


    public Compilation(Source source)
    {
        Source = source;
        _lexing = new(() => Lex(Source));
        _parsing = new(() => Parse(Lexing));
        _typeAnalysis = new(() => AnalyzeTypes(Parsing));
        _resolution = new(() => Resolve(TypeAnalysis));
        _bound = new(() => Verify(Parsing));
        _c = new(() => EmitC(Bound, Source.Path));
    }

    private static Result<LexerResult, Diagnostics> Lex(Source source)
    {
        return Lexer.Lex(source);
    }

    private static Result<Module, Diagnostics> Parse(
        Result<LexerResult, Diagnostics> lexing)
    {
        if (lexing.Value is Failure<Diagnostics> failure)
        {
            return new Failure<Diagnostics>(failure.Value);
        }

        var tokens = ((Success<LexerResult>)lexing.Value).Value.Tokens;
        if (Grammar.Module(tokens, out var module, out var remaining)
            && remaining.IsEmpty)
        {
            return new Success<Module>(module);
        }

        var span = remaining.IsEmpty
            ? tokens.Length == 0
                ? new TextSpan(0, 0)
                : tokens[^1].Span
            : remaining[0].Span;
        return new Failure<Diagnostics>(
                new Diagnostics(
                    new Diagnostic(
                        "FUGE-PARSE-001",
                        DiagnosticSeverity.Error,
                        "Failed to parse module.",
                        span)));
    }

    private static Result<CanonicalModule, Diagnostics> AnalyzeTypes(
        Result<Module, Diagnostics> parsing)
    {
        return parsing.Value switch
        {
            Success<Module> success => TypeCanonicalizer.Canonicalize(success.Value),
            Failure<Diagnostics> failure => new Failure<Diagnostics>(failure.Value),
            _ => throw new InvalidOperationException(),
        };
    }

    private static Result<VerifiedModule, Diagnostics> Verify(
        Result<Module, Diagnostics> parsing)
    {
        return parsing.Value switch
        {
            Success<Module> success => Verifier.Verify(success.Value),
            Failure<Diagnostics> failure => new Failure<Diagnostics>(failure.Value),
            _ => throw new InvalidOperationException(),
        };
    }

    private static Result<ResolvedModule, Diagnostics> Resolve(
        Result<CanonicalModule, Diagnostics> typeAnalysis)
    {
        return typeAnalysis.Value switch
        {
            Success<CanonicalModule> success => ResolutionPass.Resolve(success.Value),
            Failure<Diagnostics> failure => new Failure<Diagnostics>(failure.Value),
            _ => throw new InvalidOperationException(),
        };
    }

    private static Result<string, Diagnostics> EmitC(
        Result<VerifiedModule, Diagnostics> verification,
        string sourcePath)
    {
        return verification.Value switch
        {
            Success<VerifiedModule> success => new Success<string>(
                new CEmitter(success.Value.Resolved, sourcePath).Emit()),
            Failure<Diagnostics> failure => new Failure<Diagnostics>(failure.Value),
            _ => throw new InvalidOperationException(),
        };
    }

    public string GetPosition(Node node)
    {
        return GetPosition(node.Span);
    }

    public string GetPosition(Diagnostic diagnostic)
    {
        return GetPosition(diagnostic.Span);
    }

    public string GetPosition(TextSpan span)
    {

        if (Lexing is Success<LexerResult> success)
        {
            var (line, column) = success.Value.GetLineColumn(span.Start);
            return $"{Source.Path}({line},{column})";
        }

        var (sLine, sColumn) = Source.PositionFromSource(span);
        return $"{Source.Path}({sLine},{sColumn})";
    }

    public Result<string, Diagnostics> EmitToFile(string outputPath)
    {
        if (string.IsNullOrWhiteSpace(outputPath))
        {
            throw new ArgumentException("Output path must not be empty.", nameof(outputPath));
        }

        if (C.Value is Failure<Diagnostics> failure)
        {
            return new Failure<Diagnostics>(failure.Value);
        }

        var fullPath = Path.GetFullPath(outputPath);
        var directory = Path.GetDirectoryName(fullPath);
        if (directory is not null)
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(fullPath, ((Success<string>)C.Value).Value);
        return new Success<string>(fullPath);
    }


    public Result<ObjectCompilationResult, Diagnostics> CompileToObject(
        string? outputPath = null,
        CompilerOptions? options = null)
    {
        if (C.Value is Failure<Diagnostics> failure)
        {
            return new Failure<Diagnostics>(failure.Value);
        }

        var generatedC = ((Success<string>)C.Value).Value;
        var compilerOptions = options
            ?? new CompilerOptions
            {
                Executable = Environment.GetEnvironmentVariable("FUGE_CC")
                    ?? Environment.GetEnvironmentVariable("CC")
                    ?? "cc",
            };
        var objectPath = outputPath
            ?? Path.Combine(
                Environment.CurrentDirectory,
                $"{Path.GetFileNameWithoutExtension(Source.Path)}.o");
        var temporaryCPath = Path.GetTempFileName();

        try
        {
            File.WriteAllText(temporaryCPath, generatedC);
            var startInfo = new ProcessStartInfo
            {
                FileName = compilerOptions.Executable,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };
            startInfo.ArgumentList.Add($"-std={compilerOptions.Standard}");
            startInfo.ArgumentList.Add("-c");
            if (compilerOptions.Optimize)
            {
                startInfo.ArgumentList.Add("-O2");
            }
            startInfo.ArgumentList.Add("-fwrapv");
            startInfo.ArgumentList.Add("-fno-strict-aliasing");
            startInfo.ArgumentList.Add("-fno-delete-null-pointer-checks");
            foreach (var argument in compilerOptions.AdditionalArguments)
            {
                startInfo.ArgumentList.Add(argument);
            }
            startInfo.ArgumentList.Add("-x");
            startInfo.ArgumentList.Add("c");
            startInfo.ArgumentList.Add(temporaryCPath);
            startInfo.ArgumentList.Add("-o");
            startInfo.ArgumentList.Add(objectPath);

            using var process = Process.Start(startInfo)
                ?? throw new InvalidOperationException(
                    $"Could not start C compiler '{compilerOptions.Executable}'.");
            var standardOutput = process.StandardOutput.ReadToEndAsync();
            var standardError = process.StandardError.ReadToEndAsync();
            process.WaitForExit();

            return new Success<ObjectCompilationResult>(
                new ObjectCompilationResult(
                    objectPath,
                    compilerOptions.Executable,
                    process.ExitCode,
                    standardOutput.GetAwaiter().GetResult(),
                    standardError.GetAwaiter().GetResult()));
        }
        finally
        {
            File.Delete(temporaryCPath);
        }
    }
}
