namespace fuge.Tests;

using System.Diagnostics;
using fuge.Parsing;

public sealed class CCompilerIntegrationTests
{
    [Fact]
    public void CompilationCompileObjectUsesPipelineAndCreatesObject()
    {
        var compiler = FindCompiler();
        if (compiler is null)
        {
            return;
        }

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
        var objectPath = Path.Combine(
            Path.GetTempPath(),
            $"fuge-object-{Guid.NewGuid():N}.o");

        try
        {
            var success = Assert.IsType<Success<ObjectCompilationResult>>(
                compilation.CompileToObject(
                    objectPath,
                    new CompilerOptions { Executable = compiler }).Value);

            Assert.Equal(0, success.Value.ExitCode);
            Assert.Equal(objectPath, success.Value.ObjectPath);
            Assert.True(File.Exists(objectPath));
        }
        finally
        {
            File.Delete(objectPath);
        }
    }

    [Theory]
    [InlineData("pointer-example.fuge")]
    [InlineData("slice-example.fuge")]
    public async Task VerifiedExamplesCompileAsC11(string fileName)
    {
        var compiler = FindCompiler();
        if (compiler is null)
        {
            return;
        }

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
                    fileName)));
        var generated = Assert.IsType<Success<string>>(compilation.C.Value).Value;
        var directory = Path.Combine(
            Path.GetTempPath(),
            $"fuge-compiler-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var sourcePath = Path.Combine(directory, "generated.c");
        var objectPath = Path.Combine(directory, "generated.o");

        try
        {
            File.WriteAllText(sourcePath, generated);
            var startInfo = new ProcessStartInfo
            {
                FileName = compiler,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };
            startInfo.ArgumentList.Add("-std=c11");
            startInfo.ArgumentList.Add("-Wall");
            startInfo.ArgumentList.Add("-Wextra");
            startInfo.ArgumentList.Add("-Werror");
            startInfo.ArgumentList.Add("-Wno-unused-label");
            startInfo.ArgumentList.Add("-c");
            startInfo.ArgumentList.Add(sourcePath);
            startInfo.ArgumentList.Add("-o");
            startInfo.ArgumentList.Add(objectPath);

            using var process = Process.Start(startInfo)!;
            var standardOutput = process.StandardOutput.ReadToEndAsync();
            var standardError = process.StandardError.ReadToEndAsync();
            process.WaitForExit();

            Assert.True(
                process.ExitCode == 0,
                $"{await standardOutput}{await standardError}");
            Assert.True(File.Exists(objectPath));
        }
        finally
        {
            File.Delete(sourcePath);
            File.Delete(objectPath);
            Directory.Delete(directory);
        }
    }

    private static string? FindCompiler()
    {
        foreach (var candidate in new[]
        {
            Environment.GetEnvironmentVariable("FUGE_CC"),
            Environment.GetEnvironmentVariable("CC"),
            "cc",
        }.Where(candidate => candidate is not null))
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = candidate,
                UseShellExecute = false,
                RedirectStandardError = true,
                RedirectStandardOutput = true,
            };
            startInfo.ArgumentList.Add("--version");

            try
            {
                using var process = Process.Start(startInfo);
                if (process is not null)
                {
                    process.WaitForExit();
                    if (process.ExitCode == 0)
                    {
                        return candidate;
                    }
                }
            }
            catch (System.ComponentModel.Win32Exception)
            {
                // Try the next configured compiler.
            }
        }

        return null;
    }
}
