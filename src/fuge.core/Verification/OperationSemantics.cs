namespace fuge.Verification;

public enum OperationCategory
{
    Move,
    IntegerUnary,
    IntegerBinary,
    IntegerComparison,
    FloatingPointUnary,
    FloatingPointBinary,
    FloatingPointComparison,
    Conversion,
    Memory,
    Address,
    Slice,
}

public enum OperandRule
{
    Any,
    Integer,
    FloatingPoint,
    Pointer,
    I64,
    Array,
    Slice,
    Aggregate,
    SameAsFirst,
    SameAsExplicitType,
    SliceElement,
}

public enum ResultRule
{
    Void,
    SameAsFirst,
    I1,
    Pointer,
    I64,
    ExplicitType,
    ElementOfFirstSlice,
    SliceOfExpectedElement,
    SliceOfExplicitArray,
    SameAsFirstSlice,
}

public enum ExplicitTypeRule
{
    None,
    Any,
    Aggregate,
    Array,
}

public sealed record OperationSignature(
    string Name,
    OperationCategory Category,
    OperandRule[] OperandRules,
    ResultRule ResultRule,
    ExplicitTypeRule ExplicitTypeRule = ExplicitTypeRule.None);

public static class OperationSemantics
{
    private static readonly OperationSignature[] _signatures =
    [
        new OperationSignature("move", OperationCategory.Move, [OperandRule.Any], ResultRule.SameAsFirst),
        Build("not", OperationCategory.IntegerUnary, [OperandRule.Integer], ResultRule.SameAsFirst),
        Build("fneg", OperationCategory.FloatingPointUnary, [OperandRule.FloatingPoint], ResultRule.SameAsFirst),
        .. IntegerBinary("add", "sub", "mul", "div.s", "div.u", "rem.s", "rem.u", "and", "or", "xor", "shl", "shr.s", "shr.u"),
        .. IntegerComparison("eq", "ne", "lt.s", "lt.u", "le.s", "le.u", "gt.s", "gt.u", "ge.s", "ge.u"),
        .. FloatingPointBinary("fadd", "fsub", "fmul", "fdiv"),
        .. FloatingPointComparison("feq", "fne", "flt", "fle", "fgt", "fge"),
        .. Conversion("ext.s", "ext.u", "trunc", "itof.s", "itof.u", "fext", "ftrunc", "ftoi.s", "ftoi.u"),
        Build("load", OperationCategory.Memory, [OperandRule.Pointer], ResultRule.ExplicitType, ExplicitTypeRule.Any),
        Build("store", OperationCategory.Memory, [OperandRule.Pointer, OperandRule.SameAsExplicitType], ResultRule.Void, ExplicitTypeRule.Any),
        Build("field", OperationCategory.Address, [OperandRule.Pointer], ResultRule.Pointer, ExplicitTypeRule.Aggregate),
        Build("elemaddr", OperationCategory.Address, [OperandRule.Pointer, OperandRule.I64], ResultRule.Pointer, ExplicitTypeRule.Any),
        Build("addr", OperationCategory.Address, [], ResultRule.Pointer),
        Build("slice::make", OperationCategory.Slice, [OperandRule.Pointer, OperandRule.I64], ResultRule.SliceOfExpectedElement),
        Build("slice::of", OperationCategory.Slice, [OperandRule.Pointer], ResultRule.SliceOfExplicitArray, ExplicitTypeRule.Array),
        Build("slice::ptr", OperationCategory.Slice, [OperandRule.Slice], ResultRule.Pointer),
        Build("slice::len", OperationCategory.Slice, [OperandRule.Slice], ResultRule.I64),
        Build("slice::sub", OperationCategory.Slice, [OperandRule.Slice, OperandRule.I64, OperandRule.I64], ResultRule.SameAsFirstSlice),
        Build("elem::load", OperationCategory.Slice, [OperandRule.Slice, OperandRule.I64], ResultRule.ElementOfFirstSlice),
        Build("elem::store", OperationCategory.Slice, [OperandRule.Slice, OperandRule.I64, OperandRule.SliceElement], ResultRule.Void),
    ];

