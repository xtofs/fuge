namespace fuge.Verification;

using fuge;
using fuge.AST;

public static class ResolutionPass
{
    public static Result<ResolvedModule, Diagnostics> Resolve(CanonicalModule canonical)
    {
        var diagnostics = new List<Diagnostic>();
        var references = new Dictionary<ReferenceKey, Symbol>();
        var aggregates = CollectAggregates(canonical, references, diagnostics);
        var functions = CollectFunctions(canonical, references, diagnostics);

        ResolveNamedTypes(canonical, aggregates, references, diagnostics);
        ResolveAggregateFields(canonical, aggregates, references, diagnostics);

        foreach (var declaration in canonical.Ast.Declarations.OfType<FuncDecl>())
        {
            ResolveFunctionBody(
                declaration,
                canonical,
                aggregates,
                functions,
                references,
                diagnostics);
        }

        if (diagnostics.Count > 0)
        {
            return new Failure<Diagnostics>(new Diagnostics(diagnostics));
        }

        return new Success<ResolvedModule>(
            new ResolvedModule
            {
                Canonical = canonical,
                References = references,
            });
    }

    private static Dictionary<string, AggregateSymbol> CollectAggregates(
        CanonicalModule canonical,
        IDictionary<ReferenceKey, Symbol> references,
        ICollection<Diagnostic> diagnostics)
    {
        var symbols = new Dictionary<string, AggregateSymbol>(StringComparer.Ordinal);
        foreach (var declaration in canonical.Ast.Declarations)
        {
            if (declaration is not StructDecl and not UnionDecl)
            {
                continue;
            }

            var name = declaration switch
            {
                StructDecl structure => structure.Name,
                UnionDecl union => union.Name,
                _ => throw new InvalidOperationException(),
            };
            var type = canonical.Aggregates[name];
            var symbol = new AggregateSymbol(name, type, declaration);
            if (!symbols.TryAdd(name, symbol))
            {
                diagnostics.Add(new Diagnostic(
                    "FUGE-RESOLVE-001",
                    DiagnosticSeverity.Error,
                    $"Aggregate '{name}' is already declared in the module scope.",
                    declaration.Span));
                continue;
            }

            references[new ReferenceKey(declaration)] = symbol;
        }

        return symbols;
    }

    private static Dictionary<string, FunctionSymbol> CollectFunctions(
        CanonicalModule canonical,
        IDictionary<ReferenceKey, Symbol> references,
        ICollection<Diagnostic> diagnostics)
    {
        var symbols = new Dictionary<string, FunctionSymbol>(StringComparer.Ordinal);
        foreach (var declaration in canonical.Ast.Declarations.OfType<FuncDecl>())
        {
            if (!canonical.Functions.TryGetValue(declaration, out var signature))
            {
                continue;
            }

            var symbol = new FunctionSymbol(declaration.Name, signature, declaration);
            if (!symbols.TryAdd(declaration.Name, symbol))
            {
                diagnostics.Add(new Diagnostic(
                    "FUGE-RESOLVE-002",
                    DiagnosticSeverity.Error,
                    $"Function '{declaration.Name}' is already declared in the module scope.",
                    declaration.Span));
                continue;
            }

            references[new ReferenceKey(declaration)] = symbol;
        }

        return symbols;
    }

    private static void ResolveNamedTypes(
        CanonicalModule canonical,
        IReadOnlyDictionary<string, AggregateSymbol> aggregates,
        IDictionary<ReferenceKey, Symbol> references,
        ICollection<Diagnostic> diagnostics)
    {
        foreach (var type in Descendants(canonical.Ast).OfType<NamedTypeRef>())
        {
            if (!aggregates.TryGetValue(type.Name, out var symbol))
            {
                diagnostics.Add(new Diagnostic(
                    "FUGE-RESOLVE-003",
                    DiagnosticSeverity.Error,
                    $"Type '{type.Name}' does not exist.",
                    type.Span));
                continue;
            }

            references[new ReferenceKey(type)] = symbol;
        }
    }

    private static void ResolveAggregateFields(
        CanonicalModule canonical,
        IReadOnlyDictionary<string, AggregateSymbol> aggregates,
        IDictionary<ReferenceKey, Symbol> references,
        ICollection<Diagnostic> diagnostics)
    {
        foreach (var aggregate in aggregates.Values)
        {
            var fields = aggregate.Declaration switch
            {
                StructDecl structure => structure.Fields,
                UnionDecl union => union.Fields,
                _ => throw new InvalidOperationException(),
            };

            var fieldSymbols = new Dictionary<string, FieldSymbol>(StringComparer.Ordinal);
            foreach (var field in fields)
            {
                if (!canonical.Types.TryGetValue(field.Type, out var type))
                {
                    continue;
                }

                var symbol = new FieldSymbol(field.Name, type, field);
                if (!fieldSymbols.TryAdd(field.Name, symbol))
                {
                    diagnostics.Add(new Diagnostic(
                        "FUGE-RESOLVE-004",
                        DiagnosticSeverity.Error,
                        $"Field '{field.Name}' is already declared in aggregate '{aggregate.Name}'.",
                        field.Span));
                    continue;
                }

                references[new ReferenceKey(field)] = symbol;
            }
        }
    }

