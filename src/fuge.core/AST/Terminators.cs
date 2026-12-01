namespace fuge.AST;

using fuge.Parsing;

/// <summary>
/// Base class for terminators in the control flow graph.
/// one of Jmp, Br, Switch, Ret, Trap
/// </summary>
public closed record Terminator() : Node
{
    public override string NodeLabel => throw new InvalidOperationException(); // $"{GetType().Name}";

    public override IReadOnlyList<Node> Children => [];
}
public sealed record Jmp(string Label) : Terminator
{
    public override string NodeLabel => $"Jmp {Label}";
}

public sealed record Br(Operand Operand, string TrueLabel, string FalseLabel) : Terminator
{
    public override IReadOnlyList<Node> Children => [Operand];

    public override string NodeLabel => $"Br True:{TrueLabel} False:{FalseLabel}";
}
public sealed record Switch(Operand Operand, string DefaultLabel, (long CaseValue, string Label)[] Cases) : Terminator
{
    public override IReadOnlyList<Node> Children => [Operand];

    public override string NodeLabel => $"Switch {DefaultLabel} {string.Join(", ", Cases.Select(c => $"{c.CaseValue}:{c.Label}"))}";
}

public sealed record Ret(Operand? Operand) : Terminator
{
    public override IReadOnlyList<Node> Children => Operand is null ? [] : [Operand];

    public override string NodeLabel => $"Ret";
}

public sealed record Trap() : Terminator
{
    public override string NodeLabel => $"Trap";
}


