namespace fuge.Verification;

using fuge.AST;

public static class TypeSemantics
{
    public static bool TryCanonicalize(
        TypeRef syntax,
        IReadOnlyDictionary<string, AggregateType> aggregates,
        out CanonicalType? type,
        out string? error)
    {
        switch (syntax)
        {
            case PrimitiveTypeRef primitive:
                type = primitive.Name switch
                {
                    "i1" => CanonicalTypes.I1,
                    "i8" => CanonicalTypes.I8,
                    "i16" => CanonicalTypes.I16,
                    "i32" => CanonicalTypes.I32,
                    "i64" => CanonicalTypes.I64,
                    "f32" => CanonicalTypes.F32,
                    "f64" => CanonicalTypes.F64,
                    "ptr" => CanonicalTypes.Pointer,
                    _ => null,
                };
                if (type is null)
                {
                    error = $"Unknown primitive type '{primitive.Name}'.";
                    return false;
                }
                error = null;
                return true;

            case NamedTypeRef named when aggregates.TryGetValue(named.Name, out var aggregate):
                type = aggregate;
                error = null;
                return true;

            case NamedTypeRef named:
                type = null;
                error = $"Unknown aggregate type '{named.Name}'.";
                return false;

            case ArrayTypeRef array:
                if (array.Length <= 0)
                {
                    type = null;
                    error = $"Array length must be positive, but was {array.Length}.";
                    return false;
                }
                if (!TryCanonicalize(array.ElementType, aggregates, out var elementType, out error))
                {
                    type = null;
                    return false;
                }
                type = new ArrayType(array.Length, elementType!);
                return true;

            case SliceTypeRef slice:
                if (!TryCanonicalize(slice.ElementType, aggregates, out var sliceElementType, out error))
                {
                    type = null;
                    return false;
                }
                type = new SliceType(sliceElementType!);
                return true;

            default:
                type = null;
                error = $"Unsupported syntax type '{syntax.GetType().Name}'.";
                return false;
        }
    }

    public static bool IsInteger(this CanonicalType type)
    {
        return type is IntegerType;
    }

    public static bool IsFloatingPoint(this CanonicalType type)
    {
        return type is FloatingPointType;
    }

    public static int? BitWidth(this CanonicalType type)
    {
        return type switch
        {
            IntegerType integer => integer.Bits,
            FloatingPointType floatingPoint => floatingPoint.Bits,
            _ => null,
        };
    }

    public static bool CanWiden(this CanonicalType source, CanonicalType target)
    {
        return source.GetType() == target.GetType()
            && source.BitWidth() is { } sourceWidth
            && target.BitWidth() is { } targetWidth
            && sourceWidth < targetWidth;
    }

    public static bool CanNarrow(this CanonicalType source, CanonicalType target)
    {
        return source.GetType() == target.GetType()
            && source.BitWidth() is { } sourceWidth
            && target.BitWidth() is { } targetWidth
            && sourceWidth > targetWidth;
    }
}
