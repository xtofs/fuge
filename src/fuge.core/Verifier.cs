namespace fuge;

using fuge.AST;
using fuge.Verification;

public sealed class VerifiedModule
{
    internal VerifiedModule(
        ResolvedModule resolved,
        ControlFlowAnalysis controlFlow,
        InstructionAnalysis instructions)
    {
        Resolved = resolved;
        ControlFlow = controlFlow;
        Instructions = instructions;
    }

    public Module Ast => Resolved.Canonical.Ast;
    public ResolvedModule Resolved { get; }
    public ControlFlowAnalysis ControlFlow { get; }
    public InstructionAnalysis Instructions { get; }

    public CanonicalType TypeOf(Node node)
    {
        return Instructions.TypeOf(node);
    }

    public AggregateSymbol ResolveAggregate(Field field)
    {
        return Resolved.ResolveAggregate(field);
    }

    public FunctionSymbol ResolveFunction(Call call)
    {
        return Resolved.ResolveFunction(call);
    }

    public VariableSymbol ResolveVariable(Var variable)
    {
        return Resolved.ResolveVariable(variable);
    }

    public VariableSymbol ResolveAssignment(Instruction instruction)
    {
        return Resolved.ResolveAssignment(instruction);
    }

    public LabelSymbol ResolveLabel(Terminator terminator, int index = 0)
    {
        return Resolved.ResolveLabel(terminator, index);
    }

    public FunctionControlFlowAnalysis ControlFlowFor(FuncDecl function)
    {
        return ControlFlow.Functions[function];
    }
}

public static class Verifier
{
    public static Result<VerifiedModule, Diagnostics> Verify(Module ast)
    {
        var typeAnalysis = TypeCanonicalizer.Canonicalize(ast);
        if (typeAnalysis.Value is Failure<Diagnostics> typeFailure)
        {
            return new Failure<Diagnostics>(Order(typeFailure.Value));
        }

        var canonical = ((Success<CanonicalModule>)typeAnalysis.Value).Value;
        var resolution = ResolutionPass.Resolve(canonical);
        if (resolution.Value is Failure<Diagnostics> resolutionFailure)
        {
            return new Failure<Diagnostics>(Order(resolutionFailure.Value));
        }

        var resolved = ((Success<ResolvedModule>)resolution.Value).Value;
        var controlFlowResult = ControlFlowPass.Analyze(resolved);
        var instructionResult = InstructionPass.Analyze(resolved);
        var diagnostics = new List<Diagnostic>();
        if (controlFlowResult.Value is Failure<Diagnostics> controlFlowFailure)
        {
            diagnostics.AddRange(controlFlowFailure.Value.Items);
        }
        if (instructionResult.Value is Failure<Diagnostics> instructionFailure)
        {
            diagnostics.AddRange(instructionFailure.Value.Items);
        }

        if (diagnostics.Count > 0)
        {
            return new Failure<Diagnostics>(
                new Diagnostics(
                    diagnostics
                        .OrderBy(item => item.Span.Start)
                        .ThenBy(item => item.Span.End)
                        .ThenBy(item => item.Code, StringComparer.Ordinal)));
        }

        var controlFlow = ((Success<ControlFlowAnalysis>)controlFlowResult.Value).Value;
        var instructions = ((Success<InstructionAnalysis>)instructionResult.Value).Value;
        return new Success<VerifiedModule>(
            new VerifiedModule(resolved, controlFlow, instructions));
    }

    private static Diagnostics Order(Diagnostics diagnostics)
    {
        return new Diagnostics(
            diagnostics.Items
                .OrderBy(item => item.Span.Start)
                .ThenBy(item => item.Span.End)
                .ThenBy(item => item.Code, StringComparer.Ordinal));
    }
}
