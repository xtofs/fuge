namespace fuge.Verification;

using fuge;
using fuge.AST;

public static class InstructionPass
{
    public static Result<InstructionAnalysis, Diagnostics> Analyze(ResolvedModule resolved)
    {
        var diagnostics = new List<Diagnostic>();
        var types = new Dictionary<Node, CanonicalType>(ReferenceEqualityComparer.Instance);

        foreach (var function in resolved.Canonical.Ast.Declarations.OfType<FuncDecl>())
        {
            AnalyzeFunction(function, resolved, types, diagnostics);
        }

        if (diagnostics.Count > 0)
        {
            return new Failure<Diagnostics>(new Diagnostics(diagnostics));
        }

        return new Success<InstructionAnalysis>(
            new InstructionAnalysis
            {
                Resolved = resolved,
                Types = types,
            });
    }

    private static void AnalyzeFunction(
        FuncDecl function,
        ResolvedModule resolved,
        IDictionary<Node, CanonicalType> types,
        ICollection<Diagnostic> diagnostics)
    {
        foreach (var block in function.Blocks)
        {
            foreach (var instruction in block.Instructions)
            {
                AnalyzeInstruction(instruction, resolved, types, diagnostics);
            }

            AnalyzeTerminator(block.Final, resolved, types, function, diagnostics);
        }
    }

