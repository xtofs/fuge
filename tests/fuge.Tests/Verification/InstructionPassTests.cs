namespace fuge.Tests.Verification;

using fuge.Parsing;
using fuge.Verification;

public sealed class InstructionPassTests
{
    [Fact]
    public void ValidatesPointerAndSliceExamples()
    {
        foreach (var file in new[] { "pointer-example.fuge", "slice-example.fuge" })
        {
            var source = Source.FromFile(
                Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "examples", file));
            var compilation = new Compilation(source);
            var resolution = Assert.IsType<Success<ResolvedModule>>(compilation.Resolution.Value);

            var success = Assert.IsType<Success<InstructionAnalysis>>(
                InstructionPass.Analyze(resolution.Value).Value);

            Assert.NotEmpty(success.Value.Types);
        }
    }

    [Theory]
    [InlineData(
        """
        func mismatch() {
          var small: i8, large: i32
        entry:
          small = large
          ret
        }
        """,
        "FUGE-TYPE-001")]
    [InlineData(
        """
        func invalidConversion(source: i64) {
          var result: i8
        entry:
          result = ext.s i8, source
          ret
        }
        """,
        "FUGE-TYPE-003")]
    [InlineData(
        """
        func address() {
          var value: i32
          slot address: ptr
        entry:
          address = addr value
          ret
        }
        """,
        "FUGE-TYPE-005")]
    [InlineData(
        """
        func branch(value: i32) {
        entry:
          br value, entry, entry
        }
        """,
        "FUGE-TYPE-002")]
    [InlineData(
        """
        func duplicate(value: i8) {
        entry:
          switch value, entry, [1: entry, 1: entry]
        }
        """,
        "FUGE-TYPE-007")]
    [InlineData(
        """
        func constant() {
          var value: i8
        entry:
          value = 256
          ret
        }
        """,
        "FUGE-TYPE-008")]
    [InlineData(
        """
        func callee(value: i32) -> i32 {
        entry:
          ret value
        }
        func caller(value: i64) -> i32 {
        entry:
          value = call callee(value)
          ret 0
        }
        """,
        "FUGE-TYPE-004")]
    public void RejectsInvalidInstructionTypes(string source, string code)
    {
        var diagnostics = AnalyzeFailure(source);

        Assert.Contains(diagnostics.Items, diagnostic => diagnostic.Code == code);
    }

    [Fact]
    public void RejectsNonVoidCallAsAnEffect()
    {
        var diagnostics = AnalyzeFailure("""
            func value() -> i32 {
            entry:
              ret 1
            }
            func caller() {
            entry:
              call value()
              ret
            }
            """);

        Assert.Contains(
            diagnostics.Items,
            diagnostic => diagnostic.Code == DiagnosticCodes.InvalidCall);
    }

    [Fact]
    public void ContextualizesIntegerLiteralsAtBoundaries()
    {
        var diagnostics = AnalyzeFailure("""
            func values() {
              var one: i1, byte: i8
            entry:
              one = 1
              byte = -128
              byte = 255
              byte = -129
              ret
            }
            """);

        var diagnostic = Assert.Single(
            diagnostics.Items,
            item => item.Code == DiagnosticCodes.ConstantOutOfRange);
        Assert.Contains("-129", diagnostic.Message);
    }

    private static Diagnostics AnalyzeFailure(string source)
    {
        var compilation = new Compilation(new Source("instruction.fuge", source));
        var resolution = Assert.IsType<Success<ResolvedModule>>(compilation.Resolution.Value);
        var failure = Assert.IsType<Failure<Diagnostics>>(
            InstructionPass.Analyze(resolution.Value).Value);
        return failure.Value;
    }
}
