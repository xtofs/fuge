using System.Text;

namespace fuge;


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

public record class VarDecl(string Name, TypeRef Type)
{
}

// 'func' IDENT '(' params? ')' ('->' type)? '{' nl local* block+ '}'
public sealed record FuncDecl(string Name, VarDecl[] Params, TypeRef ReturnType, VarDecl[] Locals, Block[] Blocks) : Decl
{
}





public record Block(string Label, Instruction[] Instructions, Terminator Final)
{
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

public record ArrayTypeRef(int Length, TypeRef ElementType) : TypeRef { }

public record SliceTypeRef(TypeRef ElementType) : TypeRef { }



// terminator    = 'jmp' IDENT
//               | 'br' operand ',' IDENT ',' IDENT
//               | 'switch' operand ',' IDENT ',' '[' (case (',' case)*)? ']'
//               | 'ret' operand?
//               | 'trap'
// case          = INT ':' IDENT

public closed record Terminator() { }
public sealed record Jmp(string Label) : Terminator { }
public sealed record Br(Instruction Operand, string TrueLabel, string FalseLabel) : Terminator { }
public sealed record Switch(Instruction Operand, string DefaultLabel, (int CaseValue, string Label)[] Cases) : Terminator { }
public sealed record Ret(Instruction? Operand) : Terminator { }
public sealed record Trap() : Terminator { }



public record Instruction(string Identifier, Rhs Rhs) { }

public closed record Rhs() { }

// union Effect (Store, StoreElem, Call) 
public closed record Effect : Rhs { }
public sealed record Store(Instruction Address, Instruction Value) : Rhs { }
public sealed record StoreElem(Instruction Address, Instruction Value) : Rhs { }
public sealed record Call(string Callee, Operand[] Arguments) : Rhs { }

// union Operand (Int, Float, Var) 
public closed record Operand { }
public sealed record Int(int Value) : Operand { }
public sealed record Float(int Value) : Operand { }
public sealed record Var(int Value) : Operand { }



public sealed record Operation(string Name) : Rhs { }
