# Try the current NOBA Archive build

The latest Windows x64 evaluation payload was rebuilt on 2026-12-01 at `artifacts/app-v4-20261201-commit-candidate/` with the approved NOBA purple identity, bundled third-party notices, and a CycloneDX SBOM. It is suitable for isolated evaluation, not production deployment; its source BuildStamp still needs to be bumped before the payload is used as a release candidate. Earlier live checks on 2026-11-22 opened the app at 1426×746, opened and tested a synthetic ZIP with nested and Arabic-name files, and visually checked the Operations page in Light theme. Those checks do not constitute full acceptance of the current source.

## Start the desktop app

The latest portable payload is in `artifacts/app-v4-20261201-commit-candidate/`. Open the folder and run `NOBA.Archive.App.exe`. Keep the complete folder together. It includes the self-contained WinUI app and CLI, the native 7-Zip library, the ShellBridge runtime, and the official title-bar icon. Browse and Create screens use the approved purple palette; the Browse toolbar keeps archive actions and search on separate rows to avoid clipping at narrower widths.

Supported workflows include opening ZIP, 7Z, TAR, GZIP, and RAR; creating ZIP, 7Z, TAR, and GZIP; and extracting and testing supported archives. RAR remains read-only.

## Run a safe CLI smoke test

These commands use a synthetic sample under the current user's temporary directory:

~~~powershell
$payload = (Resolve-Path '.\artifacts\app-v4-20261123-final-review').Path
$cli = Join-Path $payload 'noba-ar.exe'
$ErrorActionPreference = 'Stop'
$root = Join-Path $env:TEMP ('NOBA-Archive-demo-' + [guid]::NewGuid().ToString('N'))
$sourceDir = Join-Path $root 'input'
New-Item -ItemType Directory -Force -Path (Join-Path $sourceDir 'nested') | Out-Null
[IO.File]::WriteAllText((Join-Path $sourceDir 'ملاحظة عربية.txt'), 'Sample text')
[IO.File]::WriteAllText((Join-Path $sourceDir 'nested\readme.txt'), 'Nested sample')
[IO.File]::WriteAllBytes((Join-Path $sourceDir 'empty.bin'), [byte[]]@())

& $cli version
& $cli formats
foreach ($format in @('zip', '7z', 'tar')) {
    $archive = Join-Path $root "demo.$format"
    & $cli create $archive $sourceDir --format $format --level 9
    if ($LASTEXITCODE -ne 0) { throw "create $format failed" }
    & $cli test $archive
    if ($LASTEXITCODE -ne 0) { throw "test $format failed" }
    & $cli list $archive
    if ($LASTEXITCODE -ne 0) { throw "list $format failed" }
    $destination = Join-Path $root "out-$format"
    & $cli extract $archive -o $destination
    if ($LASTEXITCODE -ne 0) { throw "extract $format failed" }
    foreach ($relative in @('ملاحظة عربية.txt', 'nested\readme.txt', 'empty.bin')) {
        $original = (Get-FileHash (Join-Path $sourceDir $relative) -Algorithm SHA256).Hash
        $extracted = (Get-FileHash (Join-Path $destination (Join-Path 'input' $relative)) -Algorithm SHA256).Hash
        if ($original -ne $extracted) { throw "SHA-256 mismatch for $format / $relative" }
    }
}
$gzipArchive = Join-Path $root 'readme.gz'
$gzipSource = Join-Path $sourceDir 'nested\readme.txt'
& $cli create $gzipArchive $gzipSource --format gzip
if ($LASTEXITCODE -ne 0) { throw 'create gzip failed' }
& $cli test $gzipArchive
if ($LASTEXITCODE -ne 0) { throw 'test gzip failed' }
& $cli list $gzipArchive
if ($LASTEXITCODE -ne 0) { throw 'list gzip failed' }
$gzipOutput = Join-Path $root 'out-gzip'
& $cli extract $gzipArchive -o $gzipOutput
if ($LASTEXITCODE -ne 0) { throw 'extract gzip failed' }
$original = (Get-FileHash $gzipSource -Algorithm SHA256).Hash
$gzipFiles = @(Get-ChildItem -LiteralPath $gzipOutput -File)
if ($gzipFiles.Count -ne 1) { throw 'Expected exactly one extracted GZIP file' }
$extracted = (Get-FileHash $gzipFiles[0].FullName -Algorithm SHA256).Hash
if ($original -ne $extracted) { throw 'SHA-256 mismatch for GZIP' }
~~~

The 2026-11-22 synthetic smoke run completed ZIP, 7Z, and TAR create/test/list/extract with Arabic, nested, and empty entries; all extracted file hashes matched. GZIP create/test/list/extract also passed, and its extracted file hash matched. This was repeated against the current MSI administrative image; all four workflows passed there too. The smoke helper uses generated files under the user's temporary directory and removes only its GUID-named directory. The MSI was extracted, not installed system-wide. The 2026-11-13 payload was run read-only against the designated RAR sample folder: six archives passed integrity testing and one non-archive/invalid input was refused; names and contents were suppressed.

## Current candidate and evidence

