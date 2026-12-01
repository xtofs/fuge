namespace fuge.AST;


/// <summary>
/// Represents an instruction in the intermediate representation, consisting of an optional identifier and a right-hand side expression.
/// </summary>
/// <param name="Identifier"></param>
/// <param name="Rhs"></param>
public sealed record Instruction(string? Identifier, Rhs Rhs) : Node
{
    public override string NodeLabel => $"Instruction {Identifier}";
    public override IReadOnlyList<Node> Children => [Rhs];
}

/// <summary>
/// Base class for instructions in the intermediate representation.
/// Represents the right-hand side of an instruction, which can be an operation, load, store, or other effect.
/// One of OperandRhs, UnaryOperation, BinaryOperation, Conversion, Load, Field, ElemAddr, Addr, SliceMake, SliceOf, SlicePtr, SliceLen, SliceSub, ElemLoad, Effect
/// </summary>
public closed record Rhs() : Node
{
    public override IReadOnlyList<Node> Children => [];
}

public sealed record OperandRhs(Operand Operand) : Rhs
{
    public override string NodeLabel => $"Operand";

    public override IReadOnlyList<Node> Children => [Operand];
}

public sealed record UnaryOperation(string Operator, Operand Operand) : Rhs
{
    public override string NodeLabel => $"Unary {Operator}";
    public override IReadOnlyList<Node> Children => [Operand];
}
public sealed record BinaryOperation(string Operator, Operand Left, Operand Right) : Rhs
{
    public override IReadOnlyList<Node> Children => [Left, Right];
    public override string NodeLabel => $"Binary {Operator}";
}
public sealed record Conversion(string Operator, TypeRef TargetType, Operand Operand) : Rhs
{
    public override string NodeLabel => $"Conversion {Operator}";
    public override IReadOnlyList<Node> Children => [TargetType, Operand];
}
public sealed record Load(TypeRef Type, Operand Address) : Rhs
{
    public override string NodeLabel => $"Load";

    public override IReadOnlyList<Node> Children => [Address, Type];
}

public sealed record Field(Operand Address, string StructName, string FieldName) : Rhs
{
    public override string NodeLabel => $"Field {StructName}.{FieldName}";
    public override IReadOnlyList<Node> Children => [Address];
}
public sealed record ElemAddr(Operand Address, TypeRef ElementType, Operand Index) : Rhs
{
    public override string NodeLabel => $"ElemAddr";

    public override IReadOnlyList<Node> Children => [Address, ElementType, Index];
}

public sealed record Addr(string Variable) : Rhs
{
    public override string NodeLabel => $"Addr {Variable}";
}

public sealed record SliceMake(Operand Pointer, Operand Length) : Rhs
{
    public override string NodeLabel => $"Slice::Make";
    public override IReadOnlyList<Node> Children => [Pointer, Length];
}

public sealed record SliceOf(Operand Pointer, ArrayTypeRef Type) : Rhs
{
    public override string NodeLabel => $"Slice::Of";

    public override IReadOnlyList<Node> Children => [Pointer, Type];
}

public sealed record SlicePtr(Operand Slice) : Rhs
{
    public override string NodeLabel => $"Slice::Ptr";

    public override IReadOnlyList<Node> Children => [Slice];
}

public sealed record SliceLen(Operand Slice) : Rhs
{
    public override string NodeLabel => $"Slice::Len";
    public override IReadOnlyList<Node> Children => [Slice];
}

public sealed record SliceSub(Operand Slice, Operand Low, Operand High) : Rhs
{
    public override string NodeLabel => $"Slice::Sub";
    public override IReadOnlyList<Node> Children => [Slice, Low, High];
}
public sealed record ElemLoad(Operand Slice, Operand Index) : Rhs
{
    public override string NodeLabel => $"ElemLoad";
    public override IReadOnlyList<Node> Children => [Slice, Index];
}

// union Effect (Store, StoreElem, Call) 
public closed record Effect : Rhs { }
public sealed record Store(TypeRef Type, Operand Address, Operand Value) : Effect
{
    public override string NodeLabel => $"Store";
    public override IReadOnlyList<Node> Children => [Type, Address, Value];
}
public sealed record StoreElem(Operand Slice, Operand Index, Operand Value) : Effect
{
    public override string NodeLabel => $"StoreElem";
    public override IReadOnlyList<Node> Children => [Slice, Index, Value];
}
public sealed record Call(string Callee, Operand[] Arguments) : Effect
{
    public override string NodeLabel => $"Call";
    public override IReadOnlyList<Node> Children => Arguments;
}
public sealed record IndirectCall(Operand Callee, Operand[] Arguments, Signature Signature) : Effect
{
    public override string NodeLabel => $"IndirectCall";

    public override IReadOnlyList<Node> Children => [Callee, .. Arguments, Signature];
}

public sealed record Signature(TypeRef[] Parameters, TypeRef? ReturnType) : Node
{
    public override string NodeLabel => $"Signature";

    public override IReadOnlyList<Node> Children => ReturnType is null
        ? Parameters
        : [.. Parameters, ReturnType];
}

// union Operand (Int, Float, Var) 
public closed record Operand : Node
{
}

public sealed record Int(long Value) : Operand
{
    public override string NodeLabel => $"Int {Value}";
}

public sealed record Float(double Value) : Operand
{
    public override string NodeLabel => $"Float {Value}";
}
public sealed record Var(string Name) : Operand
{
    public override string NodeLabel => $"Var {Name}";

    protected override bool PrintMembers(StringBuilder builder)
    {
        builder.Append($"Name = {Name}");
        return true;
    }
}
