namespace fuge.Tests;

using fuge.AST;
using fuge.Verification;

public sealed class TypeSemanticsTests
{
    public static TheoryData<TypeRef, CanonicalType> CanonicalTypes => new()
    {
        { PrimitiveTypeRef.i1, Verification.CanonicalTypes.I1 },
        { PrimitiveTypeRef.i8, Verification.CanonicalTypes.I8 },
        { PrimitiveTypeRef.i16, Verification.CanonicalTypes.I16 },
        { PrimitiveTypeRef.i32, Verification.CanonicalTypes.I32 },
        { PrimitiveTypeRef.i64, Verification.CanonicalTypes.I64 },
        { PrimitiveTypeRef.f32, Verification.CanonicalTypes.F32 },
        { PrimitiveTypeRef.f64, Verification.CanonicalTypes.F64 },
        { PrimitiveTypeRef.ptr, Verification.CanonicalTypes.Pointer },
        {
            new ArrayTypeRef(4, PrimitiveTypeRef.i8),
            new ArrayType(4, Verification.CanonicalTypes.I8)
        },
        {
            new SliceTypeRef(new ArrayTypeRef(4, PrimitiveTypeRef.i8)),
            new SliceType(new ArrayType(4, Verification.CanonicalTypes.I8))
        },
    };

    [Theory]
    [MemberData(nameof(CanonicalTypes))]
    public void CanonicalizesSyntaxTypes(TypeRef syntax, CanonicalType expected)
    {
        var success = TypeSemantics.TryCanonicalize(
            syntax,
            new Dictionary<string, AggregateType>(StringComparer.Ordinal),
            out var actual,
            out var error);

        Assert.True(success, error);
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void NamedTypesUseNominalIdentity()
    {
        var first = AggregateType.Create("Point", AggregateKind.Struct);
        var second = AggregateType.Create("Point", AggregateKind.Struct);
        var scope = new Dictionary<string, AggregateType>(StringComparer.Ordinal)
        {
            ["Point"] = first,
        };

        var success = TypeSemantics.TryCanonicalize(
            new NamedTypeRef("Point"),
            scope,
            out var actual,
            out var error);

        Assert.True(success, error);
        Assert.Same(first, actual);
        Assert.NotEqual(first, second);
    }

    [Fact]
    public void ReportsUnknownAndInvalidTypes()
    {
        var emptyScope = new Dictionary<string, AggregateType>(StringComparer.Ordinal);

        Assert.False(TypeSemantics.TryCanonicalize(
            new NamedTypeRef("Missing"),
            emptyScope,
            out _,
            out var missingError));
        Assert.Contains("Missing", missingError);

        Assert.False(TypeSemantics.TryCanonicalize(
            new ArrayTypeRef(0, PrimitiveTypeRef.i8),
            emptyScope,
            out _,
            out var lengthError));
        Assert.Contains("positive", lengthError);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    [InlineData(128)]
    public void RejectsUnsupportedIntegerWidths(int bits)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new IntegerType(bits));
    }

    [Theory]
    [InlineData(8)]
    [InlineData(16)]
    [InlineData(128)]
    public void RejectsUnsupportedFloatingPointWidths(int bits)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new FloatingPointType(bits));
    }
}