- Build stamp: `2026-11-22-v4-shell-bundled-runtime`.
- Latest saved Windows Release validation: 1,065 tests across 12 suites; 0 failures, errors, or skips; all 18 phases passed; WinUI x64 Release build had 0 warnings and 0 errors. Transcript: `artifacts/r13-windows-validation-20261123-065525.txt`.
- Latest portable x64 evaluation payload: `artifacts/app-v4-20261201-commit-candidate/` (736 files), rebuilt on 2026-12-01 from the source now at commit `a3d1e5f`. It includes GUI, CLI, ShellBridge, ShellAdapter, app-local `hostfxr.dll` and .NET runtime, native library and manifest, third-party notices, and CycloneDX SBOM. Native argument round trips and bundled hostfxr/ShellBridge query passed. Its build stamp is still `2026-11-22-v4-shell-bundled-runtime`; rebuild after bumping `BuildStamp` before using it as the current release candidate.
- Explorer hosting smoke: a native probe loaded the app-local hostfxr, initialized the payload-local .NET 10 runtime, ran ShellBridge warmup, and queried the real menu builder successfully; no machine-wide .NET runtime or AppX registration was used.
- Current-source unsigned x64 MSI: `artifacts/noba-archive-0.1.0-x64-v4-final-unsigned.msi` (75,841,536 bytes; SHA-256 `F8732FC2C862A7C1EAB19172D56F5ED0D02A10D77E1D7C99A0A2661D0CA8EE89`). The build now normalizes MSI language metadata for WinUI/MUI resources and automatically passes all WiX ICE validation rules.
- Current-source DEV-signed x64 MSI: `artifacts/noba-archive-0.1.0-x64-v4-final-dev-signed.msi` (75,702,272 bytes; SHA-256 `73F918C003BEF7F731DAD18BA24FADAE41AA25D8843132EB7769936E2A153147`). SignTool verification passed with zero warnings/errors. The self-signed certificate is `CN=NOBA-DEV-ONLY`; this is for controlled evaluation only and the MSI was not installed.
- MSI administrative image: `artifacts/msi-admin-image-v4-final/PFiles64/NOBA Archive/` (736 files). Every relative path and SHA-256 matches the portable payload. The ZIP/7Z/TAR/GZIP synthetic smoke passed on this extracted image too. Extraction was administrative-image authoring only; the product was not installed.
- Current-source DEV-signed sparse Explorer MSIX: `artifacts/noba-archive-sparse-v4-0.5.2.0-r13-verified-dev.msix` (44,060 bytes; SHA-256 `EBD2E6B8A9E3E12AE5FB2CC9F5C68012FEF192734C1F0993F64D89B69D8C618A`). SignTool verification passed with zero warnings/errors. It was not registered or installed; this does not prove Explorer integration on this machine.
- The CLI now refuses malformed package versions (including nonnumeric components and values above 65535) without emitting an invalid manifest. Core and CLI contract tests cover these boundaries.
- Latest portable smoke: the 2026-12-01 evaluation payload passed ZIP, 7Z, TAR, and GZIP create/test/list/extract; Arabic names, nested paths, and empty-file contents were verified by SHA-256. The run completed successfully, but its console transcript was not saved as a separate artifact. Live ZIP Test reported 2 entries tested and no checksum errors. The Operations card now uses active light/dark design tokens and updates when the app theme changes.
- SBOM validation: official CycloneDX 1.6 schema PASS; 10 components, 8 direct dependencies, all 11 references (product root plus components) reachable. The SBOM extracted from MSI is byte-identical to the payload SBOM. Report: `artifacts/sbom-schema-validation-20261122.txt`.

## Build a development-signed MSI

The core MSI can be signed as a separate copy without changing the unsigned source file or running the installer. The current source MSI above was signed and verified with the local development certificate; it is self-signed and is **not** suitable for public release. A production release must use the organization’s production code-signing certificate.

~~~powershell
$cert = Get-ChildItem Cert:\CurrentUser\My |
    Where-Object { $_.Subject -eq 'CN=NOBA-DEV-ONLY' -and $_.HasPrivateKey } |
    Sort-Object NotAfter -Descending |
    Select-Object -First 1
if (-not $cert) { throw 'Create the development certificate first' }
.\scripts\sign-msi.ps1 `
    -InputPath .\artifacts\noba-archive-0.1.0-x64-v4-final-unsigned.msi `
    -CertificateThumbprint $cert.Thumbprint `
    -OutputPath .\artifacts\noba-archive-0.1.0-x64-v4-final-dev-signed.msi
~~~

The script preserves the source MSI, signs a temporary copy, verifies the signature, then publishes the new file. It never runs the installer or changes certificate stores or Windows policy. The current DEV-signed MSI above verifies with SignTool; the administrative image and CLI/ShellBridge/format smoke checks are recorded above. Production signing, integrated Explorer registration, and clean-machine lifecycle acceptance remain open.
## Build the Explorer package without installing it

A sparse Explorer package can now be built and signed separately from deployment. This is useful for packaging review on a machine where AppX registration is blocked. It requires a valid code-signing certificate with a private key in the current user's certificate store; the command below selects the local `NOBA-DEV-ONLY` certificate. The resulting package is development-signed, is not a production credential, and this command does not register or install it:

~~~powershell
$payload = '.\artifacts\app-v4-20261123-final-review'
$cert = Get-ChildItem Cert:\CurrentUser\My |
    Where-Object { $_.Subject -eq 'CN=NOBA-DEV-ONLY' -and $_.HasPrivateKey } |
    Sort-Object NotAfter -Descending |
    Select-Object -First 1
if (-not $cert) { throw 'Create the development certificate first' }
.\scripts\build-sparse-package.ps1 `
    -PayloadPath $payload `
    -CertificateThumbprint $cert.Thumbprint `
    -PackageVersion 0.5.2.0
