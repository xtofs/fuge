namespace fuge.Verification;

using fuge.AST;

public sealed record CanonicalModule
{
    public required Module Ast { get; init; }

    public required IReadOnlyDictionary<string, AggregateType> Aggregates { get; init; }

    public required IReadOnlyDictionary<TypeRef, CanonicalType> Types { get; init; }

    public required IReadOnlyDictionary<FuncDecl, FunctionSignature> Functions { get; init; }
}
