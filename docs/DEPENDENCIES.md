# NOBA Archive — Dependency and Distribution Matrix

> **Status:** resolved runtime inventory for the Windows x64 V4 evaluation candidate, checked on 2026-11-22 against `Directory.Packages.props`, the built app/CLI/ShellBridge `.deps.json` files, runtime configs, and package `.nuspec` metadata. The list is exact for the payload built by the current Windows workflow; repeat the inventory whenever package pins change.

## 1. Shipped runtime components

| Component | Exact version | License | Use / distribution evidence |
|---|---:|---|---|
| .NET `Microsoft.NETCore.App` self-contained runtime | 10.0.11 | MIT; upstream third-party notices | Included in GUI and CLI runtime configs and payload. `ThirdPartyNotices/` carries the matching runtime `LICENSE.TXT` and `THIRD-PARTY-NOTICES.TXT`. |
| Microsoft.Extensions.DependencyInjection | 10.0.0 | MIT | App/CLI/ShellBridge composition; package third-party notices copied into payload. |
| Microsoft.Extensions.DependencyInjection.Abstractions | 10.0.0 | MIT | Runtime dependency; package third-party notices copied into payload. |
| Microsoft.Extensions.Logging | 10.0.0 | MIT | App/engine logging; package third-party notices copied into payload. |
| Microsoft.Extensions.Logging.Abstractions | 10.0.0 | MIT | Runtime dependency; package third-party notices copied into payload. |
| Microsoft.Extensions.Options | 10.0.0 | MIT | Runtime dependency; package third-party notices copied into payload. |
| Microsoft.Extensions.Primitives | 10.0.0 | MIT | Transitive runtime dependency; package third-party notices copied into payload. |
| Microsoft.Web.WebView2 | 1.0.2903.40 | Microsoft license; third-party notice | Transitive Windows App SDK package. `LICENSE.txt` and `NOTICE.txt` are included. |
| Microsoft.WindowsAppSDK | 1.7.250606001 | Microsoft Software License Terms; third-party notice | WinUI 3/self-contained Windows runtime. `license.txt` and `NOTICE.txt` are included. |
| 7-Zip native `7z.dll` | 26.05 | LGPL-2.1-or-later, BSD-2-Clause, BSD-3-Clause, and unRAR restriction | Kept as a replaceable loose DLL. `LICENSE-7zip.txt` and `native-manifest.json` carry the license and per-architecture source/hash. RAR creation is excluded. |

The payload's generated `ThirdPartyNotices.md` records exact versions, license expressions, and copied notice paths. `scripts/copy-third-party-notices.ps1` derives it from the actual publish manifests and runtime configuration; both MSI construction and sparse-package staging require that file. The installer database and payload were inspected to verify the notices are embedded.

`System.IO.Compression` is part of the .NET runtime and is not an additional NuGet package. SharpCompress, SharpSevenZip, Serilog, Appium, and NSubstitute are not part of the current shipping dependency graph and are not listed as shipped components.

## 2. Build and test tools (not shipped)

| Tool/package | Exact version | License | Use |
|---|---:|---|---|
| .NET SDK | 10.0.400 | Microsoft distribution terms | Build and test toolchain; not copied into the product payload. |
| Microsoft.Windows.SDK.BuildTools | 10.0.26100.1742 | Microsoft distribution terms | Build-only package; not in runtime `.deps.json` files. |
| Visual C++ toolset | 14.44.35207 | Microsoft distribution terms | Compiles the shell adapter and native argument test. |
| Windows SDK | 10.0.26100.0 | Microsoft distribution terms | Build-only SDK. |
| xunit.v3 | 3.0.0 | Apache-2.0 | Test-only; not shipped. |
| WiX CLI | 5.0.2 observed on the Windows build machine | Build-only; not shipped | Builds the unsigned x64 MSI. Record and pin it in release automation before claiming reproducible installer builds. |

No test-only package is copied to the release payload. Build-tool licenses are not redistributed with NOBA because those tools are not shipped.

## 3. Dependency and license policy

1. Keep exact NuGet versions centrally pinned in `Directory.Packages.props`; review license, maintenance, transitive dependencies, security advisories, and Windows 10 compatibility before adding a package.
2. Keep LGPL native code replaceable as an app-local DLL. Do not merge it into the application executable.
3. Preserve each upstream license and notice in release payloads. The payload build fails if runtime license metadata cannot be resolved or an upstream-declared license file is missing.
4. Generate a machine-readable CycloneDX 1.6 SBOM from resolved `.deps.json` manifests and the x64 native manifest for every release payload. `scripts/generate-sbom.ps1` writes `bom.cdx.json`, which the payload, MSI, and shell deployment gates require. The current build verifies direct dependency edges from the app, CLI, and ShellBridge manifests; it checks that all SBOM references resolve and every component is reachable from the product root. The 2026-11-22 candidate passed the official CycloneDX 1.6 JSON Schema using PowerShell `Test-Json -FetchExternalReference`; the validation report is `artifacts/sbom-schema-validation-20261122.txt`.
5. The repository does not yet state NOBA Archive's own source/product license or distribution terms. The third-party notice file covers upstream components only and does not grant rights to NOBA code, brand artwork, or documentation. The project owner must supply the product terms before external distribution.
6. Do not introduce GPL/AGPL dependencies without an explicit product/licensing decision.

## 4. Current release limits

- The x64 evaluation payload and unsigned MSI were built and checked on 2026-11-22. The MSI has not been installed on a clean machine and is not production-signed.
- The sparse Explorer MSIX remains separate from the MSI, and current Windows AppX policy blocks registration on this machine. No policy was changed.
- A generated notice bundle is not legal approval. Production signing, clean-machine installer acceptance, product terms, clean-machine installer acceptance, and focused accessibility/keyboard acceptance remain release gates.
- RAR is read-only under the unRAR restriction; BZIP2, XZ, split-volume creation, and RAR creation are not supported.
