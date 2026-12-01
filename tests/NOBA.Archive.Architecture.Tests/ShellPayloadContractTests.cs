using System.Text.RegularExpressions;
using System.Buffers.Binary;
using NOBA.Archive.Core.Actions;
using Xunit;

namespace NOBA.Archive.Architecture.Tests;

/// <summary>
/// The payload contract: what the build produces must be what the register script demands.
/// </summary>
/// <remarks>
/// <para>
/// <b>Two scripts and a C++ file all name the same files, and none of them can check the others.</b>
/// <c>build-shell-payload.ps1</c> produces a directory, <c>modern-menu-register.ps1</c> refuses one
/// that is incomplete, and <c>ClrHost.cpp</c> loads the bridge from beside the adapter. A name typed
/// differently in any of the three produces a menu that draws and activates nothing, on a machine,
/// with nothing in any log. So the names live in <see cref="ShellPackageManifest"/> and this refuses
/// to let the copies drift - the same arrangement <c>Guids.h</c> has for the CLSID.
/// </para>
/// <para>
/// <b>What this cannot prove.</b> That MSVC compiles the adapter, that the bridge publishes, or that
/// the payload works. All three need Windows. What it proves is that the pieces agree about what
/// they are called and where they go, which is the part that has silently disagreed before.
/// </para>
/// </remarks>
public sealed class ShellPayloadContractTests
{
    private const string BuildScript = "build-shell-payload.ps1";
    private const string RegisterScript = "modern-menu-register.ps1";

    /// <summary>
    /// The directory both scripts default to. A build that writes somewhere the register script does
    /// not look is a payload nobody can find.
    /// </summary>
    private const string DefaultPayload = @"artifacts\app";

    [Fact]
    public void The_build_script_and_the_register_script_name_the_same_payload_directory()
    {
        var build = Read(BuildScript);
        var register = Read(RegisterScript);

        Assert.Contains(DefaultPayload, build);
        Assert.Contains(DefaultPayload, register);
    }

    [Fact]
    public void The_external_location_contains_the_executable_named_by_the_sparse_manifest()
    {
        const string appExecutable = "NOBA.Archive.App.exe";
        var manifest = File.ReadAllText(Path.Combine(RepoRoot(), "packaging", "sparse", "AppxManifest.xml"));
        var build = Read(BuildScript);
        var register = Read(RegisterScript);

        Assert.Contains($"Executable=\"{appExecutable}\"", manifest);
        Assert.Contains(appExecutable, build);
        Assert.Contains(appExecutable, register);
        Assert.Contains("dotnet publish $AppProject", build);
    }

    /// <summary>
    /// Both scripts must name both required DLLs, spelled as
    /// <see cref="ShellPackageManifest"/> spells them.
    /// </summary>
    [Theory]
    [InlineData(BuildScript)]
    [InlineData(RegisterScript)]
    public void The_script_names_both_required_libraries(string script)
    {
        var code = Read(script);

        Assert.Contains(ShellPackageManifest.AdapterLibrary, code);
        Assert.Contains(ShellPackageManifest.BridgeLibrary, code);
    }


    /// <summary>
    /// The manifest's COM class Path and the payload's adapter are the same file. If they were not,
    /// the package would register a class pointing at a file the payload does not contain.
    /// </summary>
    [Fact]
    public void The_manifest_points_at_the_library_the_build_produces()
    {
        var manifest = ShellPackageManifest.Generate(
            new ShellPackageIdentity("CN=NOBA-DEV-ONLY", "0.5.0.0", "NOBA Archive", "NOBA"));

        Assert.Contains(ShellPackageManifest.AdapterLibrary, manifest);
        Assert.Contains(ShellPackageManifest.AdapterLibrary, Read(BuildScript));
    }

    /// <summary>
    /// <c>ClrHost.cpp</c> resolves the bridge and its runtimeconfig relative to the adapter's own
    /// module directory. "Beside" is literal, and the build has to honour it.
    /// </summary>
    [Fact]
    public void The_adapter_loads_the_bridge_the_build_puts_beside_it()
    {
        var clrHost = File.ReadAllText(Path.Combine(RepoRoot(), "src", "NOBA.Archive.ShellAdapter", "ClrHost.cpp"));

        Assert.Contains(ShellPackageManifest.BridgeLibrary, clrHost);
        Assert.Contains("NOBA.Archive.ShellBridge.runtimeconfig.json", clrHost);

        // And the build must verify that file exists, because hostfxr is handed it by name.
        Assert.Contains("runtimeconfig.json", Read(BuildScript));
    }

