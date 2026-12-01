using System.Diagnostics;
using NOBA.Archive.Backends.SevenZip;
using NOBA.Archive.TestKit.Fixtures;
using Xunit;

namespace NOBA.Archive.Integration.Tests;

/// <summary>
/// Process-isolated mutation smoke coverage for the native 7Z/RAR parsers.
/// </summary>
/// <remarks>
/// Each input is a deterministic byte mutation of a tiny synthetic fixture and is opened by a fresh
/// CLI process. A native crash or hang therefore cannot take down the integration-test runner. This
/// is a bounded mutation gate, not a coverage-guided fuzzer or a replacement for sustained fuzzing.
/// </remarks>
public sealed class NativeArchiveMutationTests
{
    private const int DefaultMutationsPerFormat = 64;
    private const int NativeProcessTimeoutSeconds = 15;

    [Fact]
    public async Task Mutated_native_7z_and_rar_fixtures_fail_closed_in_isolated_processes()
    {
        if (SevenZipLibraryLocator.Locate() is null)
        {
            Assert.Skip(
                "The 7-Zip native library is not installed. Searched:" +
                Environment.NewLine + SevenZipLibraryLocator.DescribeSearch());
            return;
        }

        using var sandbox = new TempDirectory("NATIVE-MUTATION");
        var cli = LocateCliExecutable();
        var sevenZipSeed = await File.ReadAllBytesAsync(
            SevenZipFixtures.WritePlainSevenZip(sandbox.Combine("seed.7z")), TestContext.Token);
        var rarSeed = await File.ReadAllBytesAsync(
            RarFixtures.WritePlainRar(sandbox.Combine("seed.rar")), TestContext.Token);

        var configuredSeed = ReadOptionalInt("NOBA_NATIVE_MUTATION_SEED");
        await ExerciseMutationsAsync(
            cli,
            sandbox.Path,
            "7z",
            sevenZipSeed,
            seed: configuredSeed is { } seed7z ? seed7z ^ 7007 : 7007);
        await ExerciseMutationsAsync(
            cli,
            sandbox.Path,
            "rar",
            rarSeed,
            seed: configuredSeed is { } seedRar ? seedRar ^ 7004 : 7004);
    }

    private static async Task ExerciseMutationsAsync(
        string cli,
        string workDirectory,
        string extension,
        byte[] seedBytes,
        int seed)
    {
        var random = new Random(seed);
        var iterations = ReadIterationsPerFormat();
        for (var index = 0; index < iterations; index++)
        {
            TestContext.Token.ThrowIfCancellationRequested();
            var mutated = (byte[])seedBytes.Clone();
            var mutationCount = 1 + random.Next(3);
            for (var mutation = 0; mutation < mutationCount; mutation++)
            {
                var offset = random.Next(mutated.Length);
                mutated[offset] ^= (byte)random.Next(1, 256);
            }

            var path = Path.Combine(workDirectory, $"mutated-{extension}-{index:D3}.{extension}");
            await File.WriteAllBytesAsync(path, mutated, TestContext.Token);

            var start = new ProcessStartInfo
            {
                FileName = cli,
                WorkingDirectory = workDirectory,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            start.ArgumentList.Add("test");
            start.ArgumentList.Add(path);

            using var process = Process.Start(start)
                ?? throw new InvalidOperationException("Could not start an isolated native archive test process.");
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Token);
            // The in-process suite launches many fresh CLI runtimes in parallel; leave room for cold start under CI load.
            timeout.CancelAfter(TimeSpan.FromSeconds(NativeProcessTimeoutSeconds));
            try
            {
                await process.WaitForExitAsync(timeout.Token);
            }
            catch (OperationCanceledException) when (!TestContext.Token.IsCancellationRequested)
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync();
                Assert.Fail($"Native {extension.ToUpperInvariant()} mutation {index} exceeded the {NativeProcessTimeoutSeconds}-second process limit.");
            }
            finally
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                }
            }

            _ = await stdout;
            var errorText = await stderr;
            Assert.True(
                process.ExitCode is >= 0 and <= 10,
                $"Native {extension.ToUpperInvariant()} mutation {index} exited with abnormal process code {process.ExitCode}.");
            Assert.DoesNotContain("Unhandled exception", errorText, StringComparison.OrdinalIgnoreCase);
        }
    }

    private static int ReadIterationsPerFormat()
    {
        var value = Environment.GetEnvironmentVariable("NOBA_NATIVE_MUTATION_ITERATIONS");
        if (string.IsNullOrWhiteSpace(value))
        {
            return DefaultMutationsPerFormat;
        }

        if (!int.TryParse(value, out var iterations) || iterations is < DefaultMutationsPerFormat or > 4096)
        {
            throw new InvalidOperationException(
                $"NOBA_NATIVE_MUTATION_ITERATIONS must be from {DefaultMutationsPerFormat} through 4096.");
        }

        return iterations;
    }

    private static int? ReadOptionalInt(string name)
    {
        var value = Environment.GetEnvironmentVariable(name);
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return int.TryParse(value, out var seed)
            ? seed
            : throw new InvalidOperationException($"{name} must be a 32-bit integer.");
    }

    private static string LocateCliExecutable()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "NOBA.Archive.sln")))
        {
            root = root.Parent;
        }

        if (root is null)
        {
            throw new InvalidOperationException("Could not locate the repository root from the test output directory.");
        }

        var configuration = new DirectoryInfo(AppContext.BaseDirectory).Parent!.Name;
        var executable = OperatingSystem.IsWindows() ? "noba-ar.exe" : "noba-ar";
        var path = Path.Combine(root.FullName, "src", "NOBA.Archive.Cli", "bin", configuration, "net10.0", executable);
        return File.Exists(path)
            ? path
            : throw new FileNotFoundException("The CLI must be built before native mutation testing.", path);
    }
}
