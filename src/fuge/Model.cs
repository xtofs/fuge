using System.Text;

namespace fuge;

public sealed record Module(Decl[] Declarations)
{
}

public closed record Decl { }

public sealed record StructDecl(string Name, VarDecl[] Fields) : Decl
{
    protected override bool PrintMembers(StringBuilder sb)
    {
        sb.Append("Name: ").Append(Name).Append($", Fields: [{string.Join(", ", Fields)}");
        return true;
    }
}

public sealed record UnionDecl(string Name, VarDecl[] Fields) : Decl
{
    protected override bool PrintMembers(StringBuilder sb)
    {
        sb.Append("Name: ").Append(Name).Append($", Fields: [{string.Join(", ", Fields)}");
        return true;
    }
}

public record class VarDecl(string Name, TypeRef Type, bool IsSlot = false)
{
}

public sealed record FuncDecl(string Name, VarDecl[] Params, TypeRef? ReturnType, VarDecl[] Locals, Block[] Blocks) : Decl
{
    protected override bool PrintMembers(StringBuilder sb)
    {
        sb.Append("Name: ").Append(Name).Append($", Params: [{string.Join(", ", Params)}").Append($", ReturnType: {ReturnType}").Append($", Locals: [{string.Join(", ", Locals)}").Append($", Blocks: [{string.Join(", ", Blocks)}");
        return true;
    }
}





public sealed record Block(string Label, Instruction[] Instructions, Terminator Final)
{
    private bool PrintMembers(StringBuilder sb)
    {
        sb.Append("Label: ").Append(Label).Append($", Instructions: [{string.Join(", ", Instructions)}").Append($", Final: {Final}");
        return true;
    }
}

public closed record TypeRef { }

public record PrimitiveTypeRef : TypeRef
{
    private PrimitiveTypeRef(string name) => Name = name;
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

public sealed record NamedTypeRef(string Name) : TypeRef { }
public record ArrayTypeRef(int Length, TypeRef ElementType) : TypeRef { }

public record SliceTypeRef(TypeRef ElementType) : TypeRef { }



// terminator    = 'jmp' IDENT
//               | 'br' operand ',' IDENT ',' IDENT
//               | 'switch' operand ',' IDENT ',' '[' (case (',' case)*)? ']'
//               | 'ret' operand?
//               | 'trap'
// case          = INT ':' IDENT

/// <summary>
/// Base class for terminators in the control flow graph.
/// one of Jmp, Br, Switch, Ret, Trap
/// </summary>
public closed record Terminator() { }
public sealed record Jmp(string Label) : Terminator { }
public sealed record Br(Operand Operand, string TrueLabel, string FalseLabel) : Terminator { }
public sealed record Switch(Operand Operand, string DefaultLabel, (long CaseValue, string Label)[] Cases) : Terminator { }
public sealed record Ret(Operand? Operand) : Terminator { }
public sealed record Trap() : Terminator { }


public record Instruction(string? Identifier, Rhs Rhs) { }

/// <summary>
/// Base class for instructions in the intermediate representation.
/// Represents the right-hand side of an instruction, which can be an operation, load, store, or other effect.
/// One of OperandRhs, UnaryOperation, BinaryOperation, Conversion, Load, Field, ElemAddr, Addr, SliceMake, SliceOf, SlicePtr, SliceLen, SliceSub, ElemLoad, Effect
/// </summary>
public closed record Rhs() { }
public sealed record OperandRhs(Operand Operand) : Rhs { }
public sealed record UnaryOperation(string Operator, Operand Operand) : Rhs { }
public sealed record BinaryOperation(string Operator, Operand Left, Operand Right) : Rhs { }
public sealed record Conversion(string Operator, TypeRef TargetType, Operand Operand) : Rhs { }
public sealed record Load(TypeRef Type, Operand Address) : Rhs { }
public sealed record Field(Operand Address, string StructName, string FieldName) : Rhs { }
public sealed record ElemAddr(Operand Address, TypeRef ElementType, Operand Index) : Rhs { }
public sealed record Addr(string Variable) : Rhs { }
public sealed record SliceMake(Operand Pointer, Operand Length) : Rhs { }
public sealed record SliceOf(Operand Pointer, ArrayTypeRef Type) : Rhs { }
public sealed record SlicePtr(Operand Slice) : Rhs { }
public sealed record SliceLen(Operand Slice) : Rhs { }
public sealed record SliceSub(Operand Slice, Operand Low, Operand High) : Rhs { }
public sealed record ElemLoad(Operand Slice, Operand Index) : Rhs { }

// union Effect (Store, StoreElem, Call) 
public closed record Effect : Rhs { }
public sealed record Store(TypeRef Type, Operand Address, Operand Value) : Effect { }
public sealed record StoreElem(Operand Slice, Operand Index, Operand Value) : Effect { }
public sealed record Call(string Callee, Operand[] Arguments) : Effect { }
public sealed record IndirectCall(Operand Callee, Operand[] Arguments, Signature Signature) : Effect { }
public sealed record Signature(TypeRef[] Parameters, TypeRef? ReturnType) { }

// union Operand (Int, Float, Var) 
public closed record Operand { }
public sealed record Int(long Value) : Operand { }
public sealed record Float(double Value) : Operand { }
public sealed record Var(string Name) : Operand { }



public sealed record Operation(string Name) : Rhs { }




// public interface ITreeFormattable
// {
//     string Label { get; }
//     IReadOnlyList<ITreeFormattable> Children { get; }
// }


// public class TreeFormatter(TextWriter output)
// {

//     public TextWriter Output { get; } = output;

//     // Constants for drawing lines and spaces
//     private const string _cross = " ├─";
//     private const string _corner = " └─";
//     private const string _vertical = " │ ";
//     private const string _space = "   ";

//     public void Format(ITreeFormattable node)
//     {
//         foreach (var decl in node.Children)
//         {
//             Output.WriteLine(decl);
//         }
//     }

//     private void Format(ITreeFormattable node, string indent, bool isLast)
//     {
//         Output.Write(indent);
//         Output.Write(isLast ? _corner : _cross);
//         Output.WriteLine(node.Label);

//         for (int i = 0; i < node.Children.Count; i++)
//         {
//             var child = node.Children[i];
//             bool last = i == node.Children.Count - 1;
//             Format(child, indent + (isLast ? _space : _vertical), last);
//         }
//     }
// }