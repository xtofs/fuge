# Fuge: C-Targeted IR Design Sketch

Nov 27, 2026 · @Christof

## Motivation

The aim is the most ergonomic interface for a frontend author, not the most powerful backend. For a frontend author, the costly parts of existing backends are building SSA, reimplementing the platform ABI (as clang does for LLVM), and linking a large backend library. C as a target avoids all three: it offers mutable variables, structs, the platform ABI, every target and a mature optimizer. That is why many compilers (Nim, Vala, Chicken Scheme, early C++) emit C.

Emitting C directly has two problems. Its undefined behavior is easy to trigger by accident, and checking generated C would mean parsing C, which is hard. So the frontend emits a small abstract IR instead. The IR is verified, then lowered to C that is UB-free by construction. The cost is accepted up front: what C can't express (guaranteed tail calls, precise GC roots, cheap exceptions) stays out of scope, and compilation runs at C compiler speed.

The project is called **Fuge**, German for the joint between two parts, as in the seam of masonry: here, the joint between frontend and backend. It also means fugue, where independent voices follow strict rules.

## Goals

The frontend emits a small, fully defined IR. A verifier checks it, and a trivial emitter lowers it to C that a stock C compiler (GCC, Clang) compiles. C is only a transport to the C compiler's code generator.

- **One construct, one C statement.** The emitter is a direct translation with no analysis.
- **No undefined behavior once verified.** Every program that passes the verifier lowers to C with defined behavior under the pinned compiler flags.
- **No SSA construction in the frontend.** Variables are mutable; the C compiler builds SSA.
- **No target knowledge in the frontend.** Struct layout, ABI and calling convention come from the platform C compiler.

**Non-goals for now:** exceptions and unwinding, precise GC roots, debug info beyond `#line`, custom calling conventions.

**Pinned compiler contract:** `-fwrapv -fno-strict-aliasing -fno-delete-null-pointer-checks`, GCC or Clang. Out-of-range unsigned-to-signed conversion is assumed modular, which both compilers define.

## Types

Integers carry a width but no sign; each operation states how it interprets its operands, as in LLVM.

| IR type                   | Generated C type                               | Notes                                                                                                                                                                                |
| ------------------------- | ---------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| `i1`                      | `uint8_t`                                      | Holds 0 or 1 only                                                                                                                                                                    |
| `i8`, `i16`, `i32`, `i64` | `uint8_t` … `uint64_t`                         | Signed ops cast at the point of use                                                                                                                                                  |
| `f32`, `f64`              | `float`, `double`                              | IEEE 754 assumed                                                                                                                                                                     |
| `ptr`                     | `uintptr_t`                                    | Opaque; raw, unchecked address arithmetic via elemaddr                                                                                                                               |
| `struct S { f: T, … }`    | `struct S { … }`                               | Nominal, as in C; platform C layout; fields may be structs, unions or fixed arrays                                                                                                   |
| `union U { f: T, … }`     | `union U { … }`                                | Untagged; nominal; size and alignment of the largest member, from the C compiler. Members are accessed by address (field), so reading a member other than the one written is defined |
| `[N x T]`                 | `T f[N]` as a field; wrapper struct as a value | Fixed length; layout only, no access instructions of its own                                                                                                                         |
| `slice T`                 | `struct { T *p; uint64_t n; }`                 | Pointer plus length; accessed only through bounds-checked instructions                                                                                                               |

There are no implicit conversions. Every change of type is an explicit instruction. Type declarations use one keyword (struct S, union U); there are no type aliases or anonymous aggregate types, since the frontend resolves aliases and C aggregate types are nominal anyway.

## Functions, variables and instructions

A function declares typed parameters, a return type and typed mutable locals. Locals may be assigned any number of times; the IR is not SSA. Instructions are three-address: operands are only variables or constants, so evaluation order never arises.

```plain
func name(p1: T1, p2: T2) -> R {
  var a: T, b: T
label:
  a = <op> <operands>
  ...
}
```

