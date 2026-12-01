namespace fuge.Tests;

using fuge.AST;
using fuge.Parsing;
using fuge.Verification;

public sealed class ResolutionPassTests
{
    [Fact]
    public void ResolvesAllReferenceKinds()
    {
        var source = """
            struct Point { x: i32 }

            func helper(value: i32) -> i32 {
            entry:
              ret value
            }

            func use(p: ptr, point: Point, value: i32) -> i32 {
              slot pointAddress: ptr
            entry:
              pointAddress = field p, Point, x
              value = call helper(value)
              br value, done, next
            next:
              jmp done
            done:
              ret value
            }
            """;
        var compilation = new Compilation(new Source("resolve.fuge", source));

        var success = Assert.IsType<Success<ResolvedModule>>(compilation.Resolution.Value);
        var resolved = success.Value;
        var use = resolved.Canonical.Ast.Declarations
            .OfType<FuncDecl>()
            .Single(function => function.Name == "use");
        var entry = use.Blocks[0];
        var field = Assert.IsType<Field>(entry.Instructions[0].Rhs);
        var call = Assert.IsType<Call>(entry.Instructions[1].Rhs);
        var branch = Assert.IsType<Br>(entry.Final);
        var operand = Assert.IsType<Var>(branch.Operand);
        var next = Assert.IsType<Jmp>(use.Blocks[1].Final);

        Assert.Equal("Point", resolved.ResolveAggregate(field).Name);
        Assert.Equal("x", resolved.ResolveField(field).Name);
        Assert.Equal("helper", resolved.ResolveFunction(call).Name);
        Assert.Equal("pointAddress", resolved.ResolveAssignment(entry.Instructions[0]).Name);
        Assert.Equal("value", resolved.ResolveVariable(operand).Name);
        Assert.Equal("done", resolved.ResolveLabel(branch, 0).Name);
        Assert.Equal("next", resolved.ResolveLabel(branch, 1).Name);
        Assert.Equal("done", resolved.ResolveLabel(next).Name);
        var pointType = Assert.Single(
            Descendants(resolved.Canonical.Ast).OfType<NamedTypeRef>(),
            type => type.Name == "Point");
        Assert.Equal("Point", resolved.ResolveAggregate(pointType).Name);
    }

    public static TheoryData<string, string> InvalidSources => new()
    {
        {
            """
            func duplicate() {
            entry:
              ret
            }
            func duplicate() {
            entry:
              ret
            }
            """,
            "FUGE-RESOLVE-002"
        },
        {
            """
            struct Bad { value: i8, value: i16 }
            """,
            "FUGE-RESOLVE-004"
        },
        {
            """
            func duplicate(value: i8) {
              var value: i8
            entry:
              ret
            }
            """,
            "FUGE-RESOLVE-005"
        },
        {
            """
            func labels() {
            entry:
              ret
            entry:
              ret
            }
            """,
            "FUGE-RESOLVE-006"
        },
        {
            """
            func assignment() {
            entry:
              missing = 0
              ret
            }
            """,
            "FUGE-RESOLVE-007"
        },
        {
            """
            func operand() {
              var value: i8
            entry:
              value = missing
              ret
            }
            """,
            "FUGE-RESOLVE-008"
        },
        {
            """
            func address() {
            entry:
              value = addr missing
              ret
            }
            """,
            "FUGE-RESOLVE-009"
        },
        {
            """
            func call() {
            entry:
              call missing()
              ret
            }
            """,
            "FUGE-RESOLVE-010"
        },
        {
            """
            func field(p: ptr) {
            entry:
              p = field p, Missing, x
              ret
            }
            """,
            "FUGE-RESOLVE-011"
        },
        {
            """
            struct Point { x: i32 }
            func field(p: ptr) {
            entry:
              p = field p, Point, missing
              ret
            }
            """,
            "FUGE-RESOLVE-012"
        },
        {
            """
            func label() {
            entry:
              jmp missing
            }
            """,
            "FUGE-RESOLVE-013"
        },
    };

    [Theory]
    [MemberData(nameof(InvalidSources))]
    public void ReportsUnresolvedAndDuplicateNames(string source, string expectedCode)
    {
        var compilation = new Compilation(new Source("invalid.fuge", source));

        var failure = Assert.IsType<Failure<Diagnostics>>(compilation.Resolution.Value);

        Assert.Contains(failure.Value.Items, diagnostic => diagnostic.Code == expectedCode);
    }

    private static IEnumerable<Node> Descendants(Node node)
    {
        foreach (var child in node.Children)
        {
            yield return child;
            foreach (var descendant in Descendants(child))
            {
                yield return descendant;
            }
        }
    }
}
