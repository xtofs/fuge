namespace fuge.Parsing;

using System.Diagnostics.CodeAnalysis;
using fuge.AST;
using static Parser;

public static class Grammar
{
    private static readonly TryParse<Unit> NewLine =
        Expect(TokenClass.NEWLINE).AtLeastOne().Select(_ => new Unit());

    private static readonly TryParse<Unit> OptionalNewLine =
        NewLine.Maybe().Select(_ => new Unit());

    private static readonly TryParse<string> Name = Expect(TokenClass.IDENT);
    private static readonly TryParse<string> Word = Expect(TokenClass.IDENT, TokenClass.QNAME);

    private static readonly Dictionary<string, PrimitiveTypeRef> PrimitiveTypes = new(StringComparer.Ordinal)
    {
        ["i1"] = PrimitiveTypeRef.i1,
        ["i8"] = PrimitiveTypeRef.i8,
        ["i16"] = PrimitiveTypeRef.i16,
        ["i32"] = PrimitiveTypeRef.i32,
        ["i64"] = PrimitiveTypeRef.i64,
        ["f32"] = PrimitiveTypeRef.f32,
        ["f64"] = PrimitiveTypeRef.f64,
        ["ptr"] = PrimitiveTypeRef.ptr,
    };

    private static readonly HashSet<string> UnaryOperators = ["not", "fneg"];
    private static readonly HashSet<string> BinaryOperators =
    [
        "add", "sub", "mul", "div.s", "div.u", "rem.s", "rem.u",
        "and", "or", "xor", "shl", "shr.s", "shr.u",
        "eq", "ne", "lt.s", "lt.u", "le.s", "le.u", "gt.s", "gt.u", "ge.s", "ge.u",
        "fadd", "fsub", "fmul", "fdiv", "feq", "fne", "flt", "fle", "fgt", "fge",
    ];
    private static readonly HashSet<string> ConversionOperators =
        ["ext.s", "ext.u", "trunc", "itof.s", "itof.u", "fext", "ftrunc", "ftoi.s", "ftoi.u"];

    private static readonly TryParse<PrimitiveTypeRef> PrimitiveType =
        Name.Satisfy(PrimitiveTypes.ContainsKey).Select(name => PrimitiveTypes[name] with { });

    private static readonly TryParse<ArrayTypeRef> ArrayType = Lazy(() =>
        Seq(
            Punct("["),
            Integer.Satisfy(length => length is >= int.MinValue and <= int.MaxValue),
            Keyword("x"),
            Type!,
            Punct("]"),
            (_, length, _, elementType, _) => new ArrayTypeRef((int)length, elementType)));

    private static readonly TryParse<TypeRef> SliceType = Lazy(() =>
        Seq(
            Keyword("slice"),
            Type!,
            (_, elementType) => (TypeRef)new SliceTypeRef(elementType)));

    private static readonly TryParse<TypeRef> NamedType =
        Name.Select(name => (TypeRef)new NamedTypeRef(name));

    private static readonly TryParse<TypeRef> Type = Lazy(() =>
        Alt(
            PrimitiveType.Cast<PrimitiveTypeRef, TypeRef>(),
            SliceType,
            ArrayType.Cast<ArrayTypeRef, TypeRef>(),
            NamedType));

    private static readonly TryParse<VarDecl> TypedName =
        Seq(Name, Punct(":"), Type, (name, _, type) => new VarDecl(name, type));

    private static readonly TryParse<IReadOnlyList<VarDecl>> TypedNames = Lazy(() =>
        TypedName.Separated(Seq(Punct(","), OptionalNewLine, (_, _) => new Unit())));

    private static readonly TryParse<Operand> Operand = Alt(
        Name.Select(name => (Operand)new Var(name)),
        Integer.Select(value => (Operand)new Int(value)),
        FloatingPoint.Select(value => (Operand)new Float(value)));

    private static readonly TryParse<IReadOnlyList<Operand>> Operands =
        Operand.Separated(Punct(","));

    private static readonly TryParse<Call> DirectCall = Lazy(() =>
        Seq(
            Keyword("call"),
            Name,
            InParenthesis(
                Punct("("),
                Operands.Maybe().Select(values => values ?? []),
                Punct(")")
            ),
            static (_, callee, arguments) => new Call(callee, [.. arguments])));

    private static readonly TryParse<Signature> Signature = Lazy(() =>
        Seq(
            InParenthesis(
                Punct("("),
                Type.Separated(Punct(",")).Maybe().Select(values => values ?? []),
                Punct(")")),
            Seq(Punct("->"), Type, (_, returnType) => returnType).Maybe(),
            (parameters, returnType) => new Signature(parameters.ToArray(), returnType)));

    private static readonly TryParse<IndirectCall> IndirectCall = Lazy(() =>
        Seq(
            Keyword("call::ind"),
            Operand,
            InParenthesis(
                Punct("("),
                Operands.Maybe().Select(values => values ?? []),
                Punct(")")),
            Punct(":"),
            Signature,
            (_, callee, arguments, _, signature) =>
                new IndirectCall(callee, arguments.ToArray(), signature)));

