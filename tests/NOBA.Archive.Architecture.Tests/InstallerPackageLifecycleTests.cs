using Xunit;

namespace NOBA.Archive.Architecture.Tests;

/// <summary>DROP 08 L.2/L.5: keep sparse-package installation and removal machine-wide.</summary>
public sealed class InstallerPackageLifecycleTests
{
    [Fact]
    public void Registration_gates_policy_then_stages_external_location_before_provisioning()
    {
        var script = File.ReadAllText(InstallerScript("RegisterPackage.ps1"));

        Assert.Contains("Policies\\Microsoft\\Windows\\Appx", script, StringComparison.Ordinal);
        Assert.Contains("CurrentVersion\\AppModelUnlock", script, StringComparison.Ordinal);
        Assert.Contains("$policyTrusted -eq 1", script, StringComparison.Ordinal);
        Assert.Contains("exit 2", script, StringComparison.Ordinal);

        var stage = script.IndexOf(
            "Add-AppxPackage -Path $PackagePath -Stage -ExternalLocation $ExternalLocation",
            StringComparison.Ordinal);
        var provision = script.IndexOf(
            "Add-AppxProvisionedPackage -Online -PackagePath $PackagePath",
            StringComparison.Ordinal);

        Assert.True(stage >= 0, "registration must stage the package with its external content path");
        Assert.True(provision > stage, "provisioning must follow staging");
        Assert.DoesNotContain("Add-AppxPackage -Path $PackagePath -ExternalLocation", script, StringComparison.Ordinal);
    }

    [Fact]
    public void Registration_requires_the_bundled_shared_shellbridge_runtime_before_staging()
    {
        var script = File.ReadAllText(InstallerScript("RegisterPackage.ps1"));

        Assert.Contains("NOBA.Archive.ShellBridge.runtimeconfig.json", script, StringComparison.Ordinal);
        Assert.Contains("hostfxr.dll", script, StringComparison.Ordinal);
        Assert.Contains("shared\\Microsoft.NETCore.App", script, StringComparison.Ordinal);
        Assert.Contains("exit 3", script, StringComparison.Ordinal);
        Assert.DoesNotContain("dotnet.exe", script, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("--list-runtimes", script, StringComparison.Ordinal);
        var runtimeGate = script.IndexOf("sharedFrameworks", StringComparison.Ordinal);
        var stage = script.IndexOf("Add-AppxPackage -Path $PackagePath -Stage", StringComparison.Ordinal);
        Assert.True(runtimeGate >= 0 && stage > runtimeGate, "bundled runtime preflight must precede package staging");
    }
    [Fact]
    public void Core_msi_is_embedded_per_machine_and_registers_the_cli_discovery_contract()
    {
        var script = File.ReadAllText(InstallerScript("build-msi.ps1"));

        Assert.Contains("Scope=\"perMachine\"", script, StringComparison.Ordinal);
        Assert.Contains("UpgradeCode=", script, StringComparison.Ordinal);
        Assert.Contains("EmbedCab=\"yes\"", script, StringComparison.Ordinal);
        Assert.Contains("SOFTWARE\\NOBA\\Archive", script, StringComparison.Ordinal);
        Assert.Contains("Name=\"InstallPath\"", script, StringComparison.Ordinal);
        Assert.Contains("StartMenuNOBAArchive", script, StringComparison.Ordinal);
        Assert.Contains("Advertise=\"yes\"", script, StringComparison.Ordinal);
        Assert.Contains("WindowsInstaller.Installer", script, StringComparison.Ordinal);
        Assert.Contains("neutralLanguageFileIds", script, StringComparison.Ordinal);
        Assert.Contains("msi validate $OutputPath", script, StringComparison.Ordinal);
        Assert.Contains("includedFrameworks", script, StringComparison.Ordinal);
        Assert.Contains("Refusing to overwrite MSI", script, StringComparison.Ordinal);
        Assert.DoesNotContain("msiexec", script, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Core_msi_requires_the_bundled_hostfxr_and_shared_runtime_for_explorer()
    {
        var script = File.ReadAllText(InstallerScript("build-msi.ps1"));

        Assert.Contains("NOBA.Archive.ShellAdapter.dll", script, StringComparison.Ordinal);
        Assert.Contains("NOBA.Archive.ShellBridge.dll", script, StringComparison.Ordinal);
        Assert.Contains("NOBA.Archive.ShellBridge.runtimeconfig.json", script, StringComparison.Ordinal);
        Assert.Contains("hostfxr.dll", script, StringComparison.Ordinal);
        Assert.Contains("shared\\Microsoft.NETCore.App", script, StringComparison.Ordinal);
        Assert.Contains("bundled .NET 10 runtime", script, StringComparison.Ordinal);
        Assert.DoesNotContain("requires a signed sparse MSIX plus .NET 10", script, StringComparison.Ordinal);
    }
    [Fact]
    public void Unregistration_removes_provisioning_and_existing_all_user_registrations()
    {
        var script = File.ReadAllText(InstallerScript("UnregisterPackage.ps1"));

        Assert.Contains("Get-AppxProvisionedPackage -Online", script, StringComparison.Ordinal);
        Assert.Contains("Remove-AppxProvisionedPackage -Online -PackageName", script, StringComparison.Ordinal);
        Assert.Contains("Get-AppxPackage -AllUsers -Name $PackageName", script, StringComparison.Ordinal);
        Assert.Contains("Remove-AppxPackage -Package $package.PackageFullName -AllUsers", script, StringComparison.Ordinal);
        Assert.Contains("Test-Elevated", script, StringComparison.Ordinal);
    }

    private static string InstallerScript(string name)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "NOBA.Archive.sln")))
            {
                var path = Path.Combine(directory.FullName, "installer", name);
                Assert.True(File.Exists(path), $"{path} is missing");
                return path;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate the repository root.");
    }
}
