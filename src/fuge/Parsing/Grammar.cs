namespace fuge.Parsing;

using System.Diagnostics.CodeAnalysis;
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

    private static readonly TryParse<Decl> ParseDecl = TryDecl;
    private static readonly TryParse<Decl> ParseStructDecl = TryStructDecl;
    private static readonly TryParse<Decl> ParseUnionDecl = TryUnionDecl;
    private static readonly TryParse<VarDecl> ParseTypedName = TryTypedName;
    private static readonly TryParse<IReadOnlyList<VarDecl>> ParseTypedNames = TryTypedNames;
    private static readonly TryParse<TypeRef> ParseType = TryType;
    private static readonly TryParse<ArrayTypeRef> ParseArrayType = TryArrayType;
    private static readonly TryParse<Decl> ParseFuncDecl = TryFuncDecl;
    private static readonly TryParse<IReadOnlyList<VarDecl>> ParseLocal = TryLocal;
    private static readonly TryParse<Block> ParseBlock = TryBlock;
    private static readonly TryParse<Instruction> ParseInstruction = TryInstruction;
    private static readonly TryParse<Rhs> ParseRhs = TryRhs;
    private static readonly TryParse<Effect> ParseEffect = TryEffect;
    private static readonly TryParse<Effect> ParseCall = TryCall;
    private static readonly TryParse<Call> ParseDirectCall = TryDirectCall;
    private static readonly TryParse<IndirectCall> ParseIndirectCall = TryIndirectCall;
    private static readonly TryParse<Signature> ParseSignature = TrySignature;
    private static readonly TryParse<IReadOnlyList<TypeRef>> ParseTypes = TryTypes;
    private static readonly TryParse<Operand> ParseOperand = TryOperand;
    private static readonly TryParse<IReadOnlyList<Operand>> ParseOperands = TryOperands;
    private static readonly TryParse<Rhs> ParseMove = TryMove;
    private static readonly TryParse<Rhs> ParseUnary = TryUnary;
    private static readonly TryParse<Rhs> ParseBinary = TryBinary;
    private static readonly TryParse<Rhs> ParseConversion = TryConversion;
    private static readonly TryParse<Rhs> ParseLoad = TryLoad;
    private static readonly TryParse<Store> ParseStore = TryStore;
    private static readonly TryParse<StoreElem> ParseStoreElem = TryStoreElem;
    private static readonly TryParse<Rhs> ParseField = TryField;
    private static readonly TryParse<Rhs> ParseElemAddr = TryElemAddr;
    private static readonly TryParse<Rhs> ParseAddr = TryAddr;
    private static readonly TryParse<Rhs> ParseSliceMake = TrySliceMake;
    private static readonly TryParse<Rhs> ParseSliceOf = TrySliceOf;
    private static readonly TryParse<Rhs> ParseSlicePtr = TrySlicePtr;
    private static readonly TryParse<Rhs> ParseSliceLen = TrySliceLen;
    private static readonly TryParse<Rhs> ParseSliceSub = TrySliceSub;
    private static readonly TryParse<Rhs> ParseElemLoad = TryElemLoad;
    private static readonly TryParse<Terminator> ParseTerminator = TryTerminator;
    private static readonly TryParse<Switch> ParseSwitch = TrySwitch;

    public static bool Module(
        ReadOnlySpan<Token> input,
        [MaybeNullWhen(false)] out IReadOnlyList<Decl> result,
        out ReadOnlySpan<Token> remaining)
        => Seq(
            OptionalNewLine,
            Seq(ParseDecl, Alt(NewLine, EndOfInput), (decl, _) => decl).Many(),
            (_, declarations) => declarations)(
            input, out result, out remaining);

    private static bool TryDecl(
        ReadOnlySpan<Token> input,
        [MaybeNullWhen(false)] out Decl result,
        out ReadOnlySpan<Token> remaining)
        => Alt(ParseStructDecl, ParseUnionDecl, ParseFuncDecl)(input, out result, out remaining);

    private static bool TryStructDecl(
        ReadOnlySpan<Token> input,
        [MaybeNullWhen(false)] out Decl result,
        out ReadOnlySpan<Token> remaining)
        => ParseAggregateDecl("struct", (name, fields) => new StructDecl(name, fields))(
            input, out result, out remaining);

    private static bool TryUnionDecl(
        ReadOnlySpan<Token> input,
        [MaybeNullWhen(false)] out Decl result,
        out ReadOnlySpan<Token> remaining)
        => ParseAggregateDecl("union", (name, fields) => new UnionDecl(name, fields))(
            input, out result, out remaining);

    private static TryParse<Decl> ParseAggregateDecl(
        string keyword,
        Func<string, VarDecl[], Decl> selector)
    {
        var fields = Seq(
            OptionalNewLine,
            ParseTypedNames.Maybe().Select(values => values ?? []),
            OptionalNewLine,
            (_, values, _) => values);
        var body = InParenthesis(Punct("{"), fields, Punct("}"));

        return Seq(
            Keyword(keyword),
            Name,
            body,
            (_, name, declarations) => selector(name, [.. declarations]));
    }

    private static bool TryTypedName(
        ReadOnlySpan<Token> input,
        [MaybeNullWhen(false)] out VarDecl result,
        out ReadOnlySpan<Token> remaining)
        => Seq(Name, Punct(":"), ParseType, (name, _, type) => new VarDecl(name, type))(
            input, out result, out remaining);

    private static bool TryTypedNames(
        ReadOnlySpan<Token> input,
        [MaybeNullWhen(false)] out IReadOnlyList<VarDecl> result,
        out ReadOnlySpan<Token> remaining)
    {
        var separator = Seq(Punct(","), OptionalNewLine, (_, _) => new Unit());
        return ParseTypedName.Separated(separator)(input, out result, out remaining);
    }

    private static bool TryType(
        ReadOnlySpan<Token> input,
        [MaybeNullWhen(false)] out TypeRef result,
        out ReadOnlySpan<Token> remaining)
    {
        if (Name(input, out var typeName, out var afterName)
            && PrimitiveTypes.TryGetValue(typeName, out var primitive))
        {
            result = primitive;
            remaining = afterName;
            return true;
        }

        if (typeName == "slice"
            && ParseType(afterName, out var elementType, out remaining))
        {
            result = new SliceTypeRef(elementType);
            return true;
        }

        if (ParseArrayType(input, out var arrayType, out remaining))
        {
            result = arrayType;
            return true;
        }

        if (typeName is not null)
        {
            result = new NamedTypeRef(typeName);
            remaining = afterName;
            return true;
        }

        result = null!;
        remaining = input;
        return false;
    }

    private static bool TryArrayType(
        ReadOnlySpan<Token> input,
        [MaybeNullWhen(false)] out ArrayTypeRef result,
        out ReadOnlySpan<Token> remaining)
    {
        var parser = Seq(
            Punct("["),
            Integer,
            Keyword("x"),
            ParseType,
            Punct("]"),
            (_, length, _, elementType, _) =>
                length is >= int.MinValue and <= int.MaxValue
                    ? new ArrayTypeRef((int)length, elementType)
                    : null);

        if (parser(input, out var arrayType, out remaining) && arrayType is not null)
        {
            result = arrayType;
            return true;
        }

        result = null!;
        remaining = input;
        return false;
    }

    private static bool TryFuncDecl(
        ReadOnlySpan<Token> input,
        [MaybeNullWhen(false)] out Decl result,
        out ReadOnlySpan<Token> remaining)
    {
        var parameters = InParenthesis(
            Punct("("),
            ParseTypedNames.Maybe().Select(values => values ?? []),
            Punct(")"));
        var returnType = Seq(Punct("->"), ParseType, (_, type) => type).Maybe();
        var header = Seq(
            Keyword("func"),
            Name,
            parameters,
            returnType,
            Punct("{"),
            NewLine,
            (_, name, values, type, _, _) => (name, values, type));

        if (!header(input, out var declaration, out remaining))
        {
            result = null!;
            remaining = input;
            return false;
        }

        var locals = new List<VarDecl>();
        while (ParseLocal(remaining, out var lineLocals, out var afterLocal))
        {
            locals.AddRange(lineLocals);
            remaining = afterLocal;
        }

        var blocks = ((TryParse<Block>)ParseBlock).AtLeastOne()(remaining, out var parsedBlocks, out var afterBlocks);
        if (!blocks || !Punct("}")(afterBlocks, out _, out remaining))
        {
            result = null!;
            remaining = input;
            return false;
        }

        result = new FuncDecl(
            declaration.name,
            [.. declaration.values],
            declaration.type,
            [.. locals],
            [.. parsedBlocks!]);
        return true;
    }

    private static bool TryLocal(
        ReadOnlySpan<Token> input,
        [MaybeNullWhen(false)] out IReadOnlyList<VarDecl> result,
        out ReadOnlySpan<Token> remaining)
        => Seq(
            Alt(Keyword("var").Select(_ => false), Keyword("slot").Select(_ => true)),
            ParseTypedNames,
            NewLine,
            (isSlot, declarations, _) =>
                (IReadOnlyList<VarDecl>)[.. declarations.Select(declaration => declaration with { IsSlot = isSlot })])(
            input, out result, out remaining);

    private static bool TryBlock(
        ReadOnlySpan<Token> input,
        [MaybeNullWhen(false)] out Block result,
        out ReadOnlySpan<Token> remaining)
        => Seq(
            Name,
            Punct(":"),
            NewLine,
            Seq(ParseInstruction, NewLine, (instruction, _) => instruction).Many(),
            Seq(ParseTerminator, NewLine, (terminator, _) => terminator),
            (label, _, _, instructions, terminator) =>
                new Block(label, [.. instructions], terminator))(
            input, out result, out remaining);

    private static bool TryInstruction(
        ReadOnlySpan<Token> input,
        [MaybeNullWhen(false)] out Instruction result,
        out ReadOnlySpan<Token> remaining)
        => Alt(
            Seq(Name, Punct("="), ParseRhs, (identifier, _, rhs) => new Instruction(identifier, rhs)),
            ParseEffect.Select(effect => new Instruction(null, effect)))(
            input, out result, out remaining);

    private static bool TryRhs(
        ReadOnlySpan<Token> input,
        [MaybeNullWhen(false)] out Rhs result,
        out ReadOnlySpan<Token> remaining)
        => Alt(
            ParseUnary,
            ParseBinary,
            ParseConversion,
            ParseLoad,
            ParseField,
            ParseElemAddr,
            ParseAddr,
            ParseSliceMake,
            ParseSliceOf,
            ParseSlicePtr,
            ParseSliceLen,
            ParseSliceSub,
            ParseElemLoad,
            ParseCall.Cast<Effect, Rhs>(),
            ParseMove)(
            input, out result, out remaining);

    private static bool TryEffect(
        ReadOnlySpan<Token> input,
        [MaybeNullWhen(false)] out Effect result,
        out ReadOnlySpan<Token> remaining)
        => Alt<Effect>(
            ParseStore.Cast<Store, Effect>(),
            ParseStoreElem.Cast<StoreElem, Effect>(),
            ParseCall)(
            input, out result, out remaining);

    private static bool TryCall(
        ReadOnlySpan<Token> input,
        [MaybeNullWhen(false)] out Effect result,
        out ReadOnlySpan<Token> remaining)
        => Alt<Effect>(
            ParseDirectCall.Cast<Call, Effect>(),
            ParseIndirectCall.Cast<IndirectCall, Effect>())(
            input, out result, out remaining);

    private static bool TryDirectCall(
        ReadOnlySpan<Token> input,
        [MaybeNullWhen(false)] out Call result,
        out ReadOnlySpan<Token> remaining)
        => Seq(
            Keyword("call"),
            Name,
            InParenthesis(
                Punct("("),
                ParseOperands.Maybe().Select(values => values ?? []),
                Punct(")")),
            (_, callee, arguments) => new Call(callee, [.. arguments]))(
            input, out result, out remaining);

    private static bool TryIndirectCall(
        ReadOnlySpan<Token> input,
        [MaybeNullWhen(false)] out IndirectCall result,
        out ReadOnlySpan<Token> remaining)
        => Seq(
            Keyword("call::ind"),
            ParseOperand,
            InParenthesis(
                Punct("("),
                ParseOperands.Maybe().Select(values => values ?? []),
                Punct(")")),
            Punct(":"),
            ParseSignature,
            (_, callee, arguments, _, signature) =>
                new IndirectCall(callee, [.. arguments], signature))(
            input, out result, out remaining);

    private static bool TrySignature(
        ReadOnlySpan<Token> input,
        [MaybeNullWhen(false)] out Signature result,
        out ReadOnlySpan<Token> remaining)
    {
        var parameters = InParenthesis(
            Punct("("),
            ParseTypes.Maybe().Select(values => values ?? []),
            Punct(")"));
        var returnType = Seq(Punct("->"), ParseType, (_, type) => type).Maybe();

        return Seq(
            parameters,
            returnType,
            (types, type) => new Signature([.. types], type))(
            input, out result, out remaining);
    }

    private static bool TryTypes(
        ReadOnlySpan<Token> input,
        [MaybeNullWhen(false)] out IReadOnlyList<TypeRef> result,
        out ReadOnlySpan<Token> remaining)
        => ParseType.Separated(Punct(","))(input, out result, out remaining);

    private static bool TryOperand(
        ReadOnlySpan<Token> input,
        [MaybeNullWhen(false)] out Operand result,
        out ReadOnlySpan<Token> remaining)
        => Alt(
            Name.Select(name => (Operand)new Var(name)),
            Integer.Select(value => (Operand)new Int(value)),
            FloatingPoint.Select(value => (Operand)new Float(value)))(
            input, out result, out remaining);

    private static bool TryOperands(
        ReadOnlySpan<Token> input,
        [MaybeNullWhen(false)] out IReadOnlyList<Operand> result,
        out ReadOnlySpan<Token> remaining)
        => ParseOperand.Separated(Punct(","))(input, out result, out remaining);

    private static bool TryMove(ReadOnlySpan<Token> input, [MaybeNullWhen(false)] out Rhs result, out ReadOnlySpan<Token> remaining)
        => ParseOperand.Select(operand => (Rhs)new OperandRhs(operand))(input, out result, out remaining);

    private static bool TryUnary(ReadOnlySpan<Token> input, [MaybeNullWhen(false)] out Rhs result, out ReadOnlySpan<Token> remaining)
        => Seq(
            Word.Satisfy(UnaryOperators.Contains),
            ParseOperand,
            (operation, operand) => (Rhs)new UnaryOperation(operation, operand))(
            input, out result, out remaining);

    private static bool TryBinary(ReadOnlySpan<Token> input, [MaybeNullWhen(false)] out Rhs result, out ReadOnlySpan<Token> remaining)
        => Seq(
            Word.Satisfy(BinaryOperators.Contains),
            ParseOperand,
            Punct(","),
            ParseOperand,
            (operation, left, _, right) => (Rhs)new BinaryOperation(operation, left, right))(
            input, out result, out remaining);

    private static bool TryConversion(ReadOnlySpan<Token> input, [MaybeNullWhen(false)] out Rhs result, out ReadOnlySpan<Token> remaining)
        => Seq(
            Word.Satisfy(ConversionOperators.Contains),
            ParseType,
            Punct(","),
            ParseOperand,
            (operation, type, _, operand) => (Rhs)new Conversion(operation, type, operand))(
            input, out result, out remaining);

    private static bool TryLoad(ReadOnlySpan<Token> input, [MaybeNullWhen(false)] out Rhs result, out ReadOnlySpan<Token> remaining)
        => Seq(
            Keyword("load"), ParseType, Punct(","), ParseOperand,
            (_, type, _, address) => (Rhs)new Load(type, address))(
            input, out result, out remaining);

    private static bool TryStore(ReadOnlySpan<Token> input, [MaybeNullWhen(false)] out Store result, out ReadOnlySpan<Token> remaining)
        => Seq(
            Keyword("store"), ParseType, Punct(","), ParseOperand, Punct(","), ParseOperand,
            (_, type, _, address, _, value) => new Store(type, address, value))(
            input, out result, out remaining);

    private static bool TryStoreElem(
        ReadOnlySpan<Token> input,
        [MaybeNullWhen(false)] out StoreElem result,
        out ReadOnlySpan<Token> remaining)
        => Seq(
            Keyword("elem::store"), ParseOperand, Punct(","), ParseOperand, Punct(","), ParseOperand,
            (_, slice, _, index, _, value) => new StoreElem(slice, index, value))(
            input, out result, out remaining);

    private static bool TryField(ReadOnlySpan<Token> input, [MaybeNullWhen(false)] out Rhs result, out ReadOnlySpan<Token> remaining)
        => Seq(
            Keyword("field"), ParseOperand, Punct(","), Name, Punct(","), Name,
            (_, address, _, structName, _, fieldName) => (Rhs)new Field(address, structName, fieldName))(
            input, out result, out remaining);

    private static bool TryElemAddr(ReadOnlySpan<Token> input, [MaybeNullWhen(false)] out Rhs result, out ReadOnlySpan<Token> remaining)
        => Seq(
            Keyword("elemaddr"), ParseOperand, Punct(","), ParseType, Punct(","), ParseOperand,
            (_, address, _, type, _, index) => (Rhs)new ElemAddr(address, type, index))(
            input, out result, out remaining);

    private static bool TryAddr(ReadOnlySpan<Token> input, [MaybeNullWhen(false)] out Rhs result, out ReadOnlySpan<Token> remaining)
        => Seq(Keyword("addr"), Name, (_, variable) => (Rhs)new Addr(variable))(
            input, out result, out remaining);

    private static bool TrySliceMake(ReadOnlySpan<Token> input, [MaybeNullWhen(false)] out Rhs result, out ReadOnlySpan<Token> remaining)
        => Seq(
            Keyword("slice::make"), ParseOperand, Punct(","), ParseOperand,
            (_, pointer, _, length) => (Rhs)new SliceMake(pointer, length))(
            input, out result, out remaining);

    private static bool TrySliceOf(ReadOnlySpan<Token> input, [MaybeNullWhen(false)] out Rhs result, out ReadOnlySpan<Token> remaining)
        => Seq(
            Keyword("slice::of"), ParseOperand, Punct(","), ParseArrayType,
            (_, pointer, _, type) => (Rhs)new SliceOf(pointer, type))(
            input, out result, out remaining);

    private static bool TrySlicePtr(ReadOnlySpan<Token> input, [MaybeNullWhen(false)] out Rhs result, out ReadOnlySpan<Token> remaining)
        => Seq(Keyword("slice::ptr"), ParseOperand, (_, slice) => (Rhs)new SlicePtr(slice))(
            input, out result, out remaining);

    private static bool TrySliceLen(ReadOnlySpan<Token> input, [MaybeNullWhen(false)] out Rhs result, out ReadOnlySpan<Token> remaining)
        => Seq(Keyword("slice::len"), ParseOperand, (_, slice) => (Rhs)new SliceLen(slice))(
            input, out result, out remaining);

    private static bool TrySliceSub(ReadOnlySpan<Token> input, [MaybeNullWhen(false)] out Rhs result, out ReadOnlySpan<Token> remaining)
        => Seq(
            Keyword("slice::sub"), ParseOperand, Punct(","), ParseOperand, Punct(","), ParseOperand,
            (_, slice, _, low, _, high) => (Rhs)new SliceSub(slice, low, high))(
            input, out result, out remaining);

    private static bool TryElemLoad(ReadOnlySpan<Token> input, [MaybeNullWhen(false)] out Rhs result, out ReadOnlySpan<Token> remaining)
        => Seq(
            Keyword("elem::load"), ParseOperand, Punct(","), ParseOperand,
            (_, slice, _, index) => (Rhs)new ElemLoad(slice, index))(
            input, out result, out remaining);

    private static bool TryTerminator(
        ReadOnlySpan<Token> input,
        [MaybeNullWhen(false)] out Terminator result,
        out ReadOnlySpan<Token> remaining)
        => Alt(
            Seq(Keyword("jmp"), Name, (_, label) => (Terminator)new Jmp(label)),
            Seq(
                Keyword("br"), ParseOperand, Punct(","), Name, Punct(","), Name,
                (_, condition, _, trueLabel, _, falseLabel) =>
                    (Terminator)new Br(condition, trueLabel, falseLabel)),
            ParseSwitch.Cast<Switch, Terminator>(),
            Seq(Keyword("ret"), ParseOperand.Maybe(), (_, operand) => (Terminator)new Ret(operand)),
            Keyword("trap").Select(_ => (Terminator)new Trap()))(
            input, out result, out remaining);

    private static bool TrySwitch(
        ReadOnlySpan<Token> input,
        [MaybeNullWhen(false)] out Switch result,
        out ReadOnlySpan<Token> remaining)
    {
        var switchCase = Seq(Integer, Punct(":"), Name, (value, _, label) => (value, label));
        var cases = InParenthesis(
            Punct("["),
            switchCase.Separated(Punct(",")).Maybe().Select(values => values ?? []),
            Punct("]"));

        return Seq(
            Keyword("switch"),
            ParseOperand,
            Punct(","),
            Name,
            Punct(","),
            cases,
            (_, operand, _, defaultLabel, _, values) =>
                new Switch(operand, defaultLabel, [.. values]))(
            input, out result, out remaining);
    }
}