~~~

The script generates the manifest from the CLI, validates the four-part package version (each component 0–65535) and bundled ShellBridge runtime, checks the publisher against the exact certificate, packages the sparse manifest and three logos, signs the MSIX, and verifies its signature. Set `-PackageVersion` higher than the currently installed package for each upgrade; the default remains the current identity version, `0.5.0.0`. It refuses to overwrite an existing package and leaves AppX registration and machine policy untouched. Current DEV-signed package and hash are recorded above. This package-only command does not install/register Explorer. MSI integration, production signing, registration, and visible Explorer acceptance remain release gates.
## Remaining release gates

The product is a testable x64 evaluation candidate, not a complete production release. Production code signing and a clean-machine install/upgrade/uninstall acceptance are open. Modern Explorer registration remains a separate sparse MSIX flow and is blocked on this machine by Windows AppX policy; live menu acceptance is also open. Initial live visual checks confirmed Browse, Create, and Settings render in English and Arabic, with RTL layout and the branded purple surfaces. Full workflow walkthroughs, keyboard-only use, accessibility, and responsiveness checks remain open. ARM64 execution and sustained native fuzzing remain unverified. BZIP2, XZ, split-volume creation, and RAR creation are unsupported. See `docs/PRODUCT_PLAN.md` and `docs/DROP08_PHASE5_PLAN.md`.

## Latest verification — 2026-11-23

- Bounded native mutation run: `artifacts/native-fuzz-20261123-060651.txt`; 768 7Z/RAR inputs across three seeds, isolated in fresh CLI processes; no abnormal exits, unhandled exceptions, or timeouts. This does not establish coverage-guided fuzzing.
- Full Windows Release R13 validation: `artifacts/r13-windows-validation-20261123-060014.txt`; 1,062 tests, 12 suites, 0 failures/errors/skips, all 18 phases passed; WinUI x64 build had 0 warnings/errors.
- The current x64 evaluation payload was freshly rebuilt from the source that passed R13 at 06:31 (736 files); its 7-Zip library matches the native manifest, app-local .NET 10.0.11 and ShellBridge startup passed, nine Windows argument round trips passed, and the SBOM/notices were generated. `NOBA.Archive.App.exe` is available at `artifacts/app-v4-20261123-final-review/NOBA.Archive.App.exe`. The synthetic four-format smoke passed against this payload. It is an evaluation build, not an installed production release.

## Latest verification — 2026-11-23 06:38 Cairo

- Full Windows Release validation: `artifacts/r13-windows-validation-20261123-063104.txt`; 1,062 tests across 12 suites, 0 failures/errors/skips, all 18 phases passed, WinUI x64 build had 0 warnings/errors.
- Focused SevenZipBackend group: 18/18 passed. The initial native 64 MiB LZMA2 / 1 MiB memory-budget probe was invalid because 7-Zip reduced the effective dictionary for a tiny input. A corrected 96 MiB synthetic-source probe now confirms LZMA2, LZMA, and PPMd metadata and refusal under a 1 MiB budget before extraction/test writes. Other codecs and nested-depth are not covered; see `docs/PRODUCT_PLAN.md` (L43).
- Bounded native mutation run: `artifacts/native-fuzz-20261123-063507.txt`; 768 process-isolated 7Z/RAR inputs across three seeds, no abnormal exits, unhandled exceptions, or timeouts. This does not establish sustained coverage-guided fuzzing.
- Fresh payload `artifacts/app-v4-20261123-final-review/` passed ZIP, 7Z, TAR, GZIP create/test/list/extract; Arabic names, nesting, and empty files matched SHA-256. Explorer preconditions were checked read-only and remain blocked by machine policy `AllowAllTrustedApps=0`; no policy, registration, or installation changes were made.

## Latest payload smoke — 2026-12-01

- Rebuilt the x64 evaluation payload from current source at `artifacts/app-v4-20261201-commit-candidate/`. The payload includes the app-local .NET runtime, ShellBridge and ShellAdapter, verified 7-Zip 26.05 native hash, third-party notices, and CycloneDX SBOM. Native argument round trips (9/9) and app-local hostfxr/ShellBridge query passed.
- Portable smoke passed ZIP, 7Z, TAR, and GZIP create/test/list/extract. Arabic names, nested paths, and empty files matched SHA-256. This is an evaluation payload, not a signed or installed production release.
