namespace fuge.Tests.Verification;

using fuge.Parsing;
using fuge.Verification;

public sealed class ControlFlowPassTests
{
    [Fact]
    public void BuildsSuccessorsAndPredecessors()
    {
        var analysis = Analyze("""
            func branch(condition: i1) -> i32 {
            entry:
              br condition, left, right
            left:
              jmp join
            right:
              jmp join
            join:
              ret 0
            }
            """);
        var function = Assert.Single(analysis.Functions.Values);

        Assert.Equal(["left", "right"], function.Graph.Entry.Successors.Select(block => block.Block.Label));
        Assert.Equal(["entry"], function.Graph.Blocks[1].Predecessors.Select(block => block.Block.Label));
        Assert.Equal(["left", "right"], function.Graph.Blocks[3].Predecessors.Select(block => block.Block.Label));
        Assert.All(function.Graph.Blocks, block => Assert.True(block.IsReachable));
    }

    [Fact]
    public void ParametersAreDefinitelyAssigned()
    {
        var analysis = Analyze("""
            func identity(value: i32) -> i32 {
            entry:
              ret value
            }
            """);

        var function = Assert.Single(analysis.Functions.Values);
        var assignment = Assert.Single(function.Assignments.Values);
        Assert.Contains(
            assignment.Inputs,
            symbol => symbol.Name == "value" && symbol.IsParameter);
    }

    [Fact]
    public void IntersectsBranchOutputsAtJoins()
    {
        var source = """
            func partial(condition: i1) -> i32 {
              var value: i32
            entry:
              br condition, assigned, skipped
            assigned:
              value = 1
              jmp join
            skipped:
              jmp join
            join:
              ret value
            }
            """;
        var diagnostics = GetDiagnostics(source);

        var diagnostic = Assert.Single(
            diagnostics.Items,
            item => item.Code == DiagnosticCodes.UnassignedRead);
        var expectedStart = source.LastIndexOf("value", StringComparison.Ordinal);
        Assert.Equal(new TextSpan(expectedStart, expectedStart + "value".Length), diagnostic.Span);
    }

    [Fact]
    public void ConservativelyHandlesLoopsToFixedPoint()
    {
        var analysis = Analyze("""
            func loop(condition: i1, value: i32) -> i32 {
            entry:
              jmp loop
            loop:
              br condition, loop, done
            done:
              ret value
            }
            """);

        var function = Assert.Single(analysis.Functions.Values);
        Assert.True(function.Graph.Blocks.All(block => block.IsReachable));
    }

    [Theory]
    [InlineData(
        """
        func missing() -> i32 {
        entry:
          ret
        }
        """,
        "FUGE-CFG-004")]
    [InlineData(
        """
        func extra() {
        entry:
          ret 0
        }
        """,
        "FUGE-CFG-005")]
    public void ValidatesReturnArity(string source, string expectedCode)
    {
        var diagnostics = GetDiagnostics(source);

        Assert.Contains(diagnostics.Items, diagnostic => diagnostic.Code == expectedCode);
    }

    private static ControlFlowAnalysis Analyze(string source)
    {
        var resolution = Resolve(source);
        var success = Assert.IsType<Success<ControlFlowAnalysis>>(ControlFlowPass.Analyze(resolution).Value);
        return success.Value;
    }

    private static Diagnostics GetDiagnostics(string source)
    {
        var resolution = Resolve(source);
        var failure = Assert.IsType<Failure<Diagnostics>>(ControlFlowPass.Analyze(resolution).Value);
        return failure.Value;
    }

    private static ResolvedModule Resolve(string source)
    {
        var compilation = new Compilation(new Source("cfg.fuge", source));
        var success = Assert.IsType<Success<ResolvedModule>>(compilation.Resolution.Value);
        return success.Value;
    }
}