    public static IReadOnlyDictionary<string, OperationSignature> Signatures { get; } =
        _signatures.ToDictionary(signature => signature.Name, StringComparer.Ordinal);

    public static bool TryGetSignature(string name, out OperationSignature? signature)
    {
        return Signatures.TryGetValue(name, out signature);
    }

    public static bool TryInferResult(
        string operation,
        IReadOnlyList<CanonicalType> operands,
        CanonicalType? explicitType,
        CanonicalType? expectedType,
        out CanonicalType? resultType,
        out string? error)
    {
        if (!TryGetSignature(operation, out var signature))
        {
            resultType = null;
            error = $"Unknown operation '{operation}'.";
            return false;
        }

        if (signature!.OperandRules.Length != operands.Count)
        {
            resultType = null;
            error = $"Operation '{operation}' expects {signature.OperandRules.Length} operands but received {operands.Count}.";
            return false;
        }

        for (var index = 0; index < operands.Count; index++)
        {
            if (!Matches(signature.OperandRules[index], operands[index], operands, explicitType))
            {
                resultType = null;
                error = $"Operand {index + 1} to '{operation}' has type '{operands[index].DisplayName}'.";
                return false;
            }
        }

        if (!MatchesExplicitType(signature.ExplicitTypeRule, explicitType, out error))
        {
            resultType = null;
            return false;
        }

        if (signature.Category is OperationCategory.Conversion
            && !MatchesConversion(operation, operands[0], explicitType!, out error))
        {
            resultType = null;
            return false;
        }

        resultType = signature.ResultRule switch
        {
            ResultRule.Void => null,
            ResultRule.SameAsFirst => operands[0],
            ResultRule.I1 => CanonicalTypes.I1,
            ResultRule.Pointer => CanonicalTypes.Pointer,
            ResultRule.I64 => CanonicalTypes.I64,
            ResultRule.ExplicitType => explicitType,
            ResultRule.ElementOfFirstSlice => ((SliceType)operands[0]).ElementType,
            ResultRule.SliceOfExpectedElement => expectedType is SliceType ? expectedType : null,
            ResultRule.SliceOfExplicitArray => explicitType is ArrayType array
                ? new SliceType(array.ElementType)
                : null,
            ResultRule.SameAsFirstSlice => operands[0],
            _ => throw new InvalidOperationException($"Unsupported result rule for '{operation}'."),
        };

        if (signature.ResultRule is ResultRule.SliceOfExpectedElement
            && resultType is null)
        {
            error = $"Operation '{operation}' requires an expected slice type.";
            return false;
        }

        if (expectedType is not null && resultType is not null && resultType != expectedType)
        {
            error = $"Operation '{operation}' produces '{resultType.DisplayName}', not '{expectedType.DisplayName}'.";
            resultType = null;
            return false;
        }

        error = null;
        return true;
    }

    public static bool TryValidateCall(
        FunctionSignature signature,
        IReadOnlyList<CanonicalType> arguments,
        CanonicalType? expectedType,
        out CanonicalType? resultType,
        out string? error)
    {
        if (signature.Parameters.Length != arguments.Count)
        {
            resultType = null;
            error = $"Call expects {signature.Parameters.Length} arguments but received {arguments.Count}.";
            return false;
        }

        for (var index = 0; index < arguments.Count; index++)
        {
            if (signature.Parameters[index] != arguments[index])
            {
                resultType = null;
                error =
                    $"Argument {index + 1} has type '{arguments[index].DisplayName}', "
                    + $"expected '{signature.Parameters[index].DisplayName}'.";
                return false;
            }
        }

        if (expectedType is not null && signature.ReturnType != expectedType)
        {
            resultType = null;
            error =
                $"Call produces '{signature.ReturnType?.DisplayName ?? "void"}', "
                + $"not '{expectedType.DisplayName}'.";
            return false;
        }

        resultType = signature.ReturnType;
        error = null;
        return true;
    }

