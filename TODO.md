# verifier work as eight ordered tasks

[x] Add source locations — preserve line/column from tokens on AST nodes and references so every verifier diagnostic can point to source.
[x] Define the diagnostics contract — model multiple diagnostics and a clear Result<VerifiedModule, Diagnostics> success/failure shape.
[x] Define canonical type semantics — structural type identity plus exact signatures for every instruction category, conversion, address operation, slice operation, and call.
[ ] Implement the resolution pass — module/function scopes, duplicate checks, types, fields, parameters, locals, labels, and calls.
[ ] Implement CFG analysis — block validation, successor construction, definite assignment, and return-path checks.
[ ] Implement instruction validation — operands, assignments, constants, conversions, addr/slots, fields, calls, memory, slices, and switches.

[ ] Compose Verify — run passes, aggregate diagnostics, and populate VerifiedModule.Resolved through a corrected resolution API.
[ ] Add verifier regression coverage — focused positive and negative cases for each documented verifier rule, plus end-to-end valid fixtures.