    private static void AnalyzeInstruction(
        Instruction instruction,
        ResolvedModule resolved,
        IDictionary<Node, CanonicalType> types,
        ICollection<Diagnostic> diagnostics)
    {
        CanonicalType? expected = null;
        VariableSymbol? destination = null;
        if (instruction.Identifier is not null)
        {
            destination = resolved.ResolveAssignment(instruction);
            expected = destination.Type;
        }

        var result = AnalyzeRhs(
            instruction.Rhs,
            expected,
            resolved,
            types,
            diagnostics);

        if (destination is not null && result is not null && result != destination.Type)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.AssignmentTypeMismatch,
                DiagnosticSeverity.Error,
                $"Assignment target '{destination.Name}' has type '{destination.Type.DisplayName}', "
                + $"but the RHS produces '{result.DisplayName}'.",
                instruction.Span));
        }
        else if (destination is null && result is not null && instruction.Rhs is not Call and not IndirectCall)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.AssignmentTypeMismatch,
                DiagnosticSeverity.Error,
                $"A value of type '{result.DisplayName}' must be assigned to a variable.",
                instruction.Span));
        }
        else if (destination is null && instruction.Rhs is Call)
        {
            ValidateVoidCallResult(instruction.Rhs, result, diagnostics);
        }
        else if (destination is null && instruction.Rhs is IndirectCall)
        {
            ValidateVoidCallResult(instruction.Rhs, result, diagnostics);
        }
    }

    private static CanonicalType? AnalyzeRhs(
        Rhs rhs,
        CanonicalType? expected,
        ResolvedModule resolved,
        IDictionary<Node, CanonicalType> types,
        ICollection<Diagnostic> diagnostics)
    {
        var result = rhs switch
        {
            OperandRhs operand => AnalyzeMove(operand, expected, resolved, types, diagnostics),
            UnaryOperation unary => AnalyzeUnary(unary, expected, resolved, types, diagnostics),
            BinaryOperation binary => AnalyzeBinary(binary, expected, resolved, types, diagnostics),
            Conversion conversion => AnalyzeConversion(conversion, resolved, types, diagnostics),
            Load load => AnalyzeLoad(load, resolved, types, diagnostics),
            Store store => AnalyzeStore(store, resolved, types, diagnostics),
            Field field => AnalyzeField(field, resolved, types, diagnostics),
            ElemAddr elemAddr => AnalyzeElemAddr(elemAddr, resolved, types, diagnostics),
            Addr address => AnalyzeAddress(address, resolved, types, diagnostics),
            SliceMake make => AnalyzeSliceMake(make, expected, resolved, types, diagnostics),
            SliceOf of => AnalyzeSliceOf(of, resolved, types, diagnostics),
            SlicePtr ptr => AnalyzeSlicePtr(ptr, resolved, types, diagnostics),
            SliceLen length => AnalyzeSliceLen(length, resolved, types, diagnostics),
            SliceSub sub => AnalyzeSliceSub(sub, resolved, types, diagnostics),
            ElemLoad load => AnalyzeElemLoad(load, resolved, types, diagnostics),
            StoreElem store => AnalyzeElemStore(store, resolved, types, diagnostics),
            Call call => AnalyzeCall(call, resolved, types, diagnostics),
            IndirectCall call => AnalyzeIndirectCall(call, resolved, types, diagnostics),
            _ => throw new NotSupportedException($"Cannot validate RHS '{rhs.GetType().Name}'."),
        };

        if (result is not null)
        {
            types[rhs] = result;
        }

        return result;
    }

    private static CanonicalType? AnalyzeMove(
        OperandRhs move,
        CanonicalType? expected,
        ResolvedModule resolved,
        IDictionary<Node, CanonicalType> types,
        ICollection<Diagnostic> diagnostics)
    {
        var contextualType = NaturalOperandType(move.Operand, resolved) is null
            ? expected
            : null;
        return AnalyzeOperand(move.Operand, contextualType, resolved, types, diagnostics);
    }

    private static CanonicalType? AnalyzeUnary(
        UnaryOperation operation,
        CanonicalType? expected,
        ResolvedModule resolved,
        IDictionary<Node, CanonicalType> types,
        ICollection<Diagnostic> diagnostics)
    {
        var operand = AnalyzeOperand(
            operation.Operand,
            expected,
            resolved,
            types,
            diagnostics);
        return operand is null
            ? null
            : ValidateOperation(operation.Operator, [operand], null, null, operation.Span, diagnostics);
    }

    private static CanonicalType? AnalyzeBinary(
        BinaryOperation operation,
        CanonicalType? expected,
        ResolvedModule resolved,
        IDictionary<Node, CanonicalType> types,
        ICollection<Diagnostic> diagnostics)
    {
        var signature = OperationSemantics.Signatures[operation.Operator];
        var operandHint = NaturalOperandType(operation.Left, resolved)
            ?? NaturalOperandType(operation.Right, resolved)
            ?? (signature.ResultRule is ResultRule.SameAsFirst ? expected : null);
        var left = AnalyzeOperand(operation.Left, operandHint, resolved, types, diagnostics);
        var right = AnalyzeOperand(operation.Right, left, resolved, types, diagnostics);
        if (left is null || right is null)
        {
            return null;
        }

        return ValidateOperation(
            operation.Operator,
            [left, right],
            null,
            null,
            operation.Span,
            diagnostics);
    }

    private static CanonicalType? AnalyzeConversion(
        Conversion conversion,
        ResolvedModule resolved,
        IDictionary<Node, CanonicalType> types,
        ICollection<Diagnostic> diagnostics)
    {
        if (!resolved.Canonical.Types.TryGetValue(conversion.TargetType, out var target))
        {
            return null;
        }

        var source = AnalyzeOperand(
            conversion.Operand,
            null,
            resolved,
            types,
            diagnostics);
        return source is null
            ? null
            : ValidateOperation(
                conversion.Operator,
                [source],
                target,
                null,
                conversion.Span,
                diagnostics);
    }

    private static CanonicalType? AnalyzeLoad(
        Load load,
        ResolvedModule resolved,
        IDictionary<Node, CanonicalType> types,
        ICollection<Diagnostic> diagnostics)
    {
        var explicitType = resolved.Canonical.Types[load.Type];
        var address = AnalyzeOperand(
            load.Address,
            CanonicalTypes.Pointer,
            resolved,
            types,
            diagnostics);
        return address is null
            ? null
            : ValidateOperation(
                "load",
                [address],
                explicitType,
                explicitType,
                load.Span,
                diagnostics);
    }

    private static CanonicalType? AnalyzeStore(
        Store store,
        ResolvedModule resolved,
        IDictionary<Node, CanonicalType> types,
        ICollection<Diagnostic> diagnostics)
    {
        var explicitType = resolved.Canonical.Types[store.Type];
        var address = AnalyzeOperand(
            store.Address,
            CanonicalTypes.Pointer,
            resolved,
            types,
            diagnostics);
        var value = AnalyzeOperand(
            store.Value,
            explicitType,
            resolved,
            types,
            diagnostics);
        if (address is null || value is null)
        {
            return null;
        }

        return ValidateOperation(
            "store",
            [address, value],
            explicitType,
            null,
            store.Span,
            diagnostics);
    }

    private static CanonicalType? AnalyzeField(
        Field field,
        ResolvedModule resolved,
        IDictionary<Node, CanonicalType> types,
        ICollection<Diagnostic> diagnostics)
    {
        var address = AnalyzeOperand(
            field.Address,
            CanonicalTypes.Pointer,
            resolved,
            types,
            diagnostics);
        var aggregate = resolved.ResolveAggregate(field);
        resolved.ResolveField(field);
        return address is null
            ? null
            : ValidateOperation(
                "field",
                [address],
                aggregate.Type,
                CanonicalTypes.Pointer,
                field.Span,
                diagnostics);
    }

    private static CanonicalType? AnalyzeElemAddr(
        ElemAddr elemAddr,
        ResolvedModule resolved,
        IDictionary<Node, CanonicalType> types,
        ICollection<Diagnostic> diagnostics)
    {
        var elementType = resolved.Canonical.Types[elemAddr.ElementType];
        var address = AnalyzeOperand(
            elemAddr.Address,
            CanonicalTypes.Pointer,
            resolved,
            types,
            diagnostics);
        var index = AnalyzeOperand(
            elemAddr.Index,
            CanonicalTypes.I64,
            resolved,
            types,
            diagnostics);
        return address is null || index is null
            ? null
            : ValidateOperation(
                "elemaddr",
                [address, index],
                elementType,
                CanonicalTypes.Pointer,
                elemAddr.Span,
                diagnostics);
    }

    private static CanonicalType? AnalyzeAddress(
        Addr address,
        ResolvedModule resolved,
        IDictionary<Node, CanonicalType> types,
        ICollection<Diagnostic> diagnostics)
    {
        var variable = resolved.ResolveVariableSymbol(address);
        if (!variable.IsSlot)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.NonSlotAddress,
                DiagnosticSeverity.Error,
                $"Variable '{variable.Name}' must be declared with 'slot' before taking its address.",
                address.Span));
            return null;
        }

        types[address] = CanonicalTypes.Pointer;
        return CanonicalTypes.Pointer;
    }

    private static CanonicalType? AnalyzeSliceMake(
        SliceMake make,
        CanonicalType? expected,
        ResolvedModule resolved,
        IDictionary<Node, CanonicalType> types,
        ICollection<Diagnostic> diagnostics)
    {
        var pointer = AnalyzeOperand(
            make.Pointer,
            CanonicalTypes.Pointer,
            resolved,
            types,
            diagnostics);
        var length = AnalyzeOperand(
            make.Length,
            CanonicalTypes.I64,
            resolved,
            types,
            diagnostics);
        return pointer is null || length is null
            ? null
            : ValidateOperation(
                "slice::make",
                [pointer, length],
                null,
                expected,
                make.Span,
                diagnostics);
    }

    private static CanonicalType? AnalyzeSliceOf(
        SliceOf of,
        ResolvedModule resolved,
        IDictionary<Node, CanonicalType> types,
        ICollection<Diagnostic> diagnostics)
    {
        var pointer = AnalyzeOperand(
            of.Pointer,
            CanonicalTypes.Pointer,
            resolved,
            types,
            diagnostics);
        var array = resolved.Canonical.Types[of.Type];
        return pointer is null
            ? null
            : ValidateOperation(
                "slice::of",
                [pointer],
                array,
                null,
                of.Span,
                diagnostics);
    }

    private static CanonicalType? AnalyzeSlicePtr(
        SlicePtr slice,
        ResolvedModule resolved,
        IDictionary<Node, CanonicalType> types,
        ICollection<Diagnostic> diagnostics)
    {
        var operand = AnalyzeSliceOperand(slice.Slice, resolved, types, diagnostics);
        return operand is null
            ? null
            : ValidateOperation("slice::ptr", [operand], null, CanonicalTypes.Pointer, slice.Span, diagnostics);
    }

    private static CanonicalType? AnalyzeSliceLen(
        SliceLen length,
        ResolvedModule resolved,
        IDictionary<Node, CanonicalType> types,
        ICollection<Diagnostic> diagnostics)
    {
        var operand = AnalyzeSliceOperand(length.Slice, resolved, types, diagnostics);
        return operand is null
            ? null
            : ValidateOperation("slice::len", [operand], null, CanonicalTypes.I64, length.Span, diagnostics);
    }

    private static CanonicalType? AnalyzeSliceSub(
        SliceSub sub,
        ResolvedModule resolved,
        IDictionary<Node, CanonicalType> types,
        ICollection<Diagnostic> diagnostics)
    {
        var slice = AnalyzeSliceOperand(sub.Slice, resolved, types, diagnostics);
        var low = AnalyzeOperand(sub.Low, CanonicalTypes.I64, resolved, types, diagnostics);
        var high = AnalyzeOperand(sub.High, CanonicalTypes.I64, resolved, types, diagnostics);
        return slice is null || low is null || high is null
            ? null
            : ValidateOperation(
                "slice::sub",
                [slice, low, high],
                null,
                slice,
                sub.Span,
                diagnostics);
    }

    private static CanonicalType? AnalyzeElemLoad(
        ElemLoad load,
        ResolvedModule resolved,
        IDictionary<Node, CanonicalType> types,
        ICollection<Diagnostic> diagnostics)
    {
        var slice = AnalyzeSliceOperand(load.Slice, resolved, types, diagnostics);
        var index = AnalyzeOperand(load.Index, CanonicalTypes.I64, resolved, types, diagnostics);
        if (slice is null || index is null)
        {
            return null;
        }

        var elementType = ((SliceType)slice).ElementType;
        return ValidateOperation(
            "elem::load",
            [slice, index],
            null,
            elementType,
            load.Span,
            diagnostics);
    }

    private static CanonicalType? AnalyzeElemStore(
        StoreElem store,
        ResolvedModule resolved,
        IDictionary<Node, CanonicalType> types,
        ICollection<Diagnostic> diagnostics)
    {
        var slice = AnalyzeSliceOperand(store.Slice, resolved, types, diagnostics);
        var index = AnalyzeOperand(store.Index, CanonicalTypes.I64, resolved, types, diagnostics);
        var value = AnalyzeOperand(
            store.Value,
            slice is SliceType sliceType ? sliceType.ElementType : null,
            resolved,
            types,
            diagnostics);
        return slice is null || index is null || value is null
            ? null
            : ValidateOperation(
                "elem::store",
                [slice, index, value],
                null,
                null,
                store.Span,
                diagnostics);
    }

    private static CanonicalType? AnalyzeCall(
        Call call,
        ResolvedModule resolved,
        IDictionary<Node, CanonicalType> types,
        ICollection<Diagnostic> diagnostics)
    {
        var function = resolved.ResolveFunction(call);
        var arguments = AnalyzeArguments(
            call.Arguments,
            function.Signature.Parameters,
            resolved,
            types,
            diagnostics);
        if (arguments is null)
        {
            return null;
        }

        if (!OperationSemantics.TryValidateCall(
            function.Signature,
            arguments,
            null,
            out var result,
            out var error))
        {
            AddDiagnostic(DiagnosticCodes.InvalidCall, error!, call.Span, diagnostics);
        }

        return result;
    }

    private static CanonicalType? AnalyzeIndirectCall(
        IndirectCall call,
        ResolvedModule resolved,
        IDictionary<Node, CanonicalType> types,
        ICollection<Diagnostic> diagnostics)
    {
        var callee = AnalyzeOperand(
            call.Callee,
            CanonicalTypes.Pointer,
            resolved,
            types,
            diagnostics);
        var parameters = new CanonicalType[call.Signature.Parameters.Length];
        for (var index = 0; index < call.Signature.Parameters.Length; index++)
        {
            parameters[index] = resolved.Canonical.Types[call.Signature.Parameters[index]];
        }

        var returnType = call.Signature.ReturnType is null
            ? null
            : resolved.Canonical.Types[call.Signature.ReturnType];
        var signature = new FunctionSignature(parameters, returnType);
        var arguments = AnalyzeArguments(
            call.Arguments,
            signature.Parameters,
            resolved,
            types,
            diagnostics);
        if (callee is null || arguments is null)
        {
            return null;
        }

        if (callee != CanonicalTypes.Pointer)
        {
            AddDiagnostic(
                DiagnosticCodes.OperandTypeMismatch,
                $"Indirect-call target must have type '{CanonicalTypes.Pointer.DisplayName}'.",
                call.Callee.Span,
                diagnostics);
            return null;
        }

        if (!OperationSemantics.TryValidateCall(
            signature,
            arguments,
            null,
            out var result,
            out var error))
        {
            AddDiagnostic(DiagnosticCodes.InvalidCall, error!, call.Span, diagnostics);
        }

        return result;
    }

    private static IReadOnlyList<CanonicalType>? AnalyzeArguments(
        IReadOnlyList<Operand> arguments,
        IReadOnlyList<CanonicalType> parameters,
        ResolvedModule resolved,
        IDictionary<Node, CanonicalType> types,
        ICollection<Diagnostic> diagnostics)
    {
        if (arguments.Count != parameters.Count)
        {
            return arguments.Select(argument => NaturalOperandType(argument, resolved)
                ?? (argument is Int ? CanonicalTypes.I64 : CanonicalTypes.F64)).ToArray();
        }

        var values = new CanonicalType[arguments.Count];
        for (var index = 0; index < arguments.Count; index++)
        {
            var value = AnalyzeOperand(
                arguments[index],
                parameters[index],
                resolved,
                types,
                diagnostics,
                DiagnosticCodes.InvalidCall);
            if (value is null)
            {
                return null;
            }

            values[index] = value;
        }

        return values;
    }

    private static CanonicalType? AnalyzeSliceOperand(
        Operand operand,
        ResolvedModule resolved,
        IDictionary<Node, CanonicalType> types,
        ICollection<Diagnostic> diagnostics)
    {
        var type = AnalyzeOperand(operand, null, resolved, types, diagnostics);
        if (type is not null and not SliceType)
        {
            AddDiagnostic(
                DiagnosticCodes.OperandTypeMismatch,
                $"Operand '{operand}' must be a slice, but has type '{type.DisplayName}'.",
                operand.Span,
                diagnostics);
            return null;
        }

        return type;
    }

    private static CanonicalType? AnalyzeOperand(
        Operand operand,
        CanonicalType? expected,
        ResolvedModule resolved,
        IDictionary<Node, CanonicalType> types,
        ICollection<Diagnostic> diagnostics,
        string typeMismatchCode = DiagnosticCodes.OperandTypeMismatch)
    {
        CanonicalType? result = null;
        switch (operand)
        {
            case Var variable:
                result = resolved.ResolveVariable(variable).Type;
                break;
            case Int integer when expected is IntegerType:
                if (FitsInteger(integer.Value, expected))
                {
                    result = expected;
                }
                else
                {
                    diagnostics.Add(new Diagnostic(
                        DiagnosticCodes.ConstantOutOfRange,
                        DiagnosticSeverity.Error,
                        $"Integer literal {integer.Value} does not fit type '{expected.DisplayName}'.",
                        integer.Span));
                }
                break;
            case Float when expected is FloatingPointType:
                result = expected;
                break;
            case Int:
                if (expected is null)
                {
                    diagnostics.Add(new Diagnostic(
                        DiagnosticCodes.OperandTypeMismatch,
                        DiagnosticSeverity.Error,
                        $"Integer literal {((Int)operand).Value} has no contextual type.",
                        operand.Span));
                }
                else
                {
                    AddOperandMismatch(operand, expected, typeMismatchCode, diagnostics);
                }
                break;
            case Float:
                if (expected is null)
                {
                    diagnostics.Add(new Diagnostic(
                        DiagnosticCodes.OperandTypeMismatch,
                        DiagnosticSeverity.Error,
                        "Floating-point literal has no contextual type.",
                        operand.Span));
                }
                else
                {
                    AddOperandMismatch(operand, expected, typeMismatchCode, diagnostics);
                }
                break;
        }

        if (result is not null && expected is not null && result != expected)
        {
            AddDiagnostic(
                typeMismatchCode,
                $"Operand has type '{result.DisplayName}', expected '{expected.DisplayName}'.",
                operand.Span,
                diagnostics);
            result = null;
        }

        if (result is not null)
        {
            types[operand] = result;
        }

        return result;
    }

    private static CanonicalType? ValidateOperation(
        string operation,
        IReadOnlyList<CanonicalType> operands,
        CanonicalType? explicitType,
        CanonicalType? expected,
        Parsing.TextSpan span,
        ICollection<Diagnostic> diagnostics)
    {
        if (!OperationSemantics.TryInferResult(
            operation,
            operands,
            explicitType,
            expected,
            out var result,
            out var error))
        {
            var code = OperationSemantics.Signatures[operation].Category is OperationCategory.Conversion
                ? DiagnosticCodes.InvalidConversion
                : DiagnosticCodes.OperandTypeMismatch;
            diagnostics.Add(new Diagnostic(
                code,
                DiagnosticSeverity.Error,
                error!,
                span));
        }

        return result;
    }

    private static void AnalyzeTerminator(
        Terminator terminator,
        ResolvedModule resolved,
        IDictionary<Node, CanonicalType> types,
        FuncDecl function,
        ICollection<Diagnostic> diagnostics)
    {
        switch (terminator)
        {
            case Br branch:
                AnalyzeOperand(
                    branch.Operand,
                    CanonicalTypes.I1,
                    resolved,
                    types,
                    diagnostics);
                break;
            case Switch switchTerminator:
                var type = AnalyzeOperand(
                    switchTerminator.Operand,
                    null,
                    resolved,
                    types,
                    diagnostics);
                if (type is not IntegerType)
                {
                    AddDiagnostic(
                        DiagnosticCodes.InvalidBranchCondition,
                        "Switch operand must have an integer type.",
                        switchTerminator.Operand.Span,
                        diagnostics);
                    break;
                }

                var cases = new HashSet<long>();
                foreach (var (value, _) in switchTerminator.Cases)
                {
                    if (!cases.Add(value))
                    {
                        AddDiagnostic(
                            DiagnosticCodes.DuplicateSwitchCase,
                            $"Switch case value {value} is duplicated.",
                            switchTerminator.Span,
                            diagnostics);
                    }

                    if (!FitsInteger(value, type))
                    {
                        AddDiagnostic(
                            DiagnosticCodes.ConstantOutOfRange,
                            $"Switch case value {value} does not fit type '{type.DisplayName}'.",
                            switchTerminator.Span,
                            diagnostics);
                    }
                }
                break;
            case Ret ret when ret.Operand is not null:
                if (function.ReturnType is not null)
                {
                    var returnType = resolved.Canonical.Types[function.ReturnType];
                    AnalyzeOperand(ret.Operand, returnType, resolved, types, diagnostics);
                }
                break;
        }
    }

    private static CanonicalType? NaturalOperandType(
        Operand operand,
        ResolvedModule resolved)
    {
        return operand switch
        {
            Var variable => resolved.ResolveVariable(variable).Type,
            _ => null,
        };
    }

    private static bool FitsInteger(long value, CanonicalType type)
    {
        var integer = (IntegerType)type;
        if (integer.Bits == 1)
        {
            return value is 0 or 1;
        }

        var min = integer.Bits == 64
            ? long.MinValue
            : -(1L << (integer.Bits - 1));
        var unsignedMax = integer.Bits == 64
            ? ulong.MaxValue
            : ((1UL << integer.Bits) - 1);
        return value >= min
            && (value >= 0 ? (ulong)value <= unsignedMax : true);
    }

    private static void ValidateVoidCallResult(
        Rhs call,
        CanonicalType? result,
        ICollection<Diagnostic> diagnostics)
    {
        if (result is not null)
        {
            AddDiagnostic(
                DiagnosticCodes.InvalidCall,
                $"A call producing '{result.DisplayName}' cannot be used as an unassigned effect.",
                call.Span,
                diagnostics);
        }
    }

    private static void AddOperandMismatch(
        Operand operand,
        CanonicalType expected,
        string code,
        ICollection<Diagnostic> diagnostics)
    {
        AddDiagnostic(
            code,
            $"Operand cannot be converted implicitly to '{expected.DisplayName}'.",
            operand.Span,
            diagnostics);
    }

    private static void AddDiagnostic(
        string code,
        string message,
        Parsing.TextSpan span,
        ICollection<Diagnostic> diagnostics)
    {
        diagnostics.Add(new Diagnostic(code, DiagnosticSeverity.Error, message, span));
    }
}
