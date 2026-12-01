namespace fuge.Lowering;

using System.Globalization;
using System.Text;
using fuge.AST;
using fuge.Verification;

/// <summary>
/// Emits C for a resolved, but not yet fully verified, Fuge module.
/// Callers must not treat the output as UB-safe until the verifier is complete.
/// </summary>
public sealed class CEmitter
{
    private readonly ResolvedModule _module;
    private readonly StringBuilder _output = new StringBuilder();
    private FuncDecl? _function;

    public CEmitter(ResolvedModule module)
    {
        _module = module;
    }

    public string Emit()
    {
        _output.AppendLine("#include <stddef.h>");
        _output.AppendLine("#include <stdint.h>");
        _output.AppendLine("#include <string.h>");
        _output.AppendLine();

        foreach (var declaration in _module.Canonical.Ast.Declarations)
        {
            EmitDeclaration(declaration);
            _output.AppendLine();
        }

        return _output.ToString();
    }

    private void EmitDeclaration(Decl declaration)
    {
        switch (declaration)
        {
            case StructDecl structure:
                EmitAggregate("struct", structure.Name, structure.Fields);
                break;
            case UnionDecl union:
                EmitAggregate("union", union.Name, union.Fields);
                break;
            case FuncDecl function:
                EmitFunction(function);
                break;
            default:
                throw new NotSupportedException($"Cannot emit declaration '{declaration.GetType().Name}'.");
        }
    }

    private void EmitAggregate(string keyword, string name, IEnumerable<VarDecl> fields)
    {
        _output.Append(keyword)
            .Append(' ')
            .Append(Mangle(name))
            .AppendLine(" {");
        foreach (var field in fields)
        {
            _output.Append("  ");
            AppendDeclaration(field, indent: false);
            _output.AppendLine(";");
        }
        _output.AppendLine("};");
    }

    private void EmitFunction(FuncDecl function)
    {
        _function = function;
        var signature = _module.Canonical.Functions[function];
        AppendCType(signature.ReturnType ?? null);
        _output.Append(' ')
            .Append(Mangle(function.Name))
            .Append('(');
        AppendParameters(function.Params, signature.Parameters);
        _output.AppendLine(") {");

        foreach (var local in function.Locals)
        {
            _output.Append("  ");
            AppendDeclaration(local, indent: false);
            _output.AppendLine(";");
        }

        foreach (var block in function.Blocks)
        {
            EmitBlock(block);
        }

        _output.AppendLine("}");
        _function = null;
    }

    private void AppendParameters(
        IReadOnlyList<VarDecl> parameters,
        IReadOnlyList<CanonicalType> types)
    {
        if (parameters.Count == 0)
        {
            _output.Append("void");
            return;
        }

        for (var index = 0; index < parameters.Count; index++)
        {
            if (index > 0)
            {
                _output.Append(", ");
            }

            AppendCType(types[index]);
            _output.Append(' ').Append(Mangle(parameters[index].Name));
        }
    }

    private void AppendDeclaration(VarDecl declaration, bool indent)
    {
        if (indent)
        {
            _output.Append("  ");
        }

        var type = _module.Canonical.Types[declaration.Type];
        if (type is ArrayType array)
        {
            AppendCType(array.ElementType);
            _output.Append(' ')
                .Append(Mangle(declaration.Name))
                .Append('[')
                .Append(array.Length)
                .Append(']');
            return;
        }

        AppendCType(type);
        _output.Append(' ').Append(Mangle(declaration.Name));
    }

    private void EmitBlock(Block block)
    {
        _output.Append(Mangle(block.Label)).AppendLine(":");
        foreach (var instruction in block.Instructions)
        {
            EmitInstruction(instruction);
        }

        EmitTerminator(block.Final);
    }

    private void EmitInstruction(Instruction instruction)
    {
        _output.Append("  ");
        if (instruction.Identifier is not null)
        {
            var assignment = _module.ResolveAssignment(instruction);
            EmitAssignment(assignment, instruction.Rhs);
            return;
        }

        EmitEffect(instruction.Rhs);
    }

    private void EmitAssignment(VariableSymbol target, Rhs rhs)
    {
        var name = Mangle(target.Name);
        switch (rhs)
        {
            case OperandRhs operand:
                _output.Append(name).Append(" = ").Append(EmitOperand(operand.Operand)).AppendLine(";");
                break;
            case UnaryOperation unary:
                _output.Append(name).Append(" = ").Append(EmitUnary(unary)).AppendLine(";");
                break;
            case BinaryOperation binary:
                _output.Append(name).Append(" = ").Append(EmitBinary(binary)).AppendLine(";");
                break;
            case Conversion conversion:
                _output.Append(name).Append(" = ").Append(EmitConversion(conversion)).AppendLine(";");
                break;
            case Load load:
                EmitLoad(name, load, target.Type);
                break;
            case Field field:
                var aggregate = _module.ResolveAggregate(field);
                var fieldSymbol = _module.ResolveField(field);
                _output.Append(name)
                    .Append(" = ")
                    .Append(EmitOperand(field.Address))
                    .Append(" + offsetof(struct ")
                    .Append(Mangle(aggregate.Name))
                    .Append(", ")
                    .Append(Mangle(fieldSymbol.Name))
                    .AppendLine(");");
                break;
            case ElemAddr elemAddr:
                var elementType = _module.Canonical.Types[elemAddr.ElementType];
                _output.Append(name)
                    .Append(" = ")
                    .Append(EmitOperand(elemAddr.Address))
                    .Append(" + ")
                    .Append(EmitOperand(elemAddr.Index))
                    .Append(" * sizeof(")
                    .Append(CType(elementType))
                    .AppendLine(");");
                break;
            case Addr address:
                var slot = _module.ResolveVariableSymbol(address);
                _output.Append(name)
                    .Append(" = (uintptr_t)&")
                    .Append(Mangle(slot.Name))
                    .AppendLine(";");
                break;
            case Call call:
                _output.Append(name).Append(" = ").Append(EmitCall(call)).AppendLine(";");
                break;
            default:
                throw new NotSupportedException($"C emission for '{rhs.GetType().Name}' is not implemented.");
        }
    }

    private void EmitEffect(Rhs rhs)
    {
        switch (rhs)
        {
            case Store store:
                var value = EmitOperand(store.Value);
                var address = EmitOperand(store.Address);
                var type = _module.Canonical.Types[store.Type];
                _output.Append("memcpy((void *)")
                    .Append(address)
                    .Append(", &")
                    .Append(value)
                    .Append(", sizeof(")
                    .Append(CType(type))
                    .AppendLine("));");
                break;
            case Call call:
                _output.Append(EmitCall(call)).AppendLine(";");
                break;
            default:
                throw new NotSupportedException($"C emission for effect '{rhs.GetType().Name}' is not implemented.");
        }
    }

    private void EmitLoad(string target, Load load, CanonicalType targetType)
    {
        _output.Append("memcpy(&")
            .Append(target)
            .Append(", (void *)")
            .Append(EmitOperand(load.Address))
            .Append(", sizeof(")
            .Append(CType(targetType))
            .AppendLine("));");
    }

    private string EmitUnary(UnaryOperation operation)
    {
        var operand = EmitOperand(operation.Operand);
        return operation.Operator switch
        {
            "not" => $"~{operand}",
            "fneg" => $"-{operand}",
            _ => throw new NotSupportedException($"Unary operation '{operation.Operator}' is not implemented."),
        };
    }

    private string EmitBinary(BinaryOperation operation)
    {
        var left = EmitOperand(operation.Left);
        var right = EmitOperand(operation.Right);
        var binaryOperator = operation.Operator switch
        {
            "add" or "fadd" => "+",
            "sub" or "fsub" => "-",
            "mul" or "fmul" => "*",
            "and" => "&",
            "or" => "|",
            "xor" => "^",
            "div.s" or "div.u" => "/",
            "rem.s" or "rem.u" => "%",
            "fdiv" => "/",
            "eq" or "feq" => "==",
            "ne" or "fne" => "!=",
            "lt.s" or "lt.u" or "flt" => "<",
            "le.s" or "le.u" or "fle" => "<=",
            "gt.s" or "gt.u" or "fgt" => ">",
            "ge.s" or "ge.u" or "fge" => ">=",
            "shl" => $"<< ({right} & (sizeof({left}) * 8 - 1))",
            "shr.s" or "shr.u" => $">> ({right} & (sizeof({left}) * 8 - 1))",
            _ => throw new NotSupportedException($"Binary operation '{operation.Operator}' is not implemented."),
        };

        if (operation.Operator.EndsWith(".s", StringComparison.Ordinal))
        {
            var signedType = SignedCType(_module.ResolveOperandType(operation.Left));
            return $"(({signedType}){left} {binaryOperator} ({signedType}){right})";
        }

        if (binaryOperator.StartsWith("<<", StringComparison.Ordinal)
            || binaryOperator.StartsWith(">>", StringComparison.Ordinal))
        {
            return $"({left} {binaryOperator})";
        }

        return $"({left} {binaryOperator} {right})";
    }

    private string EmitConversion(Conversion conversion)
    {
        var operand = EmitOperand(conversion.Operand);
        var target = _module.Canonical.Types[conversion.TargetType];
        var source = _module.ResolveOperandType(conversion.Operand);
        return conversion.Operator switch
        {
            "ext.s" => $"(({CType(target)})({SignedCType(source)}){operand})",
            "ext.u" or "trunc" => $"(({CType(target)}){operand})",
            "itof.s" => $"(({CType(target)})({SignedCType(source)}){operand})",
            "itof.u" or "fext" or "ftrunc" => $"(({CType(target)}){operand})",
            "ftoi.s" or "ftoi.u" => throw new NotSupportedException(
                "Saturating float-to-integer lowering is not implemented in this vertical slice."),
            _ => throw new NotSupportedException(
                $"Conversion '{conversion.Operator}' is not implemented."),
        };
    }

    private string EmitCall(Call call)
    {
        var function = _module.ResolveFunction(call);
        return $"{Mangle(function.Name)}({string.Join(", ", call.Arguments.Select(EmitOperand))})";
    }

    private string EmitOperand(Operand operand)
    {
        return operand switch
        {
            Int integer => integer.Value.ToString(CultureInfo.InvariantCulture),
            Float floatingPoint => floatingPoint.Value.ToString(
                "0.0################",
                CultureInfo.InvariantCulture),
            Var variable => Mangle(_module.ResolveVariable(variable).Name),
            _ => throw new NotSupportedException($"Operand '{operand.GetType().Name}' is not implemented."),
        };
    }

    private void EmitTerminator(Terminator terminator)
    {
        _output.Append("  ");
        switch (terminator)
        {
            case Jmp jump:
                _output.Append("goto ").Append(Mangle(_module.ResolveLabel(jump).Name)).AppendLine(";");
                break;
            case Br branch:
                var condition = EmitOperand(branch.Operand);
                _output.Append("if (")
                    .Append(condition)
                    .Append(") goto ")
                    .Append(Mangle(_module.ResolveLabel(branch, 0).Name))
                    .Append("; else goto ")
                    .Append(Mangle(_module.ResolveLabel(branch, 1).Name))
                    .AppendLine(";");
                break;
            case Switch switchTerminator:
                EmitSwitch(switchTerminator);
                break;
            case Ret ret:
                _output.Append("return");
                if (ret.Operand is not null)
                {
                    _output.Append(' ').Append(EmitOperand(ret.Operand));
                }
                _output.AppendLine(";");
                break;
            case Trap:
                _output.AppendLine("__builtin_trap();");
                break;
            default:
                throw new NotSupportedException(
                    $"Terminator '{terminator.GetType().Name}' is not implemented.");
        }
    }

    private void EmitSwitch(Switch switchTerminator)
    {
        _output.Append("switch (")
            .Append(EmitOperand(switchTerminator.Operand))
            .AppendLine(") {");
        for (var index = 0; index < switchTerminator.Cases.Length; index++)
        {
            var caseValue = switchTerminator.Cases[index];
            var label = _module.ResolveLabel(switchTerminator, index + 1);
            _output.Append("    case ")
                .Append(caseValue.CaseValue)
                .Append(": goto ")
                .Append(Mangle(label.Name))
                .AppendLine(";");
        }

        _output.Append("    default: goto ")
            .Append(Mangle(_module.ResolveLabel(switchTerminator).Name))
            .AppendLine(";");
        _output.AppendLine("  }");
    }

    private static string Mangle(string identifier)
    {
        return $"fuge_{identifier}";
    }

    private static string CType(CanonicalType type)
    {
        return type switch
        {
            IntegerType integer => integer.Bits switch
            {
                1 => "uint8_t",
                8 => "uint8_t",
                16 => "uint16_t",
                32 => "uint32_t",
                64 => "uint64_t",
                _ => throw new InvalidOperationException(),
            },
            FloatingPointType floatingPoint => floatingPoint.Bits == 32 ? "float" : "double",
            PointerType => "uintptr_t",
            AggregateType aggregate => $"{(aggregate.Kind == AggregateKind.Struct ? "struct" : "union")} {Mangle(aggregate.Name)}",
            SliceType => throw new NotSupportedException("Slice C types are not implemented in this vertical slice."),
            ArrayType => throw new NotSupportedException("Arrays must be emitted in declaration context."),
            _ => throw new NotSupportedException($"C type mapping for '{type.GetType().Name}' is unavailable."),
        };
    }

    private void AppendCType(CanonicalType? type)
    {
        _output.Append(type is null ? "void" : CType(type));
    }

    private static string SignedCType(CanonicalType type)
    {
        return type switch
        {
            IntegerType integer => integer.Bits switch
            {
                1 => "int8_t",
                8 => "int8_t",
                16 => "int16_t",
                32 => "int32_t",
                64 => "int64_t",
                _ => throw new InvalidOperationException(),
            },
            _ => throw new InvalidOperationException($"Type '{type.DisplayName}' is not an integer."),
        };
    }
}
