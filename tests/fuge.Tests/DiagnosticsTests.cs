namespace fuge.Tests;

using fuge.Parsing;

public sealed class DiagnosticsTests
{
    [Fact]
    public void DiagnosticsPreserveMultipleItems()
    {
        var first = new Diagnostic(
            "FUGE001",
            DiagnosticSeverity.Error,
            "First error",
            new TextSpan(0, 3));
        var second = new Diagnostic(
            "FUGE002",
            DiagnosticSeverity.Warning,
            "Second warning",
            new TextSpan(4, 7));

        var diagnostics = new Diagnostics(first, second);

        Assert.Equal(2, diagnostics.Count);
        Assert.False(diagnostics.IsEmpty);
        Assert.Collection(
            diagnostics.Items,
            item => Assert.Same(first, item),
            item => Assert.Same(second, item));
    }

    [Fact]
    public void EmptyDiagnosticsReportEmpty()
    {
        var diagnostics = new Diagnostics();

        Assert.Empty(diagnostics.Items);
        Assert.True(diagnostics.IsEmpty);
    }

    [Fact]
    public void ResultPreservesSuccessAndFailureValues()
    {
        Result<int, Diagnostics> success = new Success<int>(42);
        Result<int, Diagnostics> failure = new Failure<Diagnostics>(new Diagnostics());

        var successValue = Assert.IsType<Success<int>>(success.Value);
        var failureValue = Assert.IsType<Failure<Diagnostics>>(failure.Value);

        Assert.Equal(42, successValue.Value);
        Assert.True(failureValue.Value.IsEmpty);
    }

    [Fact]
    public void CompilationFormatsDiagnosticLocation()
    {
        var compilation = new Compilation(new Source("sample.fuge", "first\r\nsecond\nthird"));
        var diagnostic = new Diagnostic(
            "FUGE003",
            DiagnosticSeverity.Error,
            "Failure",
            new TextSpan(7, 13));

        Assert.Equal("sample.fuge(2, 1)", compilation.GetPosition(diagnostic));
        Assert.Equal("sample.fuge(3, 1)", compilation.GetPosition(new TextSpan(14, 19)));
    }
}
