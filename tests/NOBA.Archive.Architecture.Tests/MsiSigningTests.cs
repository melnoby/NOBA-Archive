using Xunit;

namespace NOBA.Archive.Architecture.Tests;

/// <summary>Keep MSI signing reproducible and prevent an unsigned/invalid file reaching the final path.</summary>
public sealed class MsiSigningTests
{
    [Fact]
    public void Signer_requires_an_exact_valid_user_code_signing_certificate()
    {
        var code = File.ReadAllText(ScriptPath());

        Assert.Contains("CertificateThumbprint", code, StringComparison.Ordinal);
        Assert.Contains("CurrentUser", code, StringComparison.Ordinal);
        Assert.Contains("HasPrivateKey", code, StringComparison.Ordinal);
        Assert.Contains("codeSigningOid", code, StringComparison.Ordinal);
        Assert.Contains("NotAfter", code, StringComparison.Ordinal);
    }

    [Fact]
    public void Signer_preserves_source_and_publishes_only_after_signature_verification()
    {
        var code = File.ReadAllText(ScriptPath());

        Assert.Contains("Refusing to sign the input MSI in place", code, StringComparison.Ordinal);
        Assert.Contains("Refusing to overwrite existing output", code, StringComparison.Ordinal);
        Assert.Contains("File]::Copy($InputPath, $temporaryPath)", code, StringComparison.Ordinal);
        Assert.Contains("signTool sign /fd SHA256 /sha1", code, StringComparison.Ordinal);
        var verify = code.IndexOf("signTool verify /pa /v", StringComparison.Ordinal);
        var publish = code.IndexOf("File]::Move($temporaryPath, $OutputPath)", StringComparison.Ordinal);
        Assert.True(publish > verify, "the output path must only appear after signature verification");
        Assert.Contains("File]::Delete($temporaryPath)", code, StringComparison.Ordinal);
    }

    [Fact]
    public void Signer_never_runs_the_installer_or_changes_system_trust()
    {
        var code = File.ReadAllText(ScriptPath());

        Assert.DoesNotContain("msiexec", code, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Add-AppxPackage", code, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Import-Certificate", code, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Set-ItemProperty", code, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("The installer was NOT run", code, StringComparison.Ordinal);
    }

    private static string ScriptPath()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "NOBA.Archive.sln")))
            {
                var path = Path.Combine(directory.FullName, "scripts", "sign-msi.ps1");
                Assert.True(File.Exists(path), $"{path} is missing");
                return path;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate the repository root.");
    }
}