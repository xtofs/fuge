namespace fuge.AST;

using fuge.Parsing;

public closed record Decl : Node
{
    public override string NodeLabel => throw new InvalidOperationException(); // $"!! {GetType().Name}";
    public override IReadOnlyList<Node> Children => [];

    public virtual (int Line, int Column) Location { get; }
}

public sealed record StructDecl(string Name, VarDecl[] Fields) : Decl
{
    public override string NodeLabel => $"StructDecl {Name}";

    public override IReadOnlyList<Node> Children => Fields;


    protected override bool PrintMembers(StringBuilder sb)
    {
        sb.Append("Name: ").Append(Name).Append($", Fields: [{string.Join(", ", Fields)}");
        return true;
    }
}

public sealed record UnionDecl(string Name, VarDecl[] Fields) : Decl
{
    public override IReadOnlyList<Node> Children => Fields;

    public override string NodeLabel => $"UnionDecl {Name}";

    protected override bool PrintMembers(StringBuilder sb)
    {
        sb.Append("Name: ").Append(Name).Append($", Fields: [{string.Join(", ", Fields)}");
        return true;
    }
}

public record class VarDecl(string Name, TypeRef Type, bool IsSlot = false) : Node
{
    public override string NodeLabel => $"VarDecl {Name} {IsSlot}";
    public override IReadOnlyList<Node> Children => [Type];
}

public sealed record FuncDecl(string Name, VarDecl[] Params, TypeRef? ReturnType, VarDecl[] Locals, Block[] Blocks) : Decl
{
    public override IReadOnlyList<Node> Children => ReturnType is null
        ? [.. Params, .. Locals, .. Blocks]
        : [.. Params, ReturnType, .. Locals, .. Blocks];

    public override string NodeLabel => $"FuncDecl {Name}";

    protected override bool PrintMembers(StringBuilder sb)
    {
        sb.Append("Name: ").Append(Name).Append($", Params: [{string.Join(", ", Params)}").Append($", ReturnType: {ReturnType}").Append($", Locals: [{string.Join(", ", Locals)}").Append($", Blocks: [{string.Join(", ", Blocks)}");
        return true;
    }
}