    [Fact]
    public void The_shell_bridge_runtime_is_bundled_and_hostfxr_is_loaded_from_the_payload()
    {
        var build = Read(BuildScript);
        var host = File.ReadAllText(Path.Combine(RepoRoot(), "src", "NOBA.Archive.ShellAdapter", "ClrHost.cpp"));

        Assert.Contains("dotnet publish $BridgeProject", build, StringComparison.Ordinal);
        Assert.Contains("--self-contained false", build, StringComparison.Ordinal);
        Assert.Contains("-r win-x64", build, StringComparison.Ordinal);
        Assert.Contains("includedFrameworks", build, StringComparison.Ordinal);
        Assert.Contains("hostfxr.dll", build, StringComparison.Ordinal);
        Assert.Contains("hostfxrPath.c_str()", host, StringComparison.Ordinal);
        Assert.Contains("directory.c_str()", host, StringComparison.Ordinal);
        Assert.Contains("hostfxr_smoke.cpp", build, StringComparison.Ordinal);
        Assert.Contains("bundled ShellBridge runtime loaded and queried through app-local hostfxr", build, StringComparison.Ordinal);
        Assert.Contains("shared\\Microsoft.NETCore.App", build, StringComparison.Ordinal);
    }

    /// <summary>
    /// The build fails when either required DLL is absent, rather than producing a directory the
    /// register script will reject later with less context.
    /// </summary>
    [Fact]
    public void The_build_fails_clearly_when_a_required_library_is_missing()
    {
        var code = Read(BuildScript);
        var register = Read(RegisterScript);

        Assert.Contains("the payload is missing", code);
        Assert.Contains("exit 1", code);
    }

    [Fact]
    public void The_release_payload_copies_and_requires_managed_dependency_notices()
    {
        var build = Read(BuildScript);
        var noticeBuilder = Read("copy-third-party-notices.ps1");
        var sbomBuilder = Read("generate-sbom.ps1");
        var register = Read(RegisterScript);
        var msi = File.ReadAllText(Path.Combine(RepoRoot(), "installer", "build-msi.ps1"));

        Assert.Contains("copy-third-party-notices.ps1", build, StringComparison.Ordinal);
        Assert.Contains("ThirdPartyNotices.md", build, StringComparison.Ordinal);
        Assert.Contains("generate-sbom.ps1", build, StringComparison.Ordinal);
        Assert.Contains("building third-party notices failed: $($_.Exception.Message)", build, StringComparison.Ordinal);
        Assert.Contains("SBOM generation failed: $($_.Exception.Message)", build, StringComparison.Ordinal);
        Assert.DoesNotContain("building third-party notices failed ($LASTEXITCODE)", build, StringComparison.Ordinal);
        Assert.DoesNotContain("SBOM generation failed ($LASTEXITCODE)", build, StringComparison.Ordinal);
        Assert.Contains("bom.cdx.json", build, StringComparison.Ordinal);
        Assert.Contains("CycloneDX", sbomBuilder, StringComparison.Ordinal);
        Assert.Contains("bomFormat", sbomBuilder, StringComparison.Ordinal);
        Assert.Contains("$rootDependencyNames", sbomBuilder, StringComparison.Ordinal);
        Assert.Contains("One or more SBOM components are not reachable", sbomBuilder, StringComparison.Ordinal);
        Assert.Contains("$licenseEntry = @{ expression = $expression }", sbomBuilder, StringComparison.Ordinal);
        Assert.Contains("NOBA.Archive.App.deps.json", noticeBuilder, StringComparison.Ordinal);
        Assert.Contains("Microsoft.NETCore.App.Runtime.win-x64", noticeBuilder, StringComparison.Ordinal);
        Assert.Contains("ThirdPartyNotices.md", register, StringComparison.Ordinal);
        Assert.Contains("bom.cdx.json", register, StringComparison.Ordinal);
        Assert.Contains("ThirdPartyNotices.md", msi, StringComparison.Ordinal);
        Assert.Contains("bom.cdx.json", msi, StringComparison.Ordinal);
    }

    [Fact]
    public void The_disposable_payload_smoke_uses_synthetic_samples_and_checks_extracted_hashes()
    {
        var smoke = Read("smoke-payload.ps1");

        Assert.Contains("NOBA-Archive-smoke-", smoke, StringComparison.Ordinal);
        Assert.Contains("'zip', '7z', 'tar'", smoke, StringComparison.Ordinal);
        Assert.Contains("'gzip'", smoke, StringComparison.Ordinal);
        Assert.Contains("ملاحظة عربية.txt", smoke, StringComparison.Ordinal);
        Assert.Contains("Get-FileHash", smoke, StringComparison.Ordinal);
        Assert.Contains("Remove-Item -LiteralPath $resolvedSampleRoot -Recurse -Force", smoke, StringComparison.Ordinal);
        Assert.DoesNotContain("User's archives", smoke, StringComparison.Ordinal);
    }

