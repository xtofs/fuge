namespace fuge.AST;

using fuge.Parsing;

public sealed record Module(Decl[] Declarations) : Node
{
    public override string NodeLabel => "Module";
    public override IReadOnlyList<Node> Children => Declarations;

    public (int Line, int Column) Location => Declarations.Length > 0 ? Declarations[0].Location : (0, 0);
}
