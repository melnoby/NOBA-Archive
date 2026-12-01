using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using NOBA.Archive.Backends.SevenZip;
using NOBA.Archive.TestKit.Fixtures;
using Xunit;

namespace NOBA.Archive.Integration.Tests;

public sealed class SevenZipLibraryIntegrityVerifierTests
{
    [Fact]
    public void Matching_library_hash_is_verified()
    {
        using var sandbox = new TempDirectory("7zip-manifest-match");
        var libraryPath = sandbox.Combine("7z.dll");
        var manifestPath = sandbox.Combine("native-manifest.json");
        var library = new byte[] { 1, 2, 3, 4, 5 };
        File.WriteAllBytes(libraryPath, library);
        WriteManifest(manifestPath, Architecture.X64, Convert.ToHexString(SHA256.HashData(library)));

        Assert.Null(SevenZipLibraryIntegrityVerifier.Verify(libraryPath, manifestPath, Architecture.X64));
    }

    [Fact]
    public void Mismatched_library_hash_returns_a_warning_without_disabling_the_provider()
    {
        using var sandbox = new TempDirectory("7zip-manifest-mismatch");
        var libraryPath = sandbox.Combine("7z.dll");
        var manifestPath = sandbox.Combine("native-manifest.json");
        File.WriteAllBytes(libraryPath, [1, 2, 3]);
        WriteManifest(manifestPath, Architecture.X64, new string('0', 64));

        var warning = SevenZipLibraryIntegrityVerifier.Verify(libraryPath, manifestPath, Architecture.X64);

        Assert.NotNull(warning);
        Assert.Contains("does not match", warning);
    }

    [Fact]
    public void Missing_manifest_is_reported()
    {
        using var sandbox = new TempDirectory("7zip-manifest-missing");
        var libraryPath = sandbox.Combine("7z.dll");
        File.WriteAllBytes(libraryPath, [1, 2, 3]);

        var warning = SevenZipLibraryIntegrityVerifier.Verify(
            libraryPath,
            sandbox.Combine("missing.json"),
            Architecture.X64);

        Assert.NotNull(warning);
        Assert.Contains("manifest is missing", warning);
    }

    private static void WriteManifest(string path, Architecture architecture, string hash)
    {
        var manifest = new
        {
            schemaVersion = 1,
            binaries = new[]
            {
                new
                {
                    architecture = architecture.ToString().ToLowerInvariant(),
                    sha256 = hash,
                },
            },
        };
        File.WriteAllText(path, JsonSerializer.Serialize(manifest));
    }
}
