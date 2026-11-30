namespace fuge;


public interface Node
{
    string NodeLabel { get; }
    IReadOnlyList<Node> Children { get; }
}

public sealed record Module(Decl[] Declarations) : Node
{
    public string NodeLabel => "Module";
    public IReadOnlyList<Node> Children => Declarations;
}
#region Declatations

public closed record Decl : Node
{
    public virtual string NodeLabel => $"!! {GetType().Name}";
    public virtual IReadOnlyList<Node> Children => [];
}

public sealed record StructDecl(string Name, VarDecl[] Fields) : Decl
{
    public override string NodeLabel => $"StructDecl {Name}";

    public override IReadOnlyList<Node> Children => Fields;

    protected override bool PrintMembers(StringBuilder sb)
    {
        sb.Append("Name: ").Append(Name).Append($", Fields: [{string.Join(", ", Fields)}");
        return true;
    }
}

public sealed record UnionDecl(string Name, VarDecl[] Fields) : Decl
{
    public override IReadOnlyList<Node> Children => Fields;

    public override string NodeLabel => $"UnionDecl {Name}";

    protected override bool PrintMembers(StringBuilder sb)
    {
        sb.Append("Name: ").Append(Name).Append($", Fields: [{string.Join(", ", Fields)}");
        return true;
    }
}

public record class VarDecl(string Name, TypeRef Type, bool IsSlot = false) : Node
{
    public string NodeLabel => $"VarDecl {Name} {IsSlot}";
    public IReadOnlyList<Node> Children => [Type];
}

public sealed record FuncDecl(string Name, VarDecl[] Params, TypeRef? ReturnType, VarDecl[] Locals, Block[] Blocks) : Decl
{
    public override IReadOnlyList<Node> Children => ReturnType is null
        ? [.. Params, .. Locals, .. Blocks]
        : [.. Params, ReturnType, .. Locals, .. Blocks];

    public override string NodeLabel => $"FuncDecl {Name}";

    protected override bool PrintMembers(StringBuilder sb)
    {
        sb.Append("Name: ").Append(Name).Append($", Params: [{string.Join(", ", Params)}").Append($", ReturnType: {ReturnType}").Append($", Locals: [{string.Join(", ", Locals)}").Append($", Blocks: [{string.Join(", ", Blocks)}");
        return true;
    }
}



#endregion


public sealed record Block(string Label, Instruction[] Instructions, Terminator Final) : Node
{
    string Node.NodeLabel => nameof(Block);
    IReadOnlyList<Node> Node.Children => [.. Instructions, Final];

    private bool PrintMembers(StringBuilder sb)
    {
        sb.Append("Label: ").Append(Label).Append($", Instructions: [{string.Join(", ", Instructions)}").Append($", Final: {Final}");
        return true;
    }
}

#region Types

public closed record TypeRef : Node
{
    public virtual string NodeLabel => GetType().Name;
    public virtual IReadOnlyList<Node> Children => [];
}

public record PrimitiveTypeRef : TypeRef
{
    private PrimitiveTypeRef(string name) => Name = name;


    public override string NodeLabel => $"PrimitiveTypeRef {Name}";

#pragma warning disable IDE1006 // Naming Styles
    public static PrimitiveTypeRef i1 => new PrimitiveTypeRef("i1");

    public static PrimitiveTypeRef i8 => new PrimitiveTypeRef("i8");
    public static PrimitiveTypeRef i16 => new PrimitiveTypeRef("i16");
    public static PrimitiveTypeRef i32 => new PrimitiveTypeRef("i32");
    public static PrimitiveTypeRef i64 => new PrimitiveTypeRef("i64");
    public static PrimitiveTypeRef f32 => new PrimitiveTypeRef("f32");
    public static PrimitiveTypeRef f64 => new PrimitiveTypeRef("f64");
    public static PrimitiveTypeRef ptr => new PrimitiveTypeRef("ptr");

    public string Name { get; }
#pragma warning restore IDE1006 // Naming Styles
}

public sealed record NamedTypeRef(string Name) : TypeRef
{
    public override string NodeLabel => $"NamedTypeRef {Name}";
}
public record ArrayTypeRef(int Length, TypeRef ElementType) : TypeRef
{
    public override IReadOnlyList<Node> Children => [ElementType];
}

public record SliceTypeRef(TypeRef ElementType) : TypeRef
{
    public override IReadOnlyList<Node> Children => [ElementType];
}


#endregion

#region Terminators

