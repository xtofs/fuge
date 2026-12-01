namespace fuge;

using fuge.AST;


/// <summary>
/// Symbols are small classes created by the verifier's first pass: StructSymbol (with its field list), FunctionSymbol (with its signature), LocalSymbol/ParamSymbol (with their type), and LabelSymbol. A per-function scope maps names to locals and labels, and a module scope maps names to types and functions. The emitter's name mangling can key off symbols rather than strings, which also takes care of collisions between namespaces.
/// </summary>
public closed record Symbol { }
public sealed record StructSymbol(string Name, VarDecl[] Fields) : Symbol { }
public sealed record FunctionSymbol(string Name, VarDecl[] Params, TypeRef? ReturnType) : Symbol { }
public sealed record LocalSymbol(string Name, TypeRef Type) : Symbol { }
public sealed record ParamSymbol(string Name, TypeRef Type) : Symbol { }
public sealed record LabelSymbol(string Name) : Symbol { }
public sealed record TypeSymbol(string Name) : Symbol { }

public sealed class VerifiedModule
{
    internal VerifiedModule(Module ast, IReadOnlyDictionary<Node, Symbol> resolved)
    {
        Ast = ast;
        Resolved = resolved;
    }

    public Module Ast { get; }

    public IReadOnlyDictionary<Node, Symbol> Resolved { get; }

    public Symbol Resolve(Operand o)
    {
        if (Resolved.TryGetValue(o, out var symbol))
        {
            return symbol;
        }
        throw new KeyNotFoundException($"Operand not resolved: {o}");
    }

    public FunctionSymbol Resolve(Call call)
    {
        if (Resolved.TryGetValue(call, out var symbol) && symbol is FunctionSymbol fs)
        {
            return fs;
        }
        throw new KeyNotFoundException($"Call not resolved: {call}");
    }
    public TypeSymbol TypeOf(Operand o)
    {
        if (Resolved.TryGetValue(o, out var symbol) && symbol is TypeSymbol ts)
        {
            return ts;
        }
        throw new KeyNotFoundException($"Operand not resolved to a type: {o}");
    }
}


static class Verifier
{
    public static Result<VerifiedModule, Diagnostics> Verify(Module ast) { throw new NotImplementedException(); }

    public static void Emit(VerifiedModule m, TextWriter tw) { throw new NotImplementedException(); }
}

public record Diagnostics(string Summary, (int Line, int Column) Locations);


public record Success<T>(T Value);
public record Failure(string Message);

public union Result<TSuccess, TFailure>(Success<TSuccess>, Failure);