| Group              | Instructions                                                                                                                                 | Defined behavior                                                                                                                         |
| ------------------ | -------------------------------------------------------------------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------- |
| Move, constant     | `x = y`, `x = 42`                                                                                                                            | Types must match exactly                                                                                                                 |
| Integer arithmetic | `add sub mul`                                                                                                                                | Wraps modulo 2^width                                                                                                                     |
| Division           | `div.s div.u rem.s rem.u`                                                                                                                    | Traps on zero divisor and on MIN / -1                                                                                                    |
| Bitwise            | `and or xor not`                                                                                                                             | —                                                                                                                                        |
| Shifts             | `shl shr.s shr.u`                                                                                                                            | Count masked to width − 1                                                                                                                |
| Comparison         | `eq ne lt.s lt.u le.s le.u …` → `i1`                                                                                                         | —                                                                                                                                        |
| Integer conversion | `ext.s ext.u trunc`                                                                                                                          | Target width stated: `ext.s i64, v`                                                                                                      |
| Float arithmetic   | `fadd fsub fmul fdiv fneg`, `flt feq …`                                                                                                      | IEEE 754                                                                                                                                 |
| Float conversion   | `itof.s itof.u fext ftrunc`, `ftoi.s ftoi.u`                                                                                                 | Saturates; NaN → 0                                                                                                                       |
| Memory             | `load T, p`, `store T, p, v`                                                                                                                 | Via `memcpy`: no alignment or aliasing UB                                                                                                |
| Addresses          | `field p, S, f`, `elemaddr p, T, i`, `addr x`                                                                                                | Integer arithmetic on `uintptr_t`                                                                                                        |
| Slices             | `slice::make p, n`, `slice::of p, [N x T]`, `slice::ptr s`, `slice::len s`, `slice::sub s, lo, hi`, `elem::load s, i`, `elem::store s, i, v` | Index or range out of bounds traps; slice::make also traps if p is not aligned for T; element access through typed T \* keeps provenance |
| Calls              | `call f(args)`, `call::ind p(args) : sig`                                                                                                    | C calling convention                                                                                                                     |

Naming rule: a `.s` or `.u` suffix marks exactly the operations whose result depends on reading integers as signed or unsigned. Unsuffixed operations, such as `add`, `mul`, `shl`, `eq` and `trunc`, give the same bits either way. The dot is used for nothing else: fields are separate operands (field p, S, f), and related operations are grouped with a double colon (slice::len, elem::load, call::ind).

`addr x` is allowed only on locals declared `slot`, which keeps ordinary variables register-friendly (see open questions).

## Control flow

A function body is a sequence of labeled blocks. The first block is the entry. Every block ends in exactly one terminator, and control never falls through.

| Terminator                             | Generated C                                                  |
| -------------------------------------- | ------------------------------------------------------------ |
| `jmp L`                                | `goto L;`                                                    |
| `br c, L1, L2`                         | `if (c) goto L1; else goto L2;`                              |
| `switch v, Ldefault, [k1: L1, k2: L2]` | `switch (v) { case k1: goto L1; … default: goto Ldefault; }` |
| `ret` / `ret v`                        | `return;` / `return v;`                                      |
| `trap`                                 | `__builtin_trap();`                                          |

There is no `unreachable` terminator: in C it would lower to `__builtin_unreachable()`, which is UB if reached. Arbitrary gotos are allowed, so irreducible control flow needs no special handling.

## Worked example

Sum the `x` fields of an array of `n` points.

```plain
struct Point { x: i32, y: i32 }

func sum(p: ptr, n: i64) -> i64 {
  var i: i64, acc: i64, w: i64
  var c: i1, q: ptr, v: i32
entry:
  i = 0
  acc = 0
  jmp loop
loop:
  c = lt.s i, n
  br c, body, done
body:
  q = elemaddr p, Point, i  ; &p[i]
  q = field q, Point, x
  v = load i32, q
  w = ext.s i64, v
  acc = add acc, w          ; wraps
  i = add i, 1
  jmp loop
done:
  ret acc
}
```

Generated C:

```c
struct Point { uint32_t x; uint32_t y; };

uint64_t sum(uintptr_t p, uint64_t n) {
  uint64_t i, acc, w;
  uint8_t c;
  uintptr_t q;
  uint32_t v;
entry:
  i = 0;
  acc = 0;
  goto loop;
loop:
  c = (int64_t)i < (int64_t)n;
  if (c) goto body; else goto done;
body:
  q = p + i * sizeof(struct Point);
  q = q + offsetof(struct Point, x);
  memcpy(&v, (void *)q, sizeof v);
  w = (uint64_t)(int64_t)(int32_t)v;
  acc = acc + w;
  i = i + 1;
  goto loop;
done:
  return acc;
}
```

