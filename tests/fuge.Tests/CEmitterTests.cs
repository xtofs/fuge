namespace fuge.Tests;

using fuge.Parsing;

public sealed class CEmitterTests
{
    [Fact]
    public void EmitsResolvedPointerExample()
    {
        var source = Source.FromFile(
            Path.Combine(AppContext.BaseDirectory, "TestData", "pointer-example.fuge"));
        var compilation = new Compilation(source);

        var success = Assert.IsType<Success<string>>(compilation.C.Value);
        var c = success.Value;

        Assert.Contains("// Verification completed before emission.", c);
        Assert.DoesNotContain("not guaranteed to be UB-safe", c);
        Assert.Contains("#include <stdint.h>", c);
        Assert.Contains("struct fuge_Point", c);
        Assert.Contains("uint64_t fuge_sum(uintptr_t fuge_p, uint64_t fuge_n)", c);
        Assert.Contains("fuge_c = ((int64_t)fuge_i < (int64_t)fuge_n);", c);
        Assert.Contains("fuge_q = fuge_p + fuge_i * sizeof(struct fuge_Point);", c);
        Assert.Contains("offsetof(struct fuge_Point, fuge_x)", c);
        Assert.Contains("memcpy(&fuge_v, (void *)fuge_q, sizeof(uint32_t));", c);
        Assert.Contains("if (fuge_c) goto fuge_body; else goto fuge_done;", c);
        Assert.Contains("return fuge_acc;", c);
    }

    [Fact]
    public void CStageDoesNotRunOnResolutionFailure()
    {
        var compilation = new Compilation(
            new Source(
                "invalid.fuge",
                """
                func invalid() {
                entry:
                  missing = 0
                  ret
                }
                """));

        var failure = Assert.IsType<Failure<Diagnostics>>(compilation.C.Value);

        Assert.Contains(failure.Value.Items, diagnostic => diagnostic.Code == "FUGE-RESOLVE-007");
    }

    [Fact]
    public void EmitsSliceRepresentationAndOperations()
    {
        var compilation = new Compilation(
            Source.FromFile(
                Path.Combine(
                    AppContext.BaseDirectory,
                    "..",
                    "..",
                    "..",
                    "..",
                    "..",
                    "examples",
                    "slice-example.fuge")));

        var generated = Assert.IsType<Success<string>>(compilation.C.Value).Value;

        Assert.Contains("struct fuge_slice_i8 {", generated);
        Assert.Contains("uint8_t *p;", generated);
        Assert.Contains("struct fuge_slice_i8 fuge_s;", generated);
        Assert.Contains("fuge_n = fuge_s.n;", generated);
        Assert.Contains("if (fuge_i >= fuge_s.n) __builtin_trap();", generated);
        Assert.Contains("if (fuge_p % _Alignof(uint8_t) != 0) __builtin_trap();", generated);
        Assert.Contains("fuge_s = (struct fuge_slice_i8){ (uint8_t *)fuge_p, fuge_len };", generated);
        Assert.Contains("if (1 > fuge_len || fuge_len > fuge_s.n) __builtin_trap();", generated);
        Assert.Contains("fuge_t = (struct fuge_slice_i8){ fuge_s.p + 1, fuge_len - 1 };", generated);
    }

    [Fact]
    public void EmitsAllRemainingSliceOperations()
    {
        var compilation = new Compilation(
            new Source(
                "slice-operations.fuge",
                """
                func update(p: ptr) -> i8 {
                  var slice: slice i8, value: i8
                entry:
                  slice = slice::of p, [4 x i8]
                  p = slice::ptr slice
                  elem::store slice, 0, 7
                  value = elem::load slice, 0
                  ret value
                }
                """));

        var generated = Assert.IsType<Success<string>>(compilation.C.Value).Value;

        Assert.Contains("fuge_slice = (struct fuge_slice_i8){ (uint8_t *)fuge_p, 4 };", generated);
        Assert.Contains("fuge_p = (uintptr_t)fuge_slice.p;", generated);
        Assert.Contains("if (0 >= fuge_slice.n) __builtin_trap();", generated);
        Assert.Contains("memcpy(&fuge_slice.p[0], &(uint8_t){ 7 }, sizeof(uint8_t));", generated);
        Assert.Contains("memcpy(&fuge_value, &fuge_slice.p[0], sizeof(uint8_t));", generated);
    }
}
