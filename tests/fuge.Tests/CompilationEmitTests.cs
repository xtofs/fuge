namespace fuge.Tests;

using fuge.Parsing;

public sealed class CompilationEmitTests
{
    [Fact]
    public void EmitToFileWritesGeneratedCAndCreatesDirectory()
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
                    "pointer-example.fuge")));
        var root = Path.Combine(Path.GetTempPath(), $"fuge-emit-{Guid.NewGuid():N}");
        var outputPath = Path.Combine(root, "generated", "pointer-example.c");

        try
        {
            var result = Assert.IsType<Success<string>>(
                compilation.EmitToFile(outputPath).Value);

            Assert.Equal(Path.GetFullPath(outputPath), result.Value);
            Assert.True(File.Exists(outputPath));
            Assert.Equal(
                Assert.IsType<Success<string>>(compilation.C.Value).Value,
                File.ReadAllText(outputPath));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public void EmitToFileDoesNotCreateOutputOnDiagnostics()
    {
        var compilation = new Compilation(
            new Source(
                "invalid.fuge",
                """
                func invalid() -> i32 {
                  var value: i32
                entry:
                  ret value
                }
                """));
        var outputPath = Path.Combine(
            Path.GetTempPath(),
            $"fuge-emit-{Guid.NewGuid():N}.c");

        var failure = Assert.IsType<Failure<Diagnostics>>(
            compilation.EmitToFile(outputPath).Value);

        Assert.NotEmpty(failure.Value.Items);
        Assert.False(File.Exists(outputPath));
    }
}
