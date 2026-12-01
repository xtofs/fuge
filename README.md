# Fuge

Fuge is an experimental compiler intermediate representation designed for
frontends that target C.

Rather than requiring a frontend to build SSA, reproduce a platform ABI, or
link a large compiler backend, Fuge uses C as the final transport to the native
code generator. A small, fully defined IR is verified first, then lowered
directly to C using one-construct-to-one-statement rules intended to avoid
undefined behavior.

See [DESIGN.md](DESIGN.md) for the complete rationale, syntax, lowering rules,
worked examples, and open questions.

## Design goals

- No SSA construction in the frontend; variables are mutable and the C
  compiler performs SSA construction and optimization.
- No target knowledge in the frontend; C determines struct layout, ABI, and
  calling convention.
- No implicit conversions; integer, floating-point, pointer, aggregate, array,
  and slice types are explicit.
- Small three-address instructions and labeled control-flow blocks.
- Verification before C lowering for name resolution, exact typing, definite
  assignment, control-flow, and return rules.
- Direct C lowering that avoids undefined behavior under the pinned compiler
  contract described in the design document.

## Current status

The repository currently implements:

- tokenization with precise character spans and line indexing;
- parsing into a source-spanned AST;
- structured diagnostics;
- canonical type analysis and operation signatures;
- module/function name resolution;
- control-flow and definite-assignment analysis;
- exact instruction, conversion, call, memory, slice, and constant validation;
- verified C emission for supported primitive/pointer control-flow examples; and
- `Compilation` as the lazy pipeline entry point.

The C emitter runs only after verification succeeds. Slice semantics are
verified, but C lowering remains complete only for primitive/pointer
control-flow examples.

## Repository layout

```text
src/
  fuge.core/  Parsing, AST, diagnostics, and verification pipeline
  fuge/       Command-line tool
tests/
  fuge.Tests/ Tests and parser fixtures
examples/     Fuge source examples
```

## Build and test

```bash
dotnet build fuge.slnx
dotnet test fuge.slnx
```

## CLI

The CLI currently exposes the completed pipeline stages:

```bash
dotnet run --project src/fuge -- lex examples/pointer-example.fuge
dotnet run --project src/fuge -- parse examples/pointer-example.fuge
dotnet run --project src/fuge -- types examples/pointer-example.fuge
dotnet run --project src/fuge -- resolve examples/pointer-example.fuge
dotnet run --project src/fuge -- emit examples/pointer-example.fuge
dotnet run --project src/fuge -- compile examples/pointer-example.fuge fuge-example.o
```

`compile` uses `FUGE_CC`, then `CC`, then `cc`, and passes the pinned compiler
flags from [DESIGN.md](DESIGN.md).

## Language sketch

```fuge
struct Point { x: i32, y: i32 }

func sum(p: ptr, n: i64) -> i64 {
  var i: i64, value: i32
entry:
  i = 0
  value = load i32, p
  ret i
}
```

The language, C lowering strategy, verifier rules, and unresolved design
questions are documented in [DESIGN.md](DESIGN.md).

## License

Fuge is available under the [MIT License](LICENSE).