The C compiler's own SSA construction and optimizer turn `memcpy` into a plain load and the loop into the same code a hand-written C loop would produce.

## C lowering rules

Each rule removes one source of undefined behavior.

| C hazard                         | Lowering rule                                                                                  | Example                                                          |
| -------------------------------- | ---------------------------------------------------------------------------------------------- | ---------------------------------------------------------------- |
| Signed overflow                  | Store integers unsigned; cast to signed only to compare, shift or convert                      | `(int64_t)i < (int64_t)n`                                        |
| Integer promotion                | Do `i8`/`i16` arithmetic in `uint32_t`, then truncate                                          | `(uint16_t)((uint32_t)a * (uint32_t)b)`                          |
| Oversized shift                  | Mask the count                                                                                 | `a << (b & 31)`                                                  |
| Division by zero, MIN / -1       | Emit a check that traps                                                                        | `if (b == 0 \|\| (a == INT32_MIN && b == -1)) __builtin_trap();` |
| Unaligned or type-punned access  | All loads and stores through `memcpy`                                                          | `memcpy(&v, (void *)q, 4);`                                      |
| Out-of-bounds pointer arithmetic | Raw address arithmetic on `uintptr_t`; slice access uses typed `T *` only after a bounds check | `q = p + i * sizeof(struct Point);`                              |
| Float-to-int out of range        | Range check, saturate, NaN → 0                                                                 | Helper `ftoi_s_sat_i32(f)`                                       |
| Uninitialized read               | Rejected by the verifier                                                                       | —                                                                |
| Unsequenced side effects         | Impossible: one operation per statement                                                        | —                                                                |
| Jump past a declaration          | All locals declared at function top                                                            | —                                                                |

Identifiers are mangled to avoid C keywords and reserved names (leading underscore + capital, double underscore).

## Verifier rules

A program is valid only if all of these hold; errors report the source line.

1. **Names resolve.** Every type, field, function, label and variable referenced exists; names are unique in their scope.
2. **Exact typing.** Each operand's type matches what its instruction requires; the assigned variable's type matches the result type. No implicit conversions.
3. **Conversions are well-formed.** `ext.s`, `ext.u` and `fext` widen; `trunc` and `ftrunc` narrow; never to the same width.
4. **Block structure.** Every block ends in exactly one terminator, and no terminator appears mid-block.
5. **Definite assignment.** Every variable is assigned on all paths before use (forward dataflow over the CFG). Parameters count as assigned.
6. **Returns match.** `ret v` matches the declared return type; a function with a return type never reaches `ret` without a value.
7. **Calls match signatures.** Argument count and types match the callee; `call::ind` carries an explicit signature.
8. **Addresses only of slots.** `addr x` requires `x` declared `slot`.
9. **Constants fit.** Integer literals fit their type's width; `switch` case values are distinct.

Not checked, because it can't be in general: whether a `load` or `store` address is valid. That stays the frontend's responsibility, or the frontend inserts explicit bounds checks.

## Memory management

The IR imposes no memory management strategy. Memory is raw and accessed through `load` and `store`; stack memory comes from `slot`s, and heap memory from calls to external functions. Allocation is not an IR concept.

| Strategy                              | Supported             | How                                                                                                         |
| ------------------------------------- | --------------------- | ----------------------------------------------------------------------------------------------------------- |
| Manual (malloc/free, arenas, regions) | Yes                   | Ordinary calls into C or the frontend's runtime                                                             |
| Reference counting                    | Yes                   | Frontend emits increments and decrements; thread-safe counts need atomics; cycle collection is runtime code |
| Conservative tracing GC (e.g., Boehm) | Yes                   | Scans C stack, registers and heap; no IR support needed                                                     |
| Precise or moving tracing GC          | Only via shadow stack | Roots live in address-taken `slot`s linked into a per-thread chain the collector walks                      |
| Write/read barriers, safepoints       | Yes                   | Frontend-emitted code or runtime calls                                                                      |

The precise-GC limit comes from C, not from the IR: the C compiler keeps pointers in registers and temporaries the collector can't see, and C has no stack maps or statepoints. A shadow stack works, but every root access goes through memory, and the C optimizer can't keep roots in registers across calls.

## Grammar

The grammar has two levels, as in the C# and Java specifications. The lexical grammar turns characters into tokens. The syntactic grammar is written over tokens only, never characters.

Notation:

