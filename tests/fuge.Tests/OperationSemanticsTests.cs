namespace fuge.Tests;

using fuge.Verification;

public sealed class OperationSemanticsTests
{
    public static TheoryData<
        string,
        CanonicalType[],
        CanonicalType?,
        CanonicalType?,
        CanonicalType?> ValidOperations => new()
    {
        {
            "move",
            [CanonicalTypes.I32],
            null,
            CanonicalTypes.I32,
            CanonicalTypes.I32
        },
        {
            "add",
            [CanonicalTypes.I32, CanonicalTypes.I32],
            null,
            CanonicalTypes.I32,
            CanonicalTypes.I32
        },
        {
            "lt.u",
            [CanonicalTypes.I64, CanonicalTypes.I64],
            null,
            CanonicalTypes.I1,
            CanonicalTypes.I1
        },
        {
            "fneg",
            [CanonicalTypes.F64],
            null,
            CanonicalTypes.F64,
            CanonicalTypes.F64
        },
        {
            "ext.u",
            [CanonicalTypes.I16],
            CanonicalTypes.I64,
            CanonicalTypes.I64,
            CanonicalTypes.I64
        },
        {
            "load",
            [CanonicalTypes.Pointer],
            CanonicalTypes.F32,
            CanonicalTypes.F32,
            CanonicalTypes.F32
        },
        {
            "store",
            [CanonicalTypes.Pointer, CanonicalTypes.I8],
            CanonicalTypes.I8,
            null,
            null
        },
        {
            "field",
            [CanonicalTypes.Pointer],
            AggregateType.Create("Point", AggregateKind.Struct),
            CanonicalTypes.Pointer,
            CanonicalTypes.Pointer
        },
        {
            "elemaddr",
            [CanonicalTypes.Pointer, CanonicalTypes.I64],
            CanonicalTypes.I32,
            CanonicalTypes.Pointer,
            CanonicalTypes.Pointer
        },
        {
            "slice::make",
            [CanonicalTypes.Pointer, CanonicalTypes.I64],
            null,
            new SliceType(CanonicalTypes.I8),
            new SliceType(CanonicalTypes.I8)
        },
        {
            "slice::of",
            [CanonicalTypes.Pointer],
            new ArrayType(4, CanonicalTypes.I32),
            new SliceType(CanonicalTypes.I32),
            new SliceType(CanonicalTypes.I32)
        },
        {
            "slice::len",
            [new SliceType(CanonicalTypes.I8)],
            null,
            CanonicalTypes.I64,
            CanonicalTypes.I64
        },
        {
            "elem::load",
            [new SliceType(CanonicalTypes.F64), CanonicalTypes.I64],
            null,
            CanonicalTypes.F64,
            CanonicalTypes.F64
        },
        {
            "elem::store",
            [new SliceType(CanonicalTypes.F64), CanonicalTypes.I64, CanonicalTypes.F64],
            null,
            null,
            null
        },
    };

    [Theory]
    [MemberData(nameof(ValidOperations))]
    public void InfersOperationResults(
        string operation,
        CanonicalType[] operands,
        CanonicalType? explicitType,
        CanonicalType? expectedType,
        CanonicalType? expectedResult)
    {
        var success = OperationSemantics.TryInferResult(
            operation,
            operands,
            explicitType,
            expectedType,
            out var result,
            out var error);

        Assert.True(success, error);
        Assert.Equal(expectedResult, result);
    }

    [Theory]
    [InlineData("ext.s", 32, 16)]
    [InlineData("trunc", 16, 16)]
    [InlineData("fext", 64, 32)]
    [InlineData("ftrunc", 32, 32)]
    public void RejectsInvalidConversions(string operation, int sourceBits, int targetBits)
    {
        CanonicalType source = operation.StartsWith('f')
            ? new FloatingPointType(sourceBits)
            : new IntegerType(sourceBits);
        CanonicalType target = operation.StartsWith('f')
            ? new FloatingPointType(targetBits)
            : new IntegerType(targetBits);

        var success = OperationSemantics.TryInferResult(
            operation,
            [source],
            target,
            target,
            out _,
            out var error);

        Assert.False(success);
        Assert.NotNull(error);
    }

    [Fact]
    public void RejectsMismatchedCallArguments()
    {
        var signature = new FunctionSignature(
            [CanonicalTypes.I64, CanonicalTypes.I8],
            CanonicalTypes.I32);

        var success = OperationSemantics.TryValidateCall(
            signature,
            [CanonicalTypes.I64, CanonicalTypes.I16],
            CanonicalTypes.I32,
            out _,
            out var error);

        Assert.False(success);
        Assert.Contains("Argument 2", error);
    }

    [Fact]
    public void RegistersEveryGrammarOperation()
    {
        string[] operations =
        [
            "move", "not", "fneg",
            "add", "sub", "mul", "div.s", "div.u", "rem.s", "rem.u",
            "and", "or", "xor", "shl", "shr.s", "shr.u",
            "eq", "ne", "lt.s", "lt.u", "le.s", "le.u", "gt.s", "gt.u", "ge.s", "ge.u",
            "fadd", "fsub", "fmul", "fdiv", "feq", "fne", "flt", "fle", "fgt", "fge",
            "ext.s", "ext.u", "trunc", "itof.s", "itof.u", "fext", "ftrunc", "ftoi.s", "ftoi.u",
            "load", "store", "field", "elemaddr", "addr",
            "slice::make", "slice::of", "slice::ptr", "slice::len", "slice::sub",
            "elem::load", "elem::store",
        ];

        Assert.All(
            operations,
            operation => Assert.True(OperationSemantics.TryGetSignature(operation, out _)));

        Assert.Equal(
            ExplicitTypeRule.Aggregate,
            OperationSemantics.Signatures["field"].ExplicitTypeRule);
        Assert.Equal(
            ExplicitTypeRule.Array,
            OperationSemantics.Signatures["slice::of"].ExplicitTypeRule);
    }
}
