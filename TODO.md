# verifier work as eight ordered tasks

[x] Add source locations — preserve line/column from tokens on AST nodes and references so every verifier diagnostic can point to source.
[x] Define the diagnostics contract — model multiple diagnostics and a clear Result<VerifiedModule, Diagnostics> success/failure shape.
[x] Define canonical type semantics — structural type identity plus exact signatures for every instruction category, conversion, address operation, slice operation, and call.
[x] Implement the resolution pass — module/function scopes, duplicate checks, types, fields, parameters, locals, labels, and calls.
[x] Implement CFG analysis — block validation, successor construction, definite assignment, and return-path checks.
[x] Implement instruction validation — operands, assignments, constants, conversions, addr/slots, fields, calls, memory, slices, and switches.

[x] Compose Verify — run passes, aggregate diagnostics, and populate VerifiedModule.Resolved through a corrected resolution API.
[x] Add verifier regression coverage — focused positive and negative cases for each documented verifier rule, plus end-to-end valid fixtures.

## Remaining verifier acceptance work

[x] Make lexing diagnostic-aware — emit `ERROR` tokens for invalid runs, collect `FUGE-LEX-*` diagnostics, and propagate them through parsing, verification, C emission, and object compilation.
[ ] Organize verifier fixtures under `tests/fuge.Tests/Verification/TestData/valid` and `TestData/invalid`, with one named fixture per verifier rule and failure mode.
[ ] Complete exhaustive operation verification coverage — one valid and one invalid case for every operation in `OperationSemantics.Signatures`.
[ ] Add integer fit-boundary coverage — minimum, maximum, and adjacent out-of-range values for `i1`, `i8`, `i16`, `i32`, and `i64`.
[ ] Add CLI acceptance tests — `parse`, `types`, `resolve`, `emit`, and `compile`, including non-zero exit behavior when diagnostics prevent emission or compilation.
[ ] Add generated C golden snapshots for meaningful valid fixtures, then compile the snapshots with the pinned flags and `-Wall -Wextra -Werror`.
[x] Run the final runtime acceptance suite: build, tests, valid-fixture C generation/compilation, `git diff --check`, and `main == origin/main`.

## C lowering

[ ] Add symbol-aware C name mangling — allocate collision-free C identifiers by symbol kind and scope, retain stable external names where required, avoid C reserved identifiers, and cover namespace collisions and keyword cases with emitter and C compiler regression tests.
