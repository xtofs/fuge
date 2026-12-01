namespace fuge.Verification;

using fuge.AST;

public abstract record Symbol;

public sealed record AggregateSymbol(
    string Name,
    AggregateType Type,
    Decl Declaration) : Symbol;

public sealed record FieldSymbol(
    string Name,
    CanonicalType Type,
    VarDecl Declaration) : Symbol;

public sealed record FunctionSymbol(
    string Name,
    FunctionSignature Signature,
    FuncDecl Declaration) : Symbol;

public sealed record VariableSymbol(
    string Name,
    CanonicalType Type,
    VarDecl Declaration,
    bool IsParameter,
    bool IsSlot) : Symbol;

public sealed record LabelSymbol(string Name, Block Declaration) : Symbol;