- `name = …` defines a rule; `|` alternation, `?` optional, `*` zero or more, `+` one or more, `( )` grouping.
- Lexical grammar: rules in `UPPER_CASE` define tokens. Rules marked `fragment` are helpers and produce no token. Quoted strings are character sequences.
- Syntactic grammar: rules in `lower-case`. Terminals are tokens only: an `UPPER_CASE` token class, or a quoted spelling. A quoted punctuator is that punctuator token; a quoted word is an IDENT or QNAME token with exactly that spelling, matched by the parser (a contextual keyword). Whitespace between tokens is implicit; `NEWLINE` is the only layout token and always appears explicitly.

### Lexical grammar

Tokens are formed by longest match. `WHITESPACE` and `COMMENT` are discarded; a comment does not consume the line break that ends it.

```plain
WHITESPACE  = (U+0020 | U+0009)+
COMMENT     = ";" (any character except U+000A)*
NEWLINE     = U+000A | U+000D U+000A

IDENT       = name
QNAME       = name ("::" name ("." ("s" | "u"))? | "." ("s" | "u"))
INT         = "-"? digits | "0x" hexdigit+
FLOAT       = "-"? digits "." digits (("e" | "E") ("+" | "-")? digits)?
PUNCTUATOR  = "{" | "}" | "(" | ")" | "[" | "]" | "," | ":" | "=" | "->"

fragment name     = (letter | "_") (letter | digit | "_")*
fragment digits   = digit+
fragment letter   = "A".."Z" | "a".."z"
fragment digit    = "0".."9"
fragment hexdigit = digit | "A".."F" | "a".."f"
```

No word is reserved. The lexer classifies words by shape only: a plain name is an `IDENT`, and a name with `::` or a `.s`/`.u` suffix is a `QNAME`. Keywords and opcodes are contextual: the parser matches a token's class and its spelling. So `lt.s` and `slice::len` are each one token, `lt . s` is not valid, and the dot inside `FLOAT` is part of the number, not a suffix. A `QNAME` is never a name; names are always `IDENT`s.

Keywords (all contextual):

| Category             | Spellings                                                                                                                                                                                                                  |
| -------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Declarations         | `struct` `union` `func` `var` `slot`                                                                                                                                                                                       |
| Types                | `i1` `i8` `i16` `i32` `i64` `f32` `f64` `ptr` `slice`                                                                                                                                                                      |
| Binary operations    | `add` `sub` `mul` `div.s` `div.u` `rem.s` `rem.u` `and` `or` `xor` `shl` `shr.s` `shr.u` `eq` `ne` `lt.s` `lt.u` `le.s` `le.u` `gt.s` `gt.u` `ge.s` `ge.u` `fadd` `fsub` `fmul` `fdiv` `feq` `fne` `flt` `fle` `fgt` `fge` |
| Unary operations     | `not` `fneg`                                                                                                                                                                                                               |
| Conversions          | `ext.s` `ext.u` `trunc` `itof.s` `itof.u` `fext` `ftrunc` `ftoi.s` `ftoi.u`                                                                                                                                                |
| Memory and addresses | `load` `store` `field` `elemaddr` `addr`                                                                                                                                                                                   |
| Slices               | `slice::make` `slice::of` `slice::ptr` `slice::len` `slice::sub` `elem::load` `elem::store`                                                                                                                                |
| Calls                | `call` `call::ind`                                                                                                                                                                                                         |
| Terminators          | `jmp` `br` `switch` `ret` `trap`                                                                                                                                                                                           |

### Syntactic grammar

