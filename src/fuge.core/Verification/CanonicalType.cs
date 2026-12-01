namespace fuge.Verification;

public abstract record CanonicalType
{
    public abstract string DisplayName { get; }
}

public sealed record IntegerType : CanonicalType
{
    public IntegerType(int bits)
    {
        if (bits is not (1 or 8 or 16 or 32 or 64))
        {
            throw new ArgumentOutOfRangeException(
                nameof(bits),
                bits,
                "Integer bit width must be 1, 8, 16, 32, or 64.");
        }

        Bits = bits;
    }

    public int Bits { get; }
    public override string DisplayName => $"i{Bits}";
}

public sealed record FloatingPointType : CanonicalType
{
    public FloatingPointType(int bits)
    {
        if (bits is not (32 or 64))
        {
            throw new ArgumentOutOfRangeException(
                nameof(bits),
                bits,
                "Floating-point bit width must be 32 or 64.");
        }

        Bits = bits;
    }

    public int Bits { get; }
    public override string DisplayName => $"f{Bits}";
}

public sealed record PointerType : CanonicalType
{
    public override string DisplayName => "ptr";
}

public sealed record ArrayType : CanonicalType
{
    public ArrayType(int length, CanonicalType elementType)
    {
        if (length <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(length),
                length,
                "Array length must be positive.");
        }

        Length = length;
        ElementType = elementType;
    }

    public int Length { get; }
    public CanonicalType ElementType { get; }
    public override string DisplayName => $"[{Length} x {ElementType.DisplayName}]";
}

public sealed record SliceType(CanonicalType ElementType) : CanonicalType
{
    public override string DisplayName => $"slice {ElementType.DisplayName}";
}

public sealed record FunctionSignature(
    CanonicalType[] Parameters,
    CanonicalType? ReturnType);

public enum AggregateKind
{
    Struct,
    Union,
}

public sealed record AggregateType : CanonicalType
{
    public AggregateType(string name, AggregateKind kind, object identity)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(identity);

        Name = name;
        Kind = kind;
        Identity = identity;
    }

    public string Name { get; }
    public AggregateKind Kind { get; }
    public object Identity { get; }
    public override string DisplayName => Name;

    public static AggregateType Create(string name, AggregateKind kind)
    {
        return new AggregateType(name, kind, new object());
    }
}

public static class CanonicalTypes
{
    public static IntegerType I1 { get; } = new IntegerType(1);
    public static IntegerType I8 { get; } = new IntegerType(8);
    public static IntegerType I16 { get; } = new IntegerType(16);
    public static IntegerType I32 { get; } = new IntegerType(32);
    public static IntegerType I64 { get; } = new IntegerType(64);
    public static FloatingPointType F32 { get; } = new FloatingPointType(32);
    public static FloatingPointType F64 { get; } = new FloatingPointType(64);
    public static PointerType Pointer { get; } = new PointerType();
}
