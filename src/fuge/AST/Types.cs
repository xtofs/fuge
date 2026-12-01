namespace fuge.AST;

using fuge.Parsing;

public closed record TypeRef : Node
{
    public override string NodeLabel => GetType().Name;
    public override IReadOnlyList<Node> Children => [];
}

public record PrimitiveTypeRef : TypeRef
{
    private PrimitiveTypeRef(string name) => Name = name;


    public override string NodeLabel => $"PrimitiveTypeRef {Name}";

#pragma warning disable IDE1006 // Naming Styles
    public static PrimitiveTypeRef i1 => new PrimitiveTypeRef("i1");

    public static PrimitiveTypeRef i8 => new PrimitiveTypeRef("i8");
    public static PrimitiveTypeRef i16 => new PrimitiveTypeRef("i16");
    public static PrimitiveTypeRef i32 => new PrimitiveTypeRef("i32");
    public static PrimitiveTypeRef i64 => new PrimitiveTypeRef("i64");
    public static PrimitiveTypeRef f32 => new PrimitiveTypeRef("f32");
    public static PrimitiveTypeRef f64 => new PrimitiveTypeRef("f64");
    public static PrimitiveTypeRef ptr => new PrimitiveTypeRef("ptr");

    public string Name { get; }
#pragma warning restore IDE1006 // Naming Styles
}

public sealed record NamedTypeRef(string Name) : TypeRef
{
    public override string NodeLabel => $"NamedTypeRef {Name}";
}
public record ArrayTypeRef(int Length, TypeRef ElementType) : TypeRef
{
    public override IReadOnlyList<Node> Children => [ElementType];
}

public record SliceTypeRef(TypeRef ElementType) : TypeRef
{
    public override IReadOnlyList<Node> Children => [ElementType];
}

