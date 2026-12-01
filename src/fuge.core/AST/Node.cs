namespace fuge.AST;

using fuge.Parsing;

public abstract record Node
{
    public abstract string NodeLabel { get; }

    public virtual IReadOnlyList<Node> Children => [];

    public TextSpan Span { get; internal set; }
}
