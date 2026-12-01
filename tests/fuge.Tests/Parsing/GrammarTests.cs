namespace fuge.Tests.Parsing;

using fuge.AST;
using fuge.Parsing;

public sealed class GrammarTests
{
    [Fact]
    public void ModuleParsesAllGrammarProductions()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "TestData", "all-productions.fuge");
        var lexing = Lexer.Lex(new Source(path, File.ReadAllText(path)));
        var result = Assert.IsType<Success<LexerResult>>(lexing.Value).Value;
        var tokens = result.Tokens;

        var parsed = Grammar.Module(tokens, out var module, out var remaining);

        Assert.True(parsed);
        Assert.NotNull(module);
        Assert.Empty(remaining.ToArray());
        var nodes = DescendantsAndSelf(module).ToArray();
        Assert.All(nodes, node =>
        {
            Assert.False(string.IsNullOrWhiteSpace(node.NodeLabel));
            Assert.True(node.Span.Length > 0, $"{node.NodeLabel} has no source span.");
            Assert.All(node.Children, child => Assert.NotNull(child));
        });
        Assert.All(nodes, node => AssertSpanContainsChildren(node));
        Assert.Contains(nodes, node => node is Signature);
        Assert.Collection(
            module.Declarations,
            declaration =>
            {
                var union = Assert.IsType<UnionDecl>(declaration);
                Assert.Equal("Bits", union.Name);
                Assert.Collection(
                    union.Fields,
                    field => Assert.IsType<ArrayTypeRef>(field.Type),
                    field => Assert.IsType<SliceTypeRef>(field.Type));
            },
            declaration =>
            {
                var function = Assert.IsType<FuncDecl>(declaration);
                Assert.Equal("all", function.Name);
                Assert.Equal(2, function.Params.Length);
                Assert.IsType<PrimitiveTypeRef>(function.ReturnType);
                Assert.Equal(6, function.Locals.Length);
                Assert.True(function.Locals[^1].IsSlot);
                Assert.Collection(
                    function.Blocks,
                    block =>
                    {
                        Assert.Equal("entry", block.Label);
                        Assert.Equal(21, block.Instructions.Length);
                        Assert.Collection(
                            block.Instructions[0..18],
                            instruction => Assert.IsType<OperandRhs>(instruction.Rhs),
                            instruction => Assert.IsType<OperandRhs>(instruction.Rhs),
                            instruction => Assert.IsType<OperandRhs>(instruction.Rhs),
                            instruction => Assert.IsType<UnaryOperation>(instruction.Rhs),
                            instruction => Assert.IsType<BinaryOperation>(instruction.Rhs),
                            instruction => Assert.IsType<Conversion>(instruction.Rhs),
                            instruction => Assert.IsType<Load>(instruction.Rhs),
                            instruction => Assert.IsType<Field>(instruction.Rhs),
                            instruction => Assert.IsType<ElemAddr>(instruction.Rhs),
                            instruction => Assert.IsType<Addr>(instruction.Rhs),
                            instruction => Assert.IsType<SliceMake>(instruction.Rhs),
                            instruction => Assert.IsType<SliceOf>(instruction.Rhs),
                            instruction => Assert.IsType<SlicePtr>(instruction.Rhs),
                            instruction => Assert.IsType<SliceLen>(instruction.Rhs),
                            instruction => Assert.IsType<SliceSub>(instruction.Rhs),
                            instruction => Assert.IsType<ElemLoad>(instruction.Rhs),
                            instruction => Assert.IsType<Call>(instruction.Rhs),
                            instruction => Assert.IsType<IndirectCall>(instruction.Rhs));
                        Assert.Collection(
                            block.Instructions[18..],
                            instruction =>
                            {
                                Assert.Null(instruction.Identifier);
                                Assert.IsType<Store>(instruction.Rhs);
                            },
                            instruction =>
                            {
                                Assert.Null(instruction.Identifier);
                                Assert.IsType<StoreElem>(instruction.Rhs);
                            },
                            instruction =>
                            {
                                Assert.Null(instruction.Identifier);
                                Assert.IsType<Call>(instruction.Rhs);
                            });
                        var switchTerminator = Assert.IsType<Switch>(block.Final);
                        Assert.Collection(
                            switchTerminator.Cases,
                            switchCase => Assert.Equal((0L, "zero"), switchCase),
                            switchCase => Assert.Equal((2L, "two"), switchCase));
                    },
                    block => Assert.IsType<Ret>(block.Final),
                    block => Assert.IsType<Br>(block.Final),
                    block => Assert.IsType<Trap>(block.Final));
            },
            declaration =>
            {
                var function = Assert.IsType<FuncDecl>(declaration);
                Assert.Equal("helper", function.Name);
                Assert.Empty(function.Locals);
                Assert.Single(function.Blocks);
            });
    }

    private static IEnumerable<Node> DescendantsAndSelf(Node node)
    {
        yield return node;
        foreach (var child in node.Children)
        {
            foreach (var descendant in DescendantsAndSelf(child))
            {
                yield return descendant;
            }
        }
    }

    private static void AssertSpanContainsChildren(Node node)
    {
        foreach (var child in node.Children)
        {
            Assert.True(
                child.Span.Start >= node.Span.Start && child.Span.End <= node.Span.End,
                $"{node.NodeLabel} does not contain {child.NodeLabel}.");
        }
    }
}
