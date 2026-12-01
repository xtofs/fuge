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
}
