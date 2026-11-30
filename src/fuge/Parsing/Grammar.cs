namespace fuge.Parsing;

using static Parser;

// module        = nl? (decl nl)*
// decl          = struct-decl | union-decl | func-decl

// struct-decl   = 'struct' IDENT '{' nl? fields? nl? '}'
// union-decl    = 'union'  IDENT '{' nl? fields? nl? '}'
// fields        = typed-name (',' nl? typed-name)*
// typed-name    = IDENT ':' type


public static class Grammar
{
    private static TryParse<Unit> NewLine => Expect(TokenClass.NEWLINE).Select(_ => new Unit());


    private static TryParse<Unit> OpenCurlyBrace => Seq(Punct("{"), NewLine.Maybe(), (o, h) => o);
    private static TryParse<Unit> CloseCurlyBrace => Seq(NewLine.Maybe(), Punct("{"), (o, h) => o);

    private static TryParse<VarDecl> Field => Never<VarDecl>("field parsing not implemented");

    private static TryParse<IReadOnlyList<VarDecl>> Fields => Parser.InParenthesis(OpenCurlyBrace, Field.Many(), CloseCurlyBrace);

    private static TryParse<StructDecl> StructDecl => Parser.Seq(Keyword("struct"), Expect(TokenClass.IDENT), Fields, (s, i, fs) => new StructDecl(i, fs.ToArray()));
    private static TryParse<UnionDecl> UnionDecl => Never<UnionDecl>("union declaration not implemented");
    private static TryParse<FuncDecl> FuncDecl => Never<FuncDecl>("function declaration not implemented");

    private static TryParse<Decl> Decl => Alt<Decl>(
            StructDecl.Cast<StructDecl, Decl>(),
            UnionDecl.Cast<UnionDecl, Decl>(),
            FuncDecl.Cast<FuncDecl, Decl>()
        );




    public static TryParse<IReadOnlyList<Decl>> Module => Decl.Many();
}

