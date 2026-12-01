namespace fuge.Tests;

using System.Reflection;
using fuge.AST;
using fuge.Verification;

public sealed class VerifierCoverageTests
{
    [Fact]
    public void EveryGrammarOperationHasSemanticMetadata()
    {
        string[] expected =
        [
            "move", "not", "fneg",
            "add", "sub", "mul", "div.s", "div.u", "rem.s", "rem.u",
            "and", "or", "xor", "shl", "shr.s", "shr.u",
            "eq", "ne", "lt.s", "lt.u", "le.s", "le.u", "gt.s", "gt.u", "ge.s", "ge.u",
            "fadd", "fsub", "fmul", "fdiv",
            "feq", "fne", "flt", "fle", "fgt", "fge",
            "ext.s", "ext.u", "trunc", "itof.s", "itof.u",
            "fext", "ftrunc", "ftoi.s", "ftoi.u",
            "load", "store", "field", "elemaddr", "addr",
            "slice::make", "slice::of", "slice::ptr", "slice::len", "slice::sub",
            "elem::load", "elem::store",
        ];

        Assert.Equal(
            expected.Order(StringComparer.Ordinal),
            OperationSemantics.Signatures.Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void EveryRhsConcreteTypeIsInventoried()
    {
        var expected = new[]
        {
            typeof(Addr),
            typeof(BinaryOperation),
            typeof(Call),
            typeof(Conversion),
            typeof(ElemAddr),
            typeof(ElemLoad),
            typeof(Field),
            typeof(IndirectCall),
            typeof(Load),
            typeof(OperandRhs),
            typeof(SliceLen),
            typeof(SliceMake),
            typeof(SliceOf),
            typeof(SlicePtr),
            typeof(SliceSub),
            typeof(Store),
            typeof(StoreElem),
            typeof(UnaryOperation),
        };

        var concreteRhsTypes = typeof(Rhs).Assembly
            .GetTypes()
            .Where(type => type.IsSubclassOf(typeof(Rhs))
                && type is { IsAbstract: false, IsSealed: true })
            .OrderBy(type => type.Name);

        Assert.Equal(expected.OrderBy(type => type.Name), concreteRhsTypes);
    }

    [Fact]
    public void DiagnosticCodesAreUnique()
    {
        var codes = typeof(DiagnosticCodes)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.FieldType == typeof(string))
            .Select(field => (string)field.GetValue(null)!)
            .ToArray();

        Assert.Equal(codes.Length, codes.Distinct(StringComparer.Ordinal).Count());
    }
}