```plain
module        = nl? (decl nl)*
decl          = struct-decl | union-decl | func-decl

struct-decl   = 'struct' IDENT '{' nl? fields? nl? '}'
union-decl    = 'union'  IDENT '{' nl? fields? nl? '}'
fields        = typed-name (',' nl? typed-name)*
typed-name    = IDENT ':' type

type          = 'i1' | 'i8' | 'i16' | 'i32' | 'i64' | 'f32' | 'f64' | 'ptr'
              | IDENT                         ; a struct or union name (see below)
              | array-type
              | 'slice' type
array-type    = '[' INT 'x' type ']'

func-decl     = 'func' IDENT '(' params? ')' ('->' type)? '{' nl local* block+ '}'
params        = typed-name (',' typed-name)*
local         = ('var' | 'slot') typed-name (',' typed-name)* nl
block         = IDENT ':' nl (instr nl)* terminator nl

instr         = IDENT '=' rhs | effect
rhs           = operand
              | unary-op operand
              | binary-op operand ',' operand
              | conversion-op type ',' operand
              | 'load' type ',' operand
              | 'field' operand ',' IDENT ',' IDENT
              | 'elemaddr' operand ',' type ',' operand
              | 'addr' IDENT
              | 'slice::make' operand ',' operand
              | 'slice::of' operand ',' array-type
              | 'slice::ptr' operand
              | 'slice::len' operand
              | 'slice::sub' operand ',' operand ',' operand
              | 'elem::load' operand ',' operand
              | call
effect        = 'store' type ',' operand ',' operand
              | 'elem::store' operand ',' operand ',' operand
              | call
call          = 'call' IDENT '(' args? ')'
              | 'call::ind' operand '(' args? ')' ':' signature
args          = operand (',' operand)*
signature     = '(' (type (',' type)*)? ')' ('->' type)?
operand       = IDENT | INT | FLOAT

terminator    = 'jmp' IDENT
              | 'br' operand ',' IDENT ',' IDENT
              | 'switch' operand ',' IDENT ',' '[' (case (',' case)*)? ']'
              | 'ret' operand?
              | 'trap'
case          = INT ':' IDENT

unary-op      = 'not' | 'fneg'
binary-op     = 'add' | 'sub' | 'mul' | 'div.s' | 'div.u' | 'rem.s' | 'rem.u'
              | 'and' | 'or' | 'xor' | 'shl' | 'shr.s' | 'shr.u'
              | 'eq' | 'ne' | 'lt.s' | 'lt.u' | 'le.s' | 'le.u'
              | 'gt.s' | 'gt.u' | 'ge.s' | 'ge.u'
              | 'fadd' | 'fsub' | 'fmul' | 'fdiv'
              | 'feq' | 'fne' | 'flt' | 'fle' | 'fgt' | 'fge'
conversion-op = 'ext.s' | 'ext.u' | 'trunc' | 'itof.s' | 'itof.u'
              | 'fext' | 'ftrunc' | 'ftoi.s' | 'ftoi.u'

nl            = NEWLINE+
```

The grammar is LL(2): an instruction starts either with `IDENT '='` or with a keyword; the second token decides, because a keyword-led line never has = or : in second position. Types, scoping and the other verifier rules are not part of the grammar.

Because keywords are contextual, any keyword spelling is also a valid name: a field `x`, a variable `load`, a label `ret`. The one exception is `type`, where a built-in type name and a struct or union name would collide, so a struct or union may not be declared with a built-in type name (`i1` … `i64`, `f32`, `f64`, `ptr`, `slice`).

Not yet covered, pending open questions: external declarations, globals and constant data, and attributes.

## Open questions

1. **Pointer arithmetic and arrays.** _Decided:_ three parts, of which only slices are a layer; they are built on raw pointers, while fixed arrays are an independent layout type. (a) Raw: `ptr` with unchecked `elemaddr` (formerly `index`), lowered to `uintptr_t` arithmetic. (b) Layout: fixed arrays `[N x T]` in struct fields, globals and slots. (c) Checked: `slice T` with bounds-checked `elem::load` and `elem::store`, lowered to typed `T *` access so the C optimizer keeps provenance. See the Types and instruction tables. Refinement during resolution: checked access is a load or store, not an address, because an address would lower back to `uintptr_t` and lose the provenance benefit. Constant-index checks on arrays come from `slice::of`, whose length N is a constant the C compiler folds.
2. **Address-taken locals.** Keep the `slot` declaration, or allow `addr` on any variable and let the C compiler sort it out?
3. **Tail calls.** Add `tailcall`, lowered to a call marked `musttail` where supported and rejected by the verifier elsewhere?
4. **Structs as values.** Allow struct-typed variables and copies (lowered to C struct assignment)? Needed to pass structs by value to C functions.
5. **Globals and constant data, including string literals.** _Proposed resolution:_ read-only constants are byte arrays defined with a byte initializer, e.g. `const hello: [5 x i8] = bytes "Hello"`, lowered to `static const uint8_t hello[5] = {0x48, 0x65, 0x6c, 0x6c, 0x6f};`. This avoids C string-literal hazards: greedy `\x` escapes, the implicit NUL, and literal length limits. NUL termination is opt-in: a frontend passing a constant to C as `const char *` writes the trailing zero itself. Strings themselves are frontend representations built on pointers or slices. Still open: whether the emitter may merge identical constants (C gives distinct objects distinct addresses), and syntax for mutable globals and initializers of other types.
6. **Atomics and volatile.** Map to C11 `<stdatomic.h>` with explicit orderings, or leave out for now?
7. **Varargs.** _Decided:_ left out. The IR neither calls nor defines variadic functions. A frontend that needs a variadic C API (`printf`, `open`, `ioctl`) wraps it in its C shim behind a fixed signature and declares the wrapper as an ordinary extern. Formatting and string interpolation stay the frontend's own code, ending in a non-variadic call such as `write`.
8. **Text syntax details.** Line-oriented form as sketched, plus an attribute escape (`{key = value}`) for metadata such as source locations lowered to `#line`.
9. **Tagged sums.** With `union`, a tagged sum is ordinary frontend code: `struct Shape { tag: i32, v: ShapeUnion }`, dispatched with `switch` on the tag. Should the IR also offer a checked tagged-sum type, where the emitter enforces the tag check on every variant access? Like slices, it would be an optional layer on top of the primitives. Caveat: it imposes a tag representation, and languages that use niche optimization, NaN-boxing or pointer tagging want to choose their own, so the unchecked `union` stays available.
10. **External declarations.** Syntax for declaring external functions and globals (malloc, free, a GC or RC runtime), emitted as C prototypes. Every memory strategy depends on this.
11. **GC roots.** Add a `gcroot` declaration on locals so the emitter generates shadow-stack frame linking, instead of each frontend hand-rolling it? Like slices and checked sums, an optional layer; it would fix one frame layout and chain protocol for the runtime.

