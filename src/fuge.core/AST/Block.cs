namespace fuge.AST;

using fuge.Parsing;

public sealed record Block(string Label, Instruction[] Instructions, Terminator Final) : Node
{
    public override string NodeLabel => $"Block {Label}:";
    public override IReadOnlyList<Node> Children => [.. Instructions, Final];

    protected override bool PrintMembers(StringBuilder sb)
    {
        sb.Append("Label: ").Append(Label).Append($", Instructions: [{string.Join(", ", Instructions)}").Append($", Final: {Final}");
        return true;
    }
}
