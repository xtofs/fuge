namespace fuge.Verification;

using fuge;
using fuge.AST;

public static class TypeCanonicalizer
{
    public static Result<CanonicalModule, Diagnostics> Canonicalize(Module module)
    {
        var diagnostics = new List<Diagnostic>();
        var aggregates = new Dictionary<string, AggregateType>(StringComparer.Ordinal);

        foreach (var declaration in module.Declarations)
        {
            AggregateType aggregateType;
            AggregateKind kind;
            switch (declaration)
            {
                case StructDecl:
                    kind = AggregateKind.Struct;
                    break;
                case UnionDecl:
                    kind = AggregateKind.Union;
                    break;
                default:
                    continue;
            }

            var name = declaration switch
            {
                StructDecl value => value.Name,
                UnionDecl value => value.Name,
                _ => throw new InvalidOperationException(),
            };

            if (aggregates.ContainsKey(name))
            {
                diagnostics.Add(new Diagnostic(
                    "FUGE-TYPE-001",
                    DiagnosticSeverity.Error,
                    $"Aggregate type '{name}' is declared more than once.",
                    declaration.Span));
                continue;
            }

            aggregateType = AggregateType.Create(name, kind);
            aggregates.Add(name, aggregateType);
        }

        var types = new Dictionary<TypeRef, CanonicalType>();
        var functions = new Dictionary<FuncDecl, FunctionSignature>();
        var attempted = new HashSet<TypeRef>(ReferenceEqualityComparer.Instance);

        foreach (var declaration in module.Declarations)
        {
            switch (declaration)
            {
                case StructDecl structure:
                    CanonicalizeFields(structure.Fields, aggregates, types, diagnostics, attempted);
                    break;
                case UnionDecl union:
                    CanonicalizeFields(union.Fields, aggregates, types, diagnostics, attempted);
                    break;
                case FuncDecl function:
                    CanonicalizeFunction(function, aggregates, types, functions, diagnostics, attempted);
                    break;
            }
        }

        foreach (var node in Descendants(module))
        {
            if (node is TypeRef type && !attempted.Contains(type))
            {
                Canonicalize(type, aggregates, types, diagnostics, attempted);
            }
        }

        if (diagnostics.Count > 0)
        {
            return new Failure<Diagnostics>(new Diagnostics(diagnostics));
        }

        return new Success<CanonicalModule>(
            new CanonicalModule
            {
                Ast = module,
                Aggregates = aggregates,
                Types = types,
                Functions = functions,
            });
    }

    private static void CanonicalizeFields(
        IEnumerable<VarDecl> fields,
        IReadOnlyDictionary<string, AggregateType> aggregates,
        IDictionary<TypeRef, CanonicalType> types,
        ICollection<Diagnostic> diagnostics,
        ISet<TypeRef> attempted)
    {
        foreach (var field in fields)
        {
            Canonicalize(field.Type, aggregates, types, diagnostics, attempted);
        }
    }

    private static void CanonicalizeFunction(
        FuncDecl function,
        IReadOnlyDictionary<string, AggregateType> aggregates,
        IDictionary<TypeRef, CanonicalType> types,
        IDictionary<FuncDecl, FunctionSignature> functions,
        ICollection<Diagnostic> diagnostics,
        ISet<TypeRef> attempted)
    {
        var parameters = CanonicalizeParameters(function.Params, aggregates, types, diagnostics, attempted);
        CanonicalizeParameters(function.Locals, aggregates, types, diagnostics, attempted);

        CanonicalType? returnType = null;
        if (function.ReturnType is not null)
        {
            returnType = Canonicalize(function.ReturnType, aggregates, types, diagnostics, attempted);
        }

        if (parameters is not null && (function.ReturnType is null || returnType is not null))
        {
            functions.Add(function, new FunctionSignature(parameters, returnType));
        }
    }

    private static CanonicalType[]? CanonicalizeParameters(
        IEnumerable<VarDecl> parameters,
        IReadOnlyDictionary<string, AggregateType> aggregates,
        IDictionary<TypeRef, CanonicalType> types,
        ICollection<Diagnostic> diagnostics,
        ISet<TypeRef> attempted)
    {
        var values = new List<CanonicalType>();
        var succeeded = true;
        foreach (var parameter in parameters)
        {
            var type = Canonicalize(parameter.Type, aggregates, types, diagnostics, attempted);
            if (type is null)
            {
                succeeded = false;
            }
            else
            {
                values.Add(type);
            }
        }

        return succeeded ? values.ToArray() : null;
    }

    private static CanonicalType? Canonicalize(
        TypeRef syntax,
        IReadOnlyDictionary<string, AggregateType> aggregates,
        IDictionary<TypeRef, CanonicalType> types,
        ICollection<Diagnostic> diagnostics,
        ISet<TypeRef> attempted)
    {
        if (!attempted.Add(syntax))
        {
            return types.TryGetValue(syntax, out var existing) ? existing : null;
        }

        if (TypeSemantics.TryCanonicalize(syntax, aggregates, out var type, out var error))
        {
            types[syntax] = type!;
            CanonicalizeChildren(syntax, aggregates, types, diagnostics, attempted);
            return type;
        }

        diagnostics.Add(new Diagnostic(
            "FUGE-TYPE-002",
            DiagnosticSeverity.Error,
            error!,
            syntax.Span));
        return null;
    }

    private static void CanonicalizeChildren(
        TypeRef syntax,
        IReadOnlyDictionary<string, AggregateType> aggregates,
        IDictionary<TypeRef, CanonicalType> types,
        ICollection<Diagnostic> diagnostics,
        ISet<TypeRef> attempted)
    {
        switch (syntax)
        {
            case ArrayTypeRef array:
                Canonicalize(array.ElementType, aggregates, types, diagnostics, attempted);
                break;
            case SliceTypeRef slice:
                Canonicalize(slice.ElementType, aggregates, types, diagnostics, attempted);
                break;
        }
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
