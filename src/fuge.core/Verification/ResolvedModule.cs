namespace fuge.Verification;

using fuge.AST;

public readonly struct ReferenceKey
{
    public ReferenceKey(Node owner, int index = 0)
    {
        Owner = owner ?? throw new ArgumentNullException(nameof(owner));
        Index = index;
    }

    public Node Owner { get; }
    public int Index { get; }

    public override bool Equals(object? obj)
    {
        return obj is ReferenceKey other
            && ReferenceEquals(Owner, other.Owner)
            && Index == other.Index;
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(RuntimeHelpers.GetHashCode(Owner), Index);
    }

    private static class RuntimeHelpers
    {
        public static int GetHashCode(object value)
        {
            return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(value);
        }
    }
}

public sealed record ResolvedModule
{
    public required CanonicalModule Canonical { get; init; }

    public required IReadOnlyDictionary<ReferenceKey, Symbol> References { get; init; }

    public T Resolve<T>(Node owner, int index = 0)
        where T : Symbol
    {
        var key = new ReferenceKey(owner, index);
        if (References.TryGetValue(key, out var symbol) && symbol is T typed)
        {
            return typed;
        }

        throw new KeyNotFoundException(
            $"No {typeof(T).Name} is resolved for '{owner.NodeLabel}' reference {index}.");
    }

    public AggregateSymbol ResolveAggregate(Field field)
    {
        return Resolve<AggregateSymbol>(field);
    }

    public AggregateSymbol ResolveAggregate(NamedTypeRef type)
    {
        return Resolve<AggregateSymbol>(type);
    }

    public FieldSymbol ResolveField(Field field)
    {
        return Resolve<FieldSymbol>(field, 1);
    }

    public FunctionSymbol ResolveFunction(Call call)
    {
        return Resolve<FunctionSymbol>(call);
    }

    public VariableSymbol ResolveVariable(Var variable)
    {
        return Resolve<VariableSymbol>(variable);
    }

    public VariableSymbol ResolveVariableSymbol(Addr address)
    {
        return Resolve<VariableSymbol>(address);
    }

    public CanonicalType ResolveOperandType(Operand operand)
    {
        return operand switch
        {
            Var variable => ResolveVariable(variable).Type,
            Int => CanonicalTypes.I64,
            Float => CanonicalTypes.F64,
            _ => throw new NotSupportedException(),
        };
    }

    public VariableSymbol ResolveAssignment(Instruction instruction)
    {
        return Resolve<VariableSymbol>(instruction);
    }

    public LabelSymbol ResolveLabel(Terminator terminator, int index = 0)
    {
        return Resolve<LabelSymbol>(terminator, index);
    }
}
