namespace fuge;

public sealed record CompilerOptions
{
    public required string Executable { get; init; }
    public string Standard { get; init; } = "c11";
    public bool Optimize { get; init; } = true;
    public IReadOnlyList<string> AdditionalArguments { get; init; } = [];
}
