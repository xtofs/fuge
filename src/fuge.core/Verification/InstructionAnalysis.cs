namespace fuge.Verification;

using fuge.AST;

public sealed record InstructionAnalysis
{
    public required ResolvedModule Resolved { get; init; }
    public required IReadOnlyDictionary<Node, CanonicalType> Types { get; init; }

    public CanonicalType TypeOf(Node node)
    {
        if (Types.TryGetValue(node, out var type))
        {
            return type;
        }

        throw new KeyNotFoundException($"No canonical type was computed for '{node.NodeLabel}'.");
    }
}