    private static readonly TryParse<Effect> Call =
        Alt(DirectCall.Cast<Call, Effect>(), IndirectCall.Cast<IndirectCall, Effect>());

    private static readonly TryParse<Store> Store = Lazy(() =>
        Seq(
            Keyword("store"),
            Type,
            Punct(","),
            Operand,
            Punct(","),
            Operand,
            (_, type, _, address, _, value) => new Store(type, address, value)));

    private static readonly TryParse<StoreElem> StoreElem = Lazy(() =>
        Seq(
            Keyword("elem::store"),
            Operand,
            Punct(","),
            Operand,
            Punct(","),
            Operand,
            (_, slice, _, index, _, value) => new StoreElem(slice, index, value)));

    private static readonly TryParse<Effect> Effect =
        Alt(Store.Cast<Store, Effect>(), StoreElem.Cast<StoreElem, Effect>(), Call);

    private static readonly TryParse<Rhs> OperandMove =
        Operand.Select(operand => (Rhs)new OperandRhs(operand));

    private static readonly TryParse<Rhs> UnaryOperation = Lazy(() =>
        Seq(
            Word.Satisfy(UnaryOperators.Contains),
            Operand,
            (operation, operand) => (Rhs)new UnaryOperation(operation, operand)));

    private static readonly TryParse<Rhs> BinaryOperation = Lazy(() =>
        Seq(
            Word.Satisfy(BinaryOperators.Contains),
            Operand,
            Punct(","),
            Operand,
            (operation, left, _, right) => (Rhs)new BinaryOperation(operation, left, right)));

    private static readonly TryParse<Rhs> Conversion = Lazy(() =>
        Seq(
            Word.Satisfy(ConversionOperators.Contains),
            Type,
            Punct(","),
            Operand,
            (operation, type, _, operand) => (Rhs)new Conversion(operation, type, operand)));

    private static readonly TryParse<Rhs> Load = Lazy(() =>
        Seq(
            Keyword("load"),
            Type,
            Punct(","),
            Operand,
            (_, type, _, address) => (Rhs)new Load(type, address)));

    private static readonly TryParse<Rhs> Field = Lazy(() =>
        Seq(
            Keyword("field"),
            Operand,
            Punct(","),
            Name,
            Punct(","),
            Name,
            (_, address, _, structName, _, fieldName) =>
                (Rhs)new Field(address, structName, fieldName)));

    private static readonly TryParse<Rhs> ElemAddr = Lazy(() =>
        Seq(
            Keyword("elemaddr"),
            Operand,
            Punct(","),
            Type,
            Punct(","),
            Operand,
            (_, address, _, type, _, index) => (Rhs)new ElemAddr(address, type, index)));

    private static readonly TryParse<Rhs> Addr =
        Seq(Keyword("addr"), Name, (_, variable) => (Rhs)new Addr(variable));

    private static readonly TryParse<Rhs> SliceMake = Lazy(() =>
        Seq(
            Keyword("slice::make"),
            Operand,
            Punct(","),
            Operand,
            (_, pointer, _, length) => (Rhs)new SliceMake(pointer, length)));

    private static readonly TryParse<Rhs> SliceOf = Lazy(() =>
        Seq(
            Keyword("slice::of"),
            Operand,
            Punct(","),
            ArrayType,
            (_, pointer, _, type) => (Rhs)new SliceOf(pointer, type)));

    private static readonly TryParse<Rhs> SlicePtr = Lazy(() =>
        Seq(
            Keyword("slice::ptr"),
            Operand,
            (_, slice) => (Rhs)new SlicePtr(slice)));

    private static readonly TryParse<Rhs> SliceLen = Lazy(() =>
        Seq(
            Keyword("slice::len"),
            Operand,
            (_, slice) => (Rhs)new SliceLen(slice)));

    private static readonly TryParse<Rhs> SliceSub = Lazy(() =>
        Seq(
            Keyword("slice::sub"),
            Operand,
            Punct(","),
            Operand,
            Punct(","),
            Operand,
            (_, slice, _, low, _, high) => (Rhs)new SliceSub(slice, low, high)));

    private static readonly TryParse<Rhs> ElemLoad = Lazy(() =>
        Seq(
            Keyword("elem::load"),
            Operand,
            Punct(","),
            Operand,
            (_, slice, _, index) => (Rhs)new ElemLoad(slice, index)));

    private static readonly TryParse<Rhs> Rhs = Lazy(() =>
        Alt(
            UnaryOperation,
            BinaryOperation,
            Conversion,
            Load,
            Field,
            ElemAddr,
            Addr,
            SliceMake,
            SliceOf,
            SlicePtr,
            SliceLen,
            SliceSub,
            ElemLoad,
            Call.Cast<Effect, Rhs>(),
            OperandMove));