    [Fact]
    public void The_payload_carries_the_7zip_license_notice_and_native_manifest()
    {
        var code = Read(BuildScript);
        var register = Read(RegisterScript);

        Assert.Contains("LICENSE-7zip.txt", code);
        Assert.Contains("native-manifest.json", code);
        Assert.Contains("native\\LICENSE-7zip.txt", code);
        Assert.Contains("installer\\native-manifest.json", code);
        Assert.Contains("7-Zip license notice and native binary manifest copied into the payload", code);
        Assert.Contains("ConvertFrom-Json", code);
        Assert.Contains("architecture -eq 'x64'", code);
        Assert.Contains("FileVersionInfo", code);
        Assert.Contains("Get-FileHash", code);
        Assert.Contains("does not match the x64 native manifest", code);
        Assert.Contains("'7z.dll'", register);
        Assert.Contains("'LICENSE-7zip.txt'", register);
        Assert.Contains("'native-manifest.json'", register);
    }

    // ---------------------------------------------------------------------------------------------
    // What the build must NOT do
    // ---------------------------------------------------------------------------------------------

    /// <summary>
    /// A build step that could register, sign or trust would make "I only built it" untrue, and the
    /// operator would have no way to know from the command they typed.
    /// </summary>
    [Theory]
    [InlineData("Add-AppxPackage")]
    [InlineData("Remove-AppxPackage")]
    [InlineData("New-SelfSignedCertificate")]
    [InlineData("signtool")]
    [InlineData("makeappx")]
    [InlineData("Set-ItemProperty")]
    [InlineData("New-ItemProperty")]
    [InlineData("X509Store")]
    public void The_build_script_does_not_deploy_sign_trust_or_touch_the_registry(string forbidden)
    {
        var code = StripComments(Read(BuildScript));

        Assert.False(
            code.Contains(forbidden, StringComparison.OrdinalIgnoreCase),
            $"{BuildScript} contains '{forbidden}'. It builds and verifies; it deploys nothing.");
    }

    /// <summary>The gate is a separate decision, run by a person who chose to run it.</summary>
    [Fact]
    public void The_build_script_does_not_run_the_gate()
    {
        var code = StripComments(Read(BuildScript));

        Assert.False(
            code.Contains("modern-menu-gate.ps1", StringComparison.OrdinalIgnoreCase),
            "the build must not run the gate");
    }

    /// <summary>
    /// The classic surface is not Phase 5's business, and this script has no reason to name its
    /// registration script at all.
    /// </summary>
    [Fact]
    public void The_build_script_does_not_touch_the_classic_registration_script()
    {
        Assert.False(
            Read(BuildScript).Contains("shell-register.ps1", StringComparison.Ordinal),
            "shell-register.ps1 is surface B and stays untouched");
    }

    // ---------------------------------------------------------------------------------------------
    // Determinism and the toolchain
    // ---------------------------------------------------------------------------------------------

    /// <summary>
    /// Without <c>/Brepro</c> every build of identical sources produces different bytes, and "did the
    /// payload change?" stops being answerable by hash - which is the only question the reported
    /// hashes exist to answer.
    /// </summary>
    [Fact]
    public void The_native_project_builds_without_a_timestamp()
    {
        var vcxproj = File.ReadAllText(
            Path.Combine(RepoRoot(), "src", "NOBA.Archive.ShellAdapter", "NOBA.Archive.ShellAdapter.vcxproj"));

        // Once for the compiler, once for the linker: the object files and the PE header each carry
        // their own timestamp.
        //
        // Counted inside <AdditionalOptions> rather than across the file. The first version counted
        // raw occurrences and found four - because the comments EXPLAINING /Brepro contain the word.
        // A rule that counts its own documentation is the same defect as a rule that matches
        // LoadLibraryExW, and this project has now produced it three times.
        var passed = Regex.Matches(vcxproj, @"<AdditionalOptions>([^<]*)</AdditionalOptions>")
            .Select(m => m.Groups[1].Value)
            .Count(v => v.Contains("/Brepro", StringComparison.Ordinal));

        Assert.Equal(2, passed);
    }

    /// <summary>The managed half of the same property.</summary>
    [Fact]
    public void The_managed_build_is_deterministic()
    {
        Assert.Contains("ContinuousIntegrationBuild=true", Read(BuildScript));
    }