    private static void ResolveFunctionBody(
        FuncDecl function,
        CanonicalModule canonical,
        IReadOnlyDictionary<string, AggregateSymbol> aggregates,
        IReadOnlyDictionary<string, FunctionSymbol> functions,
        IDictionary<ReferenceKey, Symbol> references,
        ICollection<Diagnostic> diagnostics)
    {
        var variables = CollectVariables(function, canonical, references, diagnostics);
        var labels = CollectLabels(function, references, diagnostics);

        foreach (var block in function.Blocks)
        {
            foreach (var instruction in block.Instructions)
            {
                ResolveAssignment(instruction, variables, references, diagnostics);
            }

            ResolveLabels(block.Final, labels, references, diagnostics);
        }

        foreach (var node in Descendants(function))
        {
            switch (node)
            {
                case Var variable:
                    ResolveVariable(variable, variables, references, diagnostics);
                    break;
                case Addr address:
                    ResolveAddress(address, variables, references, diagnostics);
                    break;
                case Call call:
                    ResolveCall(call, functions, references, diagnostics);
                    break;
                case Field field:
                    ResolveField(field, aggregates, canonical, references, diagnostics);
                    break;
            }
        }
    }

    private static Dictionary<string, VariableSymbol> CollectVariables(
        FuncDecl function,
        CanonicalModule canonical,
        IDictionary<ReferenceKey, Symbol> references,
        ICollection<Diagnostic> diagnostics)
    {
        var variables = new Dictionary<string, VariableSymbol>(StringComparer.Ordinal);
        foreach (var parameter in function.Params)
        {
            AddVariable(parameter, true, function.Name, canonical, variables, references, diagnostics);
        }

        foreach (var local in function.Locals)
        {
            AddVariable(local, false, function.Name, canonical, variables, references, diagnostics);
        }

        return variables;
    }

    private static void AddVariable(
        VarDecl declaration,
        bool isParameter,
        string functionName,
        CanonicalModule canonical,
        IDictionary<string, VariableSymbol> variables,
        IDictionary<ReferenceKey, Symbol> references,
        ICollection<Diagnostic> diagnostics)
    {
        if (!canonical.Types.TryGetValue(declaration.Type, out var type))
        {
            return;
        }

        var symbol = new VariableSymbol(
            declaration.Name,
            type,
            declaration,
            isParameter,
            declaration.IsSlot);
        if (!variables.TryAdd(declaration.Name, symbol))
        {
            diagnostics.Add(new Diagnostic(
                "FUGE-RESOLVE-005",
                DiagnosticSeverity.Error,
                $"Variable '{declaration.Name}' is already declared in function '{functionName}'.",
                declaration.Span));
            return;
        }

        references[new ReferenceKey(declaration)] = symbol;
    }

    private static Dictionary<string, LabelSymbol> CollectLabels(
        FuncDecl function,
        IDictionary<ReferenceKey, Symbol> references,
        ICollection<Diagnostic> diagnostics)
    {
        var labels = new Dictionary<string, LabelSymbol>(StringComparer.Ordinal);
        foreach (var block in function.Blocks)
        {
            var symbol = new LabelSymbol(block.Label, block);
            if (!labels.TryAdd(block.Label, symbol))
            {
                diagnostics.Add(new Diagnostic(
                    "FUGE-RESOLVE-006",
                    DiagnosticSeverity.Error,
                    $"Label '{block.Label}' is already declared in function '{function.Name}'.",
                    block.Span));
                continue;
            }

            references[new ReferenceKey(block)] = symbol;
        }

        return labels;
    }

    private static void ResolveAssignment(
        Instruction instruction,
        IReadOnlyDictionary<string, VariableSymbol> variables,
        IDictionary<ReferenceKey, Symbol> references,
        ICollection<Diagnostic> diagnostics)
    {
        if (instruction.Identifier is null)
        {
            return;
        }

        if (!variables.TryGetValue(instruction.Identifier, out var symbol))
        {
            diagnostics.Add(new Diagnostic(
                "FUGE-RESOLVE-007",
                DiagnosticSeverity.Error,
                $"Variable '{instruction.Identifier}' does not exist.",
                instruction.Span));
            return;
        }

        references[new ReferenceKey(instruction)] = symbol;
    }