## Appendix A: Slice example

Count the occurrences of a byte in a string held as a slice, then call that function on a sub-slice that skips the first byte.

```plain
func count(s: slice i8, ch: i8) -> i64 {
  var n: i64, i: i64, k: i64
  var c: i1, b: i8
entry:
  n = slice::len s
  i = 0
  k = 0
  jmp loop
loop:
  c = lt.u i, n
  br c, body, done
body:
  b = elem::load s, i       ; traps if i >= len
  c = eq b, ch
  br c, hit, next
hit:
  k = add k, 1
  jmp next
next:
  i = add i, 1
  jmp loop
done:
  ret k
}

func count_after_first(p: ptr, len: i64, ch: i8) -> i64 {
  var s: slice i8, t: slice i8, r: i64
entry:
  s = slice::make p, len
  t = slice::sub s, 1, len  ; traps unless 1 <= len <= s.len
  r = call count(t, ch)
  ret r
}
```

Generated C:

```c
struct slice_i8 { uint8_t *p; uint64_t n; };

uint64_t count(struct slice_i8 s, uint8_t ch) {
  uint64_t n, i, k;
  uint8_t c, b;
entry:
  n = s.n;
  i = 0;
  k = 0;
  goto loop;
loop:
  c = i < n;
  if (c) goto body; else goto done;
body:
  if (i >= s.n) __builtin_trap();
  memcpy(&b, &s.p[i], sizeof b);
  c = b == ch;
  if (c) goto hit; else goto next;
hit:
  k = k + 1;
  goto next;
next:
  i = i + 1;
  goto loop;
done:
  return k;
}

uint64_t count_after_first(uintptr_t p, uint64_t len, uint8_t ch) {
  struct slice_i8 s, t;
  uint64_t r;
entry:
  s.p = (uint8_t *)p;
  s.n = len;
  if (1 > len || len > s.n) __builtin_trap();
  t.p = s.p + 1;
  t.n = len - 1;
  r = count(t, ch);
  return r;
}
```

Notes:

- The emitter names one C struct per slice element type (`slice_i8`), so slices can cross function boundaries. Passing them by value relies on C struct passing, which ties into open question 4 (structs as values).
- `elem::load` indexes through the typed `uint8_t *`, so the C optimizer sees the pointer's provenance. The bounds check repeats the loop guard (`i < n`, where `n == s.n`), and the C compiler can remove it.
- `slice::sub` checks before it computes `s.p + 1`, so the pointer arithmetic is in bounds by construction.
- Finding: `slice::make` must also check alignment. Converting a `ptr` to a `T *` that isn't aligned for `T` is UB in C, so for element types with alignment above 1, `slice::make` has to trap when `p % _Alignof(T) != 0`. For `i8` the check is trivially true.
