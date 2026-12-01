namespace fuge.Verification;

using fuge;
using fuge.AST;

public static class ControlFlowPass
{
    public static Result<ControlFlowAnalysis, Diagnostics> Analyze(ResolvedModule resolved)
    {
        var diagnostics = new List<Diagnostic>();
        var functions = new Dictionary<FuncDecl, FunctionControlFlowAnalysis>();

        foreach (var function in resolved.Canonical.Ast.Declarations.OfType<FuncDecl>())
        {
            if (TryAnalyzeFunction(function, resolved, diagnostics, out var analysis))
            {
                functions.Add(function, analysis);
            }
        }

        if (diagnostics.Count > 0)
        {
            return new Failure<Diagnostics>(new Diagnostics(diagnostics));
        }

        return new Success<ControlFlowAnalysis>(
            new ControlFlowAnalysis
            {
                Resolved = resolved,
                Functions = functions,
            });
    }

    private static bool TryAnalyzeFunction(
        FuncDecl function,
        ResolvedModule resolved,
        ICollection<Diagnostic> diagnostics,
        out FunctionControlFlowAnalysis analysis)
    {
        if (!TryBuildGraph(function, resolved, diagnostics, out var graph))
        {
            analysis = null!;
            return false;
        }

        var variables = CollectVariables(function, resolved);
        var inputs = new Dictionary<Block, HashSet<VariableSymbol>>();
        var outputs = new Dictionary<Block, HashSet<VariableSymbol>>();
        var parameters = variables
            .Where(symbol => symbol.IsParameter)
            .ToHashSet();
        var allVariables = variables.ToHashSet();

        foreach (var block in graph.Blocks)
        {
            inputs[block.Block] = block.Index == 0
                ? new HashSet<VariableSymbol>(parameters)
                : new HashSet<VariableSymbol>(allVariables);
            outputs[block.Block] = block.Index == 0
                ? new HashSet<VariableSymbol>(parameters)
                : new HashSet<VariableSymbol>(allVariables);
        }

        var changed = true;
        while (changed)
        {
            changed = false;
            foreach (var block in graph.Blocks.Where(item => item.IsReachable))
            {
                var nextInput = block.Index == 0
                    ? new HashSet<VariableSymbol>(parameters)
                    : IntersectPredecessors(block.Predecessors, outputs, allVariables);
                var nextOutput = Transfer(block.Block, nextInput, resolved);

                if (!SetEquals(inputs[block.Block], nextInput))
                {
                    inputs[block.Block] = nextInput;
                    changed = true;
                }
                if (!SetEquals(outputs[block.Block], nextOutput))
                {
                    outputs[block.Block] = nextOutput;
                    changed = true;
                }
            }
        }

        foreach (var block in graph.Blocks.Where(item => item.IsReachable))
        {
            ValidateReads(block.Block, inputs[block.Block], resolved, diagnostics);
            ValidateReturn(block.Block, function, diagnostics);
        }

        var assignments = graph.Blocks.ToDictionary(
            block => block.Block,
            block => new BlockAssignment(
                block.Block,
                inputs[block.Block],
                outputs[block.Block]));
        analysis = new FunctionControlFlowAnalysis(graph, assignments);
        return true;
    }

