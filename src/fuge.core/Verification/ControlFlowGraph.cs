namespace fuge.Verification;

using fuge.AST;

public sealed class BasicBlockInfo
{
    public BasicBlockInfo(Block block, int index, bool isReachable)
    {
        Block = block;
        Index = index;
        IsReachable = isReachable;
    }

    public Block Block { get; }
    public int Index { get; }
    public BasicBlockInfo[] Successors { get; internal set; } = [];
    public BasicBlockInfo[] Predecessors { get; internal set; } = [];
    public bool IsReachable { get; }
}

public sealed record ControlFlowGraph(
    FuncDecl Function,
    BasicBlockInfo Entry,
    BasicBlockInfo[] Blocks);

public sealed record BlockAssignment(
    Block Block,
    IReadOnlySet<VariableSymbol> Inputs,
    IReadOnlySet<VariableSymbol> Outputs);

public sealed record FunctionControlFlowAnalysis(
    ControlFlowGraph Graph,
    IReadOnlyDictionary<Block, BlockAssignment> Assignments);

public sealed record ControlFlowAnalysis
{
    public required ResolvedModule Resolved { get; init; }
    public required IReadOnlyDictionary<FuncDecl, FunctionControlFlowAnalysis> Functions { get; init; }
}