    /// <summary>
    /// The installable payload uses the same NuGet package dependencies as a shipping build. The
    /// offline test switch substitutes a framework reference and is not a release configuration.
    /// </summary>
    [Fact]
    public void The_payload_uses_shipping_package_dependencies()
    {
        var code = StripComments(Read(BuildScript));

        Assert.Contains("dotnet publish $BridgeProject", code);
        Assert.Contains("dotnet publish $CliProject", code);
        Assert.False(code.Contains("NobaOfflineBuild=true", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("-r win-x64 --self-contained true", code);
        Assert.Contains("includedFrameworks", code);
    }

    /// <summary>
    /// MSVC is located through <c>vswhere</c> with the same component id the toolchain verification
    /// asked for. A plain PowerShell prompt is not a developer prompt and <c>cl.exe</c> is not on its
    /// PATH, so a build that assumed otherwise would fail for a reason that reads as missing tooling.
    /// </summary>
    [Fact]
    public void The_build_locates_msvc_the_way_the_verification_did()
    {
        var code = Read(BuildScript);

        Assert.Contains("vswhere.exe", code);
        Assert.Contains("Microsoft.VisualStudio.Component.VC.Tools.x86.x64", code);
        Assert.Contains("vcvars64.bat", code);
    }

    /// <summary>
    /// A toolchain difference is recorded, never fatal. A patch bump is not a reason to refuse to
    /// build, but it IS a variable in anything measured afterwards.
    /// </summary>
    [Fact]
    public void A_toolchain_difference_is_reported_rather_than_fatal()
    {
        var code = Read(BuildScript);

        Assert.Contains("14.44.35207", code);
        Assert.Contains("10.0.26100.0", code);
        Assert.Contains("Recorded, not fatal", code);
    }

    /// <summary>
    /// Windows PowerShell 5.1 decodes a BOM-less file as the machine's ANSI codepage; bytes
    /// 0x91-0x94 are quote characters there and silently open strings (DELTA section 13).
    /// </summary>
    [Fact]
    public void The_build_script_survives_windows_powershell_5_1()
    {
        var bytes = File.ReadAllBytes(ScriptPath(BuildScript));

        var hasBom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
        var nonAscii = bytes.Count(b => b > 0x7F);

        Assert.True(
            hasBom || nonAscii == 0,
            $"{BuildScript} has {nonAscii} non-ASCII byte(s) and no BOM; 5.1 will not parse it.");
    }

    /// <summary>
    /// The reason the command-line host is in the payload at all, recorded where somebody changing
    /// the build will read it: <c>Invoke</c> resolves the launch plan's executable relative to the
    /// adapter's directory.
    /// </summary>
    [Fact]
    public void The_build_publishes_the_host_that_invoke_starts()
    {
        var code = Read(BuildScript);

        Assert.Contains(ShellPackageManifest.CommandLineHost, code);
    }

    [Theory]
    [InlineData("Square44x44Logo.png", 44)]
    [InlineData("Square150x150Logo.png", 150)]
    [InlineData("StoreLogo.png", 50)]
    public void Sparse_manifest_logos_are_real_png_assets_in_the_package_and_external_payload(string name, int size)
    {
        var path = Path.Combine(RepoRoot(), "packaging", "sparse", "Assets", name);
        Assert.True(File.Exists(path), $"{path} is missing");

        var bytes = File.ReadAllBytes(path);
        Assert.True(bytes.Length >= 24, $"{name} is not a complete PNG");
        Assert.Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, bytes[..8]);
        Assert.Equal(size, BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16, 4)));
        Assert.Equal(size, BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20, 4)));

        var build = Read(BuildScript);
        var register = Read(RegisterScript);
        Assert.Contains("packaging\\sparse\\Assets", build, StringComparison.Ordinal);
        Assert.Contains("payloadAssets", build, StringComparison.Ordinal);
        Assert.Contains(name, register, StringComparison.Ordinal);
        Assert.Contains("Assets\\$logo", register, StringComparison.Ordinal);
    }

    private static string Read(string script) => File.ReadAllText(ScriptPath(script));

    private static string StripComments(string source)
    {
        source = Regex.Replace(source, @"<#.*?#>", string.Empty, RegexOptions.Singleline);
        source = Regex.Replace(source, @"^\s*#.*$", string.Empty, RegexOptions.Multiline);
        return source;
    }

    private static string ScriptPath(string name)
    {
        var path = Path.Combine(RepoRoot(), "scripts", name);
        Assert.True(File.Exists(path), $"{path} is missing");
        return path;
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "NOBA.Archive.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        Assert.Fail("repository root not found above the test output directory");
        return string.Empty;
    }
}
