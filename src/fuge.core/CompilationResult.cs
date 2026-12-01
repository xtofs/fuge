namespace fuge;

public sealed record ObjectCompilationResult(
    string ObjectPath,
    string Compiler,
    int ExitCode,
    string StandardOutput,
    string StandardError);
