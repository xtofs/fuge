namespace fuge.Tests.Verification;

using fuge.Parsing;
using fuge.Verification;

public sealed class VerifierPipelineTests
{
    [Theory]
    [InlineData("pointer-example.fuge")]
    [InlineData("slice-example.fuge")]
    public void VerifiesExistingExamples(string fileName)
    {
        var compilation = new Compilation(
            Source.FromFile(
                Path.Combine(
                    AppContext.BaseDirectory,
                    "..",
                    "..",
                    "..",
                    "..",
                    "..",
                    "examples",
                    fileName)));

        var success = Assert.IsType<Success<VerifiedModule>>(compilation.Bound.Value);

        Assert.Same(success.Value.Ast, success.Value.Resolved.Canonical.Ast);
        Assert.NotEmpty(success.Value.ControlFlow.Functions);
        Assert.NotEmpty(success.Value.Instructions.Types);
    }

    [Fact]
    public void CEmissionRequiresSuccessfulVerification()
    {
        var compilation = new Compilation(
            new Source(
                "invalid.fuge",
                """
                func invalid() -> i32 {
                  var value: i32
                entry:
                  ret value
                }
                """));

        var verification = Assert.IsType<Failure<Diagnostics>>(compilation.Bound.Value);
        var c = Assert.IsType<Failure<Diagnostics>>(compilation.C.Value);

        Assert.Contains(
            verification.Value.Items,
            diagnostic => diagnostic.Code == DiagnosticCodes.UnassignedRead);
        Assert.Equal(verification.Value.Items, c.Value.Items);
    }

    [Fact]
    public void OrdersIndependentDiagnosticsBySpanThenCode()
    {
        var compilation = new Compilation(
            new Source(
                "multiple-errors.fuge",
                """
                func invalid(condition: i32) -> i32 {
                  var value: i32
                entry:
                  br condition, done, done
                done:
                  ret value
                }
                """));

        var failure = Assert.IsType<Failure<Diagnostics>>(compilation.Bound.Value);

        Assert.True(
            failure.Value.Items
                .Select(item => (item.Span.Start, item.Code))
                .SequenceEqual(
                    failure.Value.Items
                        .Select(item => (item.Span.Start, item.Code))
                        .OrderBy(item => item.Start)
                        .ThenBy(item => item.Code, StringComparer.Ordinal)));
    }
}
