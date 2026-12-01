namespace fuge;

using fuge.Parsing;

public enum DiagnosticSeverity
{
    Error,
    Warning,
    Information,
}

public sealed record Diagnostic(
    string Code,
    DiagnosticSeverity Severity,
    string Message,
    TextSpan Span);

public sealed record Diagnostics
{
    public Diagnostics(params Diagnostic[] items)
        : this((IEnumerable<Diagnostic>)items)
    {
    }

    public Diagnostics(IEnumerable<Diagnostic> items)
    {
        Items = items.ToArray();
    }

    public IReadOnlyList<Diagnostic> Items { get; }

    public int Count => Items.Count;

    public bool IsEmpty => Count == 0;
}
