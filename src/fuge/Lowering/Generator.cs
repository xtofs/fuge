namespace fuge.Lowering;

using System.Collections.Immutable;
using System.Numerics;



internal record CType
{
    public record CIntType(int NumBits) : CType;

    public static readonly CType Int1 = new CIntType(1);
    public static readonly CType Int8 = new CIntType(8);
    public static readonly CType Int16 = new CIntType(16);
    public static readonly CType Int32 = new CIntType(32);
    public static readonly CType Int64 = new CIntType(64);
}

// internal sealed record CFloat(double Value) : CExpr;
// internal sealed record CFloat(double Value) : CExpr;


internal enum CBinOp { Add, Sub, Mul, Div };
internal enum CUnOp { };


internal closed record CExpr;
internal sealed record CLocal(string Name) : CExpr;
internal sealed record CIntLit(BigInteger Value, CType Type) : CExpr;   // print with suffix/cast, never rely on implicit promotion
internal sealed record CBinary(CBinOp Op, CExpr L, CExpr R) : CExpr;
internal sealed record CUnary(CUnOp Op, CExpr Operand) : CExpr;
internal sealed record CCast(CType To, CExpr E) : CExpr;
internal sealed record CCall(CExpr Fn, ImmutableArray<CExpr> Args) : CExpr;
internal sealed record CMember(CExpr E, string Field, bool Arrow) : CExpr;

internal closed record CStmt;
internal sealed record CExprStmt(CExpr E) : CStmt;
internal sealed record CDecl(CType Type, string Name, CExpr? Init) : CStmt;
internal sealed record CIf(CExpr Cond, CStmt Then, CStmt? Else) : CStmt;
internal sealed record CBlock(ImmutableArray<CStmt> Body) : CStmt;
internal sealed record CLabel(string Name) : CStmt;
internal sealed record CGoto(string Name) : CStmt;
internal sealed record CReturn(CExpr? E) : CStmt;



public class CGenerator
{
}

/// <summary>
/// Prints C expressions to the provided TextWriter.
/// The IR is flat (module → functions → blocks → instructions, with atomic operands)
/// </summary>
/// <param name="w"></param>
public class CPrinter(TextWriter w)
{   
    // internal void Expr(CExpr e, int ctxPrec)
    // {
    //     int p = Prec(e);
    //     bool paren = p < ctxPrec;
    //     if (paren) w.Write('(');
    //     switch (e)
    //     {
    //         case CBinary b:
    //             Expr(b.L, LeftAssoc(b.Op) ? p : p + 1);
    //             w.Write($" {Op(b.Op)} ");
    //             Expr(b.R, LeftAssoc(b.Op) ? p + 1 : p);
    //             break;
    //         // ...
    //         case CLocal l:
    //             w.Write(l.Name);
    //             break;
    //         case CIntLit i:
    //             w.Write(i.Value);
    //             break;
    //     }
    //     if (paren) w.Write(')');
    // }

    // private static string Op(CBinOp op)
    // {
    //     return op switch
    //     {
    //         CBinOp.Add => "+",
    //         CBinOp.Sub => "-",
    //         CBinOp.Mul => "*",
    //         CBinOp.Div => "/",
    //         _ => throw new NotSupportedException($"Unsupported binary operator: {op}"),
    //     };
    // }

    // private static bool LeftAssoc(CBinOp op)
    // {
    //     return op switch
    //     {
    //         CBinOp.Add => true,
    //         CBinOp.Sub => true,
    //         CBinOp.Mul => true,
    //         _ => false,
    //     };
    // }

    // private static int Prec(CExpr e)
    // {
    //     return e switch
    //     {
    //         CBinary b => b.Op switch
    //         {
    //             CBinOp.Add or CBinOp.Sub => 10,
    //             CBinOp.Mul or CBinOp.Div => 20,
    //             // add other operators as needed
    //             _ => int.MaxValue,
    //         },
    //         // ...
    //         _ => int.MaxValue,
    //     };
    // }
}