    private static readonly TryParse<Instruction> Instruction = Lazy(() =>
        Alt(
            Seq(Name, Punct("="), Rhs, (identifier, _, rhs) => new Instruction(identifier, rhs)),
            Effect.Select(effect => new Instruction(null, effect))));

    private static readonly TryParse<(long CaseValue, string Label)> SwitchCase =
        Seq(Integer, Punct(":"), Name, (value, _, label) => (value, label));

    private static readonly TryParse<Terminator> Switch = Lazy(() =>
        Seq(
            Keyword("switch"),
            Operand,
            Punct(","),
            Name,
            Punct(","),
            InParenthesis(
                Punct("["),
                SwitchCase.Separated(Punct(",")).Maybe().Select(cases => cases ?? []),
                Punct("]")),
            (_, operand, _, defaultLabel, _, cases) =>
                (Terminator)new Switch(operand, defaultLabel, cases.ToArray())));

    private static readonly TryParse<Terminator> Terminator = Lazy(() =>
        Alt(
            Seq(Keyword("jmp"), Name, (_, label) => (Terminator)new Jmp(label)),
            Seq(
                Keyword("br"),
                Operand,
                Punct(","),
                Name,
                Punct(","),
                Name,
                (_, condition, _, trueLabel, _, falseLabel) =>
                    (Terminator)new Br(condition, trueLabel, falseLabel)),
            Switch,
            Seq(Keyword("ret"), Operand.Maybe(), (_, operand) => (Terminator)new Ret(operand)),
            Keyword("trap").Select(_ => (Terminator)new Trap())));

    private static readonly TryParse<Block> Block = Lazy(() =>
        Seq(
            Name,
            Punct(":"),
            NewLine,
            Seq(Instruction, NewLine, (instruction, _) => instruction).Many(),
            Seq(Terminator, NewLine, (terminator, _) => terminator),
            (label, _, _, instructions, terminator) =>
                new Block(label, instructions.ToArray(), terminator)));

    private static readonly TryParse<IReadOnlyList<VarDecl>> Local = Lazy(() =>
        Seq(
            Alt(Keyword("var").Select(_ => false), Keyword("slot").Select(_ => true)),
            TypedNames,
            NewLine,
            (isSlot, declarations, _) =>
                (IReadOnlyList<VarDecl>)declarations
                    .Select(declaration => declaration with { IsSlot = isSlot })
                    .ToArray()));

    private static readonly TryParse<IReadOnlyList<VarDecl>> Fields = Lazy(() =>
        Seq(
            OptionalNewLine,
            TypedNames.Maybe().Select(values => values ?? []),
            OptionalNewLine,
            (_, fields, _) => fields));

    private static readonly TryParse<Decl> StructDecl = Lazy(() =>
        Seq(
            Keyword("struct"),
            Name,
            InParenthesis(Punct("{"), Fields, Punct("}")),
            (_, name, fields) => (Decl)new StructDecl(name, fields.ToArray())));

    private static readonly TryParse<Decl> UnionDecl = Lazy(() =>
        Seq(
            Keyword("union"),
            Name,
            InParenthesis(Punct("{"), Fields, Punct("}")),
            (_, name, fields) => (Decl)new UnionDecl(name, fields.ToArray())));

    private static readonly TryParse<Decl> FuncDecl = Lazy(() =>
        Seq(
            Seq(
                Keyword("func"),
                Name,
                InParenthesis(
                    Punct("("),
                    TypedNames.Maybe().Select(values => values ?? []),
                    Punct(")")),
                Seq(Punct("->"), Type, (_, returnType) => returnType).Maybe(),
                Punct("{"),
                NewLine,
                (_, name, parameters, returnType, _, _) =>
                    (Name: name, Parameters: parameters, ReturnType: returnType)),
            Local.Many(),
            Block.AtLeastOne(),
            Punct("}"),
            (header, localLines, blocks, _) =>
                (Decl)new FuncDecl(
                    header.Name,
                    header.Parameters.ToArray(),
                    header.ReturnType,
                    localLines.SelectMany(locals => locals).ToArray(),
                    blocks.ToArray())));

    private static readonly TryParse<Decl> Decl =
        Alt(StructDecl, UnionDecl, FuncDecl);

    private static readonly TryParse<Module> ModuleRule = Lazy(() =>
        Seq(
            OptionalNewLine,
            Seq(Decl, Alt(NewLine, EndOfInput), (declaration, _) => declaration).Many(),
            (_, declarations) => declarations).Select(values => new Module(values.ToArray() ?? [])));

    public static bool Module(
        ReadOnlySpan<Token> input,
        [MaybeNullWhen(false)] out Module result,
        out ReadOnlySpan<Token> remaining)
    {
        if (ModuleRule(input, out var parsed, out remaining))
        {
            result = parsed.Value;
            return true;
        }

        result = default;
        return false;
    }

    public static Module Parse(ReadOnlySpan<Token> tokens)
    {
        if (!Module(tokens, out var result, out var remaining))
            throw new Exception("Failed to parse module");
        return result;
    }
}