    private static bool TryBuildGraph(
        FuncDecl function,
        ResolvedModule resolved,
        ICollection<Diagnostic> diagnostics,
        out ControlFlowGraph graph)
    {
        if (function.Blocks.Length == 0)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.MissingSuccessor,
                DiagnosticSeverity.Error,
                $"Function '{function.Name}' has no entry block.",
                function.Span));
            graph = null!;
            return false;
        }

        var mutable = function.Blocks
            .Select((block, index) => new MutableBlock(block, index))
            .ToArray();
        var byBlock = function.Blocks
            .Select((block, index) => (Block: block, Info: mutable[index]))
            .ToDictionary(pair => pair.Block, pair => pair.Info);

        foreach (var source in mutable)
        {
            foreach (var target in Successors(source.Block.Final, resolved))
            {
                if (!byBlock.TryGetValue(target.Declaration, out var destination))
                {
                    diagnostics.Add(new Diagnostic(
                        DiagnosticCodes.MissingSuccessor,
                        DiagnosticSeverity.Error,
                        $"Resolved target '{target.Name}' is not a block in function '{function.Name}'.",
                        source.Block.Final.Span));
                    continue;
                }

                if (!source.Successors.Contains(destination))
                {
                    source.Successors.Add(destination);
                }
                if (!destination.Predecessors.Contains(source))
                {
                    destination.Predecessors.Add(source);
                }
            }
        }

        var reachable = MarkReachable(mutable[0]);
        var basicBlocks = mutable
            .Select(block => new BasicBlockInfo(block.Block, block.Index, reachable.Contains(block)))
            .ToArray();
        var byMutable = mutable
            .Select((block, index) => (Mutable: block, Immutable: basicBlocks[index]))
            .ToDictionary(pair => pair.Mutable, pair => pair.Immutable);

        foreach (var block in basicBlocks)
        {
            var mutableBlock = mutable[block.Index];
            block.Successors = mutableBlock.Successors.Select(item => byMutable[item]).ToArray();
            block.Predecessors = mutableBlock.Predecessors.Select(item => byMutable[item]).ToArray();
        }

        graph = new ControlFlowGraph(function, basicBlocks[0], basicBlocks);
        return true;
    }

    private static IEnumerable<LabelSymbol> Successors(
        Terminator terminator,
        ResolvedModule resolved)
    {
        switch (terminator)
        {
            case Jmp:
                yield return resolved.ResolveLabel(terminator);
                break;
            case Br:
                yield return resolved.ResolveLabel(terminator, 0);
                yield return resolved.ResolveLabel(terminator, 1);
                break;
            case Switch switchTerminator:
                yield return resolved.ResolveLabel(terminator);
                for (var index = 0; index < switchTerminator.Cases.Length; index++)
                {
                    yield return resolved.ResolveLabel(terminator, index + 1);
                }
                break;
        }
    }

    private static HashSet<MutableBlock> MarkReachable(MutableBlock entry)
    {
        var reachable = new HashSet<MutableBlock>();
        var pending = new Stack<MutableBlock>();
        pending.Push(entry);

        while (pending.TryPop(out var block))
        {
            if (!reachable.Add(block))
            {
                continue;
            }

            foreach (var successor in block.Successors)
            {
                pending.Push(successor);
            }
        }

        return reachable;
    }

    private static HashSet<VariableSymbol> IntersectPredecessors(
        IReadOnlyList<BasicBlockInfo> predecessors,
        IReadOnlyDictionary<Block, HashSet<VariableSymbol>> outputs,
        HashSet<VariableSymbol> allVariables)
    {
        var reachablePredecessors = predecessors.Where(predecessor => predecessor.IsReachable).ToArray();
        if (reachablePredecessors.Length == 0)
        {
            return new HashSet<VariableSymbol>(allVariables);
        }

        var result = new HashSet<VariableSymbol>(outputs[reachablePredecessors[0].Block]);
        foreach (var predecessor in reachablePredecessors.Skip(1))
        {
            result.IntersectWith(outputs[predecessor.Block]);
        }

        return result;
    }

    private static HashSet<VariableSymbol> Transfer(
        Block block,
        HashSet<VariableSymbol> input,
        ResolvedModule resolved)
    {
        var output = new HashSet<VariableSymbol>(input);
        foreach (var instruction in block.Instructions)
        {
            if (instruction.Identifier is not null)
            {
                output.Add(resolved.ResolveAssignment(instruction));
            }
        }

        return output;
    }

    private static void ValidateReads(
        Block block,
        HashSet<VariableSymbol> input,
        ResolvedModule resolved,
        ICollection<Diagnostic> diagnostics)
    {
        var assigned = new HashSet<VariableSymbol>(input);
        foreach (var instruction in block.Instructions)
        {
            foreach (var variable in Descendants(instruction.Rhs).OfType<Var>())
            {
                var symbol = resolved.ResolveVariable(variable);
                if (!assigned.Contains(symbol))
                {
                    diagnostics.Add(new Diagnostic(
                        DiagnosticCodes.UnassignedRead,
                        DiagnosticSeverity.Error,
                        $"Variable '{symbol.Name}' may be unassigned at this use.",
                        variable.Span));
                }
            }

            if (instruction.Identifier is not null)
            {
                assigned.Add(resolved.ResolveAssignment(instruction));
            }
        }

        foreach (var variable in Descendants(block.Final).OfType<Var>())
        {
            var symbol = resolved.ResolveVariable(variable);
            if (!assigned.Contains(symbol))
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.UnassignedRead,
                    DiagnosticSeverity.Error,
                    $"Variable '{symbol.Name}' may be unassigned at this use.",
                    variable.Span));
            }
        }
    }

    private static void ValidateReturn(
        Block block,
        FuncDecl function,
        ICollection<Diagnostic> diagnostics)
    {
        if (block.Final is not Ret ret)
        {
            return;
        }

        if (function.ReturnType is not null && ret.Operand is null)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.ReturnValueRequired,
                DiagnosticSeverity.Error,
                $"Function '{function.Name}' must return a value.",
                ret.Span));
        }
        else if (function.ReturnType is null && ret.Operand is not null)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.UnexpectedReturnValue,
                DiagnosticSeverity.Error,
                $"Void function '{function.Name}' cannot return a value.",
                ret.Operand.Span));
        }
    }

    private static VariableSymbol[] CollectVariables(
        FuncDecl function,
        ResolvedModule resolved)
    {
        return function.Params
            .Concat(function.Locals)
            .Select(declaration => resolved.Resolve<VariableSymbol>(declaration))
            .ToArray();
    }

    private static IEnumerable<Node> Descendants(Node node)
    {
        foreach (var child in node.Children)
        {
            yield return child;
            foreach (var descendant in Descendants(child))
            {
                yield return descendant;
            }
        }
    }

    private static bool SetEquals(
        IReadOnlySet<VariableSymbol> first,
        IReadOnlySet<VariableSymbol> second)
    {
        return first.Count == second.Count && first.IsSupersetOf(second);
    }

    private sealed class MutableBlock(Block block, int index)
    {
        public Block Block { get; } = block;
        public int Index { get; } = index;
        public List<MutableBlock> Successors { get; } = [];
        public List<MutableBlock> Predecessors { get; } = [];
    }
}