/// <summary>
/// Base class for terminators in the control flow graph.
/// one of Jmp, Br, Switch, Ret, Trap
/// </summary>
public closed record Terminator() : Node
{
    public virtual string NodeLabel => $"!! {GetType().Name}";

    public virtual IReadOnlyList<Node> Children => [];
}
public sealed record Jmp(string Label) : Terminator
{
    public override string NodeLabel => $"Jmp {Label}";
}

public sealed record Br(Operand Operand, string TrueLabel, string FalseLabel) : Terminator
{
    public override IReadOnlyList<Node> Children => [Operand];

    public override string NodeLabel => $"Br {TrueLabel} {FalseLabel}";
}
public sealed record Switch(Operand Operand, string DefaultLabel, (long CaseValue, string Label)[] Cases) : Terminator
{
    public override IReadOnlyList<Node> Children => [Operand];
}
public sealed record Ret(Operand? Operand) : Terminator
{
    public override IReadOnlyList<Node> Children => Operand is null ? [] : [Operand];
}
public sealed record Trap() : Terminator { }


#endregion
public record Instruction(string? Identifier, Rhs Rhs) : Node
{
    public string NodeLabel => nameof(Instruction);
    public IReadOnlyList<Node> Children => [Rhs];
}

/// <summary>
/// Base class for instructions in the intermediate representation.
/// Represents the right-hand side of an instruction, which can be an operation, load, store, or other effect.
/// One of OperandRhs, UnaryOperation, BinaryOperation, Conversion, Load, Field, ElemAddr, Addr, SliceMake, SliceOf, SlicePtr, SliceLen, SliceSub, ElemLoad, Effect
/// </summary>
public closed record Rhs() : Node
{
    public virtual string NodeLabel => GetType().Name;
    public virtual IReadOnlyList<Node> Children => [];
}
public sealed record OperandRhs(Operand Operand) : Rhs
{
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
    public override IReadOnlyList<Node> Children => [TargetType, Operand];
}
public sealed record Load(TypeRef Type, Operand Address) : Rhs
{
    public override IReadOnlyList<Node> Children => [Address, Type];
}
public sealed record Field(Operand Address, string StructName, string FieldName) : Rhs
{
    public override IReadOnlyList<Node> Children => [Address];
}
public sealed record ElemAddr(Operand Address, TypeRef ElementType, Operand Index) : Rhs
{
    public override IReadOnlyList<Node> Children => [Address, ElementType, Index];
}
public sealed record Addr(string Variable) : Rhs { }
public sealed record SliceMake(Operand Pointer, Operand Length) : Rhs
{
    public override IReadOnlyList<Node> Children => [Pointer, Length];
}
public sealed record SliceOf(Operand Pointer, ArrayTypeRef Type) : Rhs
{
    public override IReadOnlyList<Node> Children => [Pointer, Type];
}
public sealed record SlicePtr(Operand Slice) : Rhs
{
    public override IReadOnlyList<Node> Children => [Slice];
}
public sealed record SliceLen(Operand Slice) : Rhs
{
    public override IReadOnlyList<Node> Children => [Slice];
}
public sealed record SliceSub(Operand Slice, Operand Low, Operand High) : Rhs
{
    public override IReadOnlyList<Node> Children => [Slice, Low, High];
}
public sealed record ElemLoad(Operand Slice, Operand Index) : Rhs
{
    public override IReadOnlyList<Node> Children => [Slice, Index];
}

// union Effect (Store, StoreElem, Call) 
public closed record Effect : Rhs { }
public sealed record Store(TypeRef Type, Operand Address, Operand Value) : Effect
{
    public override IReadOnlyList<Node> Children => [Type, Address, Value];
}
public sealed record StoreElem(Operand Slice, Operand Index, Operand Value) : Effect
{
    public override IReadOnlyList<Node> Children => [Slice, Index, Value];
}
public sealed record Call(string Callee, Operand[] Arguments) : Effect
{
    public override IReadOnlyList<Node> Children => Arguments;
}
public sealed record IndirectCall(Operand Callee, Operand[] Arguments, Signature Signature) : Effect
{
    public override IReadOnlyList<Node> Children => [Callee, .. Arguments, Signature];
}
public sealed record Signature(TypeRef[] Parameters, TypeRef? ReturnType) : Node
{
    public string NodeLabel => nameof(Signature);
    public IReadOnlyList<Node> Children => ReturnType is null
        ? Parameters
        : [.. Parameters, ReturnType];
}

// union Operand (Int, Float, Var) 
public closed record Operand : Node
{
    public abstract string NodeLabel { get; }
    public virtual IReadOnlyList<Node> Children => [];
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
}

public sealed record Operation(string Name) : Rhs { }
