namespace fuge.Tests.Verification;

using fuge.AST;
using fuge.Parsing;
using fuge.Verification;

public sealed class VerifierRuleTests
{
    public static TheoryData<string, string> RuleFailures => new()
    {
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
            func typing() {
              var byte: i8, word: i32
            entry:
              byte = word
              ret
            }
            """,
            DiagnosticCodes.AssignmentTypeMismatch
        },
        {
            """
            func conversion(value: i64) {
              var result: i8
            entry:
              result = ext.s i8, value
              ret
            }
            """,
            DiagnosticCodes.InvalidConversion
        },
        {
            """
            func assignment() -> i32 {
              var value: i32
            entry:
              ret value
            }
            """,
            DiagnosticCodes.UnassignedRead
        },
        {
            """
            func returns() -> i32 {
            entry:
              ret
            }
            """,
            DiagnosticCodes.ReturnValueRequired
        },
        {
            """
            func callee(value: i32) -> i32 {
            entry:
              ret value
            }
            func caller(value: i64) -> i32 {
              var result: i32
            entry:
              result = call callee(value)
              ret result
            }
            """,
            DiagnosticCodes.InvalidCall
        },
        {
            """
            func address() {
              var local: i32
              var address: ptr
            entry:
              address = addr local
              ret
            }
            """,
            DiagnosticCodes.NonSlotAddress
        },
        {
            """
            func switches(value: i8) {
            entry:
              switch value, entry, [1: entry, 1: entry]
            }
            """,
            DiagnosticCodes.DuplicateSwitchCase
        },
        {
            """
            func constants() {
              var value: i8
            entry:
              value = 256
              ret
            }
            """,
            DiagnosticCodes.ConstantOutOfRange
        },
    };

    [Theory]
    [MemberData(nameof(RuleFailures))]
    public void ReportsEachDocumentedVerifierRule(string source, string code)
    {
        var compilation = new Compilation(new Source("rule.fuge", source));

        var failure = Assert.IsType<Failure<Diagnostics>>(compilation.Bound.Value);
        var c = Assert.IsType<Failure<Diagnostics>>(compilation.C.Value);

        Assert.Contains(failure.Value.Items, diagnostic => diagnostic.Code == code);
        Assert.Equal(failure.Value.Items, c.Value.Items);
    }

    [Fact]
    public void RejectsFunctionsWithoutBlocks()
    {
        var function = new FuncDecl("empty", [], null, [], []);
        var module = new Module([function]);

        var failure = Assert.IsType<Failure<Diagnostics>>(Verifier.Verify(module).Value);

        Assert.Contains(
            failure.Value.Items,
            diagnostic => diagnostic.Code == DiagnosticCodes.MissingSuccessor);
    }

    [Fact]
    public void AcceptsValidAllTerminatorShapes()
    {
        var source = """
            func flow(condition: i1, value: i32) -> i32 {
            entry:
              switch condition, done, [0: branch, 1: done]
            branch:
              br condition, jump, done
            jump:
              jmp done
            done:
              ret value
            }
            """;
        var compilation = new Compilation(new Source("flow.fuge", source));

        var success = Assert.IsType<Success<VerifiedModule>>(compilation.Bound.Value);

        Assert.All(
            success.Value.ControlFlow.Functions.Values,
            function => Assert.All(function.Graph.Blocks, block => Assert.NotNull(block)));
    }
}