    private static OperationSignature Build(
        string name,
        OperationCategory category,
        OperandRule[] operands,
        ResultRule result,
        ExplicitTypeRule explicitType = ExplicitTypeRule.None)
    {
        return new OperationSignature(name, category, operands, result, explicitType);
    }

    private static IEnumerable<OperationSignature> IntegerBinary(params string[] names)
    {
        return names.Select(name => Build(
            name,
            OperationCategory.IntegerBinary,
            [OperandRule.Integer, OperandRule.SameAsFirst],
            ResultRule.SameAsFirst));
    }

    private static IEnumerable<OperationSignature> IntegerComparison(params string[] names)
    {
        return names.Select(name => Build(
            name,
            OperationCategory.IntegerComparison,
            [OperandRule.Integer, OperandRule.SameAsFirst],
            ResultRule.I1));
    }

    private static IEnumerable<OperationSignature> FloatingPointBinary(params string[] names)
    {
        return names.Select(name => Build(
            name,
            OperationCategory.FloatingPointBinary,
            [OperandRule.FloatingPoint, OperandRule.SameAsFirst],
            ResultRule.SameAsFirst));
    }

    private static IEnumerable<OperationSignature> FloatingPointComparison(params string[] names)
    {
        return names.Select(name => Build(
            name,
            OperationCategory.FloatingPointComparison,
            [OperandRule.FloatingPoint, OperandRule.SameAsFirst],
            ResultRule.I1));
    }

    private static IEnumerable<OperationSignature> Conversion(params string[] names)
    {
        return names.Select(name => Build(
            name,
            OperationCategory.Conversion,
            [OperandRule.Any],
            ResultRule.ExplicitType,
            ExplicitTypeRule.Any));
    }

    private static bool Matches(
        OperandRule rule,
        CanonicalType operand,
        IReadOnlyList<CanonicalType> operands,
        CanonicalType? explicitType)
    {
        return rule switch
        {
            OperandRule.Any => true,
            OperandRule.Integer => operand is IntegerType,
            OperandRule.FloatingPoint => operand is FloatingPointType,
            OperandRule.Pointer => operand is PointerType,
            OperandRule.I64 => operand == CanonicalTypes.I64,
            OperandRule.Array => operand is ArrayType,
            OperandRule.Slice => operand is SliceType,
            OperandRule.Aggregate => operand is AggregateType,
            OperandRule.SameAsFirst => operand == operands[0],
            OperandRule.SameAsExplicitType => operand == explicitType,
            OperandRule.SliceElement => operands[0] is SliceType slice && operand == slice.ElementType,
            _ => false,
        };
    }

    private static bool MatchesConversion(
        string operation,
        CanonicalType source,
        CanonicalType target,
        out string? error)
    {
        var valid = operation switch
        {
            "ext.s" or "ext.u" => source is IntegerType && target is IntegerType && source.CanWiden(target),
            "trunc" => source is IntegerType && target is IntegerType && source.CanNarrow(target),
            "itof.s" or "itof.u" => source is IntegerType && target is FloatingPointType,
            "fext" => source is FloatingPointType && target is FloatingPointType && source.CanWiden(target),
            "ftrunc" => source is FloatingPointType && target is FloatingPointType && source.CanNarrow(target),
            "ftoi.s" or "ftoi.u" => source is FloatingPointType && target is IntegerType,
            _ => false,
        };

        error = valid
            ? null
            : $"Conversion '{operation}' cannot convert from '{source.DisplayName}' to '{target.DisplayName}'.";
        return valid;
    }

    private static bool MatchesExplicitType(
        ExplicitTypeRule rule,
        CanonicalType? explicitType,
        out string? error)
    {
        var valid = rule switch
        {
            ExplicitTypeRule.None => explicitType is null,
            ExplicitTypeRule.Any => explicitType is not null,
            ExplicitTypeRule.Aggregate => explicitType is AggregateType,
            ExplicitTypeRule.Array => explicitType is ArrayType,
            _ => false,
        };

        error = valid
            ? null
            : "The operation received an incompatible explicit type.";
        return valid;
    }
}