    private static void ResolveVariable(
        Var variable,
        IReadOnlyDictionary<string, VariableSymbol> variables,
        IDictionary<ReferenceKey, Symbol> references,
        ICollection<Diagnostic> diagnostics)
    {
        if (!variables.TryGetValue(variable.Name, out var symbol))
        {
            diagnostics.Add(new Diagnostic(
                "FUGE-RESOLVE-008",
                DiagnosticSeverity.Error,
                $"Variable '{variable.Name}' does not exist.",
                variable.Span));
            return;
        }

        references[new ReferenceKey(variable)] = symbol;
    }

    private static void ResolveAddress(
        Addr address,
        IReadOnlyDictionary<string, VariableSymbol> variables,
        IDictionary<ReferenceKey, Symbol> references,
        ICollection<Diagnostic> diagnostics)
    {
        if (!variables.TryGetValue(address.Variable, out var symbol))
        {
            diagnostics.Add(new Diagnostic(
                "FUGE-RESOLVE-009",
                DiagnosticSeverity.Error,
                $"Address target '{address.Variable}' does not exist.",
                address.Span));
            return;
        }

        references[new ReferenceKey(address)] = symbol;
    }

    private static void ResolveCall(
        Call call,
        IReadOnlyDictionary<string, FunctionSymbol> functions,
        IDictionary<ReferenceKey, Symbol> references,
        ICollection<Diagnostic> diagnostics)
    {
        if (!functions.TryGetValue(call.Callee, out var symbol))
        {
            diagnostics.Add(new Diagnostic(
                "FUGE-RESOLVE-010",
                DiagnosticSeverity.Error,
                $"Function '{call.Callee}' does not exist.",
                call.Span));
            return;
        }

        references[new ReferenceKey(call)] = symbol;
    }

    private static void ResolveField(
        Field field,
        IReadOnlyDictionary<string, AggregateSymbol> aggregates,
        CanonicalModule canonical,
        IDictionary<ReferenceKey, Symbol> references,
        ICollection<Diagnostic> diagnostics)
    {
        if (!aggregates.TryGetValue(field.StructName, out var aggregate))
        {
            diagnostics.Add(new Diagnostic(
                "FUGE-RESOLVE-011",
                DiagnosticSeverity.Error,
                $"Aggregate '{field.StructName}' does not exist.",
                field.Span));
            return;
        }

        references[new ReferenceKey(field)] = aggregate;
        var fields = aggregate.Declaration switch
        {
            StructDecl structure => structure.Fields,
            UnionDecl union => union.Fields,
            _ => throw new InvalidOperationException(),
        };
        var declaration = fields.FirstOrDefault(item => item.Name == field.FieldName);
        if (declaration is null)
        {
            diagnostics.Add(new Diagnostic(
                "FUGE-RESOLVE-012",
                DiagnosticSeverity.Error,
                $"Field '{field.FieldName}' does not exist in aggregate '{field.StructName}'.",
                field.Span));
            return;
        }

        if (!references.TryGetValue(new ReferenceKey(declaration), out var symbol)
            || symbol is not FieldSymbol fieldSymbol)
        {
            return;
        }

        references[new ReferenceKey(field, 1)] = fieldSymbol;
    }

    private static void ResolveLabels(
        Terminator terminator,
        IReadOnlyDictionary<string, LabelSymbol> labels,
        IDictionary<ReferenceKey, Symbol> references,
        ICollection<Diagnostic> diagnostics)
    {
        switch (terminator)
        {
            case Jmp jump:
                ResolveLabel(jump, jump.Label, 0, labels, references, diagnostics);
                break;
            case Br branch:
                ResolveLabel(branch, branch.TrueLabel, 0, labels, references, diagnostics);
                ResolveLabel(branch, branch.FalseLabel, 1, labels, references, diagnostics);
                break;
            case Switch switchTerminator:
                ResolveLabel(
                    switchTerminator,
                    switchTerminator.DefaultLabel,
                    0,
                    labels,
                    references,
                    diagnostics);
                for (var index = 0; index < switchTerminator.Cases.Length; index++)
                {
                    ResolveLabel(
                        switchTerminator,
                        switchTerminator.Cases[index].Label,
                        index + 1,
                        labels,
                        references,
                        diagnostics);
                }
                break;
        }
    }

    private static void ResolveLabel(
        Terminator owner,
        string name,
        int index,
        IReadOnlyDictionary<string, LabelSymbol> labels,
        IDictionary<ReferenceKey, Symbol> references,
        ICollection<Diagnostic> diagnostics)
    {
        if (!labels.TryGetValue(name, out var symbol))
        {
            diagnostics.Add(new Diagnostic(
                "FUGE-RESOLVE-013",
                DiagnosticSeverity.Error,
                $"Label '{name}' does not exist.",
                owner.Span));
            return;
        }

        references[new ReferenceKey(owner, index)] = symbol;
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
}
