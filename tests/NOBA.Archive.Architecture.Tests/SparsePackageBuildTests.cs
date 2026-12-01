using Xunit;

namespace NOBA.Archive.Architecture.Tests;

/// <summary>Keep the sparse-package build path separate from AppX registration and machine policy.</summary>
public sealed class SparsePackageBuildTests
{
    [Fact]
    public void Builder_requires_an_exact_user_certificate_and_never_overwrites_a_package()
    {
        var code = File.ReadAllText(ScriptPath());

        Assert.Contains("CertificateThumbprint", code, StringComparison.Ordinal);
        Assert.Contains("CurrentUser", code, StringComparison.Ordinal);
        Assert.Contains("HasPrivateKey", code, StringComparison.Ordinal);
        Assert.Contains("codeSigningOid", code, StringComparison.Ordinal);
        Assert.Contains("Refusing to overwrite existing package", code, StringComparison.Ordinal);
        Assert.Contains("NotAfter", code, StringComparison.Ordinal);
    }

    [Fact]
    public void Builder_generates_manifest_from_the_product_and_checks_the_publisher()
    {
        var code = File.ReadAllText(ScriptPath());

        Assert.Contains("PackageVersion = '0.5.0.0'", code, StringComparison.Ordinal);
        Assert.Contains("PackageVersion must have four numeric components", code, StringComparison.Ordinal);
        Assert.Contains("appx-manifest --publisher $certificate.Subject --package-version $PackageVersion", code, StringComparison.Ordinal);
        Assert.Contains("Generated sparse manifest publisher", code, StringComparison.Ordinal);
        Assert.Contains("AllowExternalContent", code, StringComparison.Ordinal);
        Assert.Contains("Square44x44Logo.png", code, StringComparison.Ordinal);
        Assert.Contains("Square150x150Logo.png", code, StringComparison.Ordinal);
        Assert.Contains("StoreLogo.png", code, StringComparison.Ordinal);
    }

    [Fact]
    public void Builder_rejects_a_shell_payload_without_its_local_hostfxr_and_shared_runtime()
    {
        var code = File.ReadAllText(ScriptPath());

        Assert.Contains("NOBA.Archive.ShellBridge.runtimeconfig.json", code, StringComparison.Ordinal);
        Assert.Contains("hostfxr.dll", code, StringComparison.Ordinal);
        Assert.Contains("shared\\Microsoft.NETCore.App", code, StringComparison.Ordinal);
        Assert.Contains("payload-local shared runtime", code, StringComparison.Ordinal);
    }

    [Fact]
    public void Builder_signs_and_verifies_but_never_registers_or_installs_the_package()
    {
        var code = File.ReadAllText(ScriptPath());

        Assert.Contains("MakeAppx pack /d $stagePath /p $temporaryPackagePath /nv", code, StringComparison.Ordinal);
        Assert.Contains("external payload, not inside this sparse package", code, StringComparison.Ordinal);
        Assert.Contains("SignTool sign /fd SHA256 /sha1", code, StringComparison.Ordinal);
        Assert.Contains("SignTool verify /pa /v", code, StringComparison.Ordinal);
        var verify = code.IndexOf("SignTool verify /pa /v", StringComparison.Ordinal);
        var publish = code.IndexOf("File]::Move($temporaryPackagePath, $OutputPath)", StringComparison.Ordinal);
        Assert.True(publish > verify, "the final path must only appear after signature verification");
        Assert.Contains("File]::Delete($temporaryPackagePath)", code, StringComparison.Ordinal);
        Assert.DoesNotContain("Add-AppxPackage", code, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Add-AppxProvisionedPackage", code, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Set-ItemProperty", code, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("no AppX registration, installation", code, StringComparison.Ordinal);
    }

    private static string ScriptPath()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "NOBA.Archive.sln")))
            {
                var path = Path.Combine(directory.FullName, "scripts", "build-sparse-package.ps1");
                Assert.True(File.Exists(path), $"{path} is missing");
                return path;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate the repository root.");
    }
}
