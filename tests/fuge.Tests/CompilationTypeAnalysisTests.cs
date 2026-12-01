namespace fuge.Tests;

using fuge.Parsing;
using fuge.Verification;

public sealed class CompilationTypeAnalysisTests
{
    [Fact]
    public void TypeAnalysisFlowsThroughCompilationPipeline()
    {
        var source = """
            struct Point { value: i32 }

            func read(p: ptr, point: Point) -> i32 {
            entry:
              ret 0
            }
            """;
        var compilation = new Compilation(new Source("example.fuge", source));

        var success = Assert.IsType<Success<CanonicalModule>>(compilation.TypeAnalysis.Value);

        var point = success.Value.Aggregates["Point"];
        Assert.Equal(AggregateKind.Struct, point.Kind);
        var function = Assert.Single(success.Value.Functions);
        Assert.Equal(
            [CanonicalTypes.Pointer, point],
            function.Value.Parameters);
        Assert.Equal(CanonicalTypes.I32, function.Value.ReturnType);
        Assert.Contains(point, success.Value.Types.Values);
    }

    [Fact]
    public void TypeAnalysisReportsUnknownTypesWithSourceSpans()
    {
        var source = """
            func invalid(value: Missing) {
            entry:
              ret
            }
            """;
        var compilation = new Compilation(new Source("invalid.fuge", source));

        var failure = Assert.IsType<Failure<Diagnostics>>(compilation.TypeAnalysis.Value);

        var diagnostic = Assert.Single(failure.Value.Items);
        Assert.Equal("FUGE-TYPE-002", diagnostic.Code);
        Assert.Equal("invalid.fuge(1, 21)", compilation.GetPosition(diagnostic));
    }

    [Fact]
    public void TypeAnalysisIncludesInstructionTypes()
    {
        var compilation = new Compilation(
            new Source(
                "instruction.fuge",
                """
                func load(p: ptr) -> i32 {
                entry:
                  value = load i32, p
                  ret value
                }
                """));

        var success = Assert.IsType<Success<CanonicalModule>>(compilation.TypeAnalysis.Value);

        Assert.Equal(3, success.Value.Types.Count);
        Assert.Equal(1, success.Value.Types.Count(pair => pair.Value == CanonicalTypes.Pointer));
        Assert.Equal(2, success.Value.Types.Count(pair => pair.Value == CanonicalTypes.I32));
    }
}
