# NOBA Archive

A professional archive manager for Windows — fast creation, safe extraction, reliable inspection.

**Minimum technical compatibility:** Windows 10 version 1809 (build 17763), x64.
**Tested and recommended:** Windows 10 22H2 and Windows 11.
Older Windows 10 editions no longer receive security updates from Microsoft; the compatibility floor is
about what the app runs on, not an endorsement of running an unsupported OS. See
[ADR-0010](docs/adr/ADR-0010-minimum-os.md).

> **Current status: Windows x64 release candidate — suitable for isolated evaluation, not production.**
> The latest source passed 1,043 tests across 12 suites (zero failures, errors, or skips), and the
> WinUI x64 Release build completed with zero warnings or errors. A self-contained x64 evaluation
> payload, unsigned core MSI, third-party notices, and a CycloneDX SBOM are available under
> `artifacts/`; synthetic ZIP, 7Z, TAR, and GZIP workflows passed create, test, list, extract, and SHA-256 comparison. The UI uses the approved NOBA purple
> identity and Windows icon set. Production signing, clean-machine installer acceptance, Explorer
> deployment, full keyboard/accessibility acceptance, and responsive-layout coverage remain open. Initial English/Arabic RTL visual checks passed. See [Try the current build](docs/TRY_IT.md)
> for evaluation steps and release limits.

---

## What this will be

A local, native Windows desktop archiver with no telemetry, no cloud dependency, and no background
services — designed to be embeddable into NobaOS as a UI-free engine and a scriptable CLI.

**Current format capabilities** (see [docs/FORMAT_SUPPORT.md](docs/FORMAT_SUPPORT.md) for the full
matrix and limits):

| | |
|---|---|
| Create / extract / test | ZIP, 7Z, TAR, GZIP |
| Extract / test only | RAR & RAR5 — creation is legally excluded ([why](docs/adr/ADR-0004-rar-scope.md)) |
| Encryption | AES-256 for ZIP and 7Z; encrypted filenames for 7Z |
| Safety | hardened extraction writer, path-traversal and symlink defence, archive-bomb guards, Mark-of-the-Web propagation |
| UX | WinUI 3, light/dark/system, English + Arabic (RTL); live accessibility acceptance remains open |
| Integration | GUI and `noba-ar.exe` share the same engine; Explorer deployment is not yet integrated into the MSI ([ADR-0009](docs/adr/ADR-0009-cli-distribution.md)) |

## Documentation

| Document | Purpose |
|---|---|
| [ARCHITECTURE.md](docs/ARCHITECTURE.md) | Layering, domain model, archive-engine abstraction, concurrency, progress |
| [FORMAT_SUPPORT.md](docs/FORMAT_SUPPORT.md) | Backend evaluation, capability matrix, RAR licensing |
| [THREAT_MODEL.md](docs/THREAT_MODEL.md) | Assets, trust boundaries, threats, mitigations |
| [SECURITY.md](SECURITY.md) | Security posture and vulnerability reporting |
| [DEPENDENCIES.md](docs/DEPENDENCIES.md) | Every dependency with licence, version, and risk |
| [TESTING.md](docs/TESTING.md) | Test pyramid, fixture generation, test catalogue, validation commands |
| [DEVELOPMENT.md](docs/DEVELOPMENT.md) | Prerequisites, conventions, phase workflow |
| [NOBAOS_INTEGRATION.md](docs/NOBAOS_INTEGRATION.md) | Engine library and CLI surfaces for NobaOS |
| [adr/](docs/adr/) | Architecture decision records (11 records) |
| [PHASE_0_REPORT.md](docs/PHASE_0_REPORT.md) | What Phase 0 delivered, risks, open decisions |
| [PHASE_1_REPORT.md](docs/PHASE_1_REPORT.md) | What Phase 1 built, what the tests prove, deviations, gate status |
| [SPIKE_7Z_INTEROP.md](docs/SPIKE_7Z_INTEROP.md) | Can a native backend be driven so we own every destination stream? (yes — with evidence) |
| [TRY_IT.md](docs/TRY_IT.md) | Run the current Windows candidate and verify a safe sample workflow |

## Roadmap

| Phase | Scope | Status |
|---|---|---|
| 0 | Architecture & feasibility | **Delivered** |
| 1 | Solution, DI, logging, config, core model, abstractions, test infrastructure, CLI shell | **Delivered** |
| 2 | ZIP + the hardened extraction writer | **Delivered** |
| 3 | 7Z (via the bundled 7-Zip backend) | **Delivered** |
| 4 | RAR (read-only) | **Delivered** |
| 5 | Application UI and shell integration | **Partial** — core app/CLI MSI exists; Explorer deployment and acceptance remain open |
| 6 | Windows integration and signing | **Partial** — x64 payload and unsigned MSI exist; production signing and clean-machine acceptance remain open |
| 7 | Security hardening | **Substantially covered** by automated audits; sustained native fuzzing remains open |
| 8 | Performance | **Implemented with measured limits** — see [docs/PERFORMANCE.md](docs/PERFORMANCE.md) |
| 9 | Packaging & installer | **Core MSI built** — Explorer package integration and install/upgrade/uninstall gates remain open |
| 10 | Release candidate | **Evaluation candidate built** — production readiness is not claimed; see [docs/PRODUCT_PLAN.md](docs/PRODUCT_PLAN.md) |

## Building

Requires the .NET 10 SDK; the desktop app additionally requires Windows and the Windows App SDK
workload (see [DEVELOPMENT.md](docs/DEVELOPMENT.md)).

```powershell
.\scripts\build.ps1            # restore + build, Release
.\scripts\test.ps1             # all suites, with the phase-gate summary
```

## Third-party components

NOBA Archive links dynamically against 7-Zip's `7z.dll` (LGPL-2.1-or-later, with BSD and unRAR
provisions) for 7Z and RAR; ZIP, TAR, and GZIP are handled by managed code in this repository.
The bundled payload includes 7-Zip's license file at `native/LICENSE-7zip.txt`, with its pinned
version and hash recorded in `installer/native-manifest.json`. Repository-wide `LICENSE` and
`NOTICE.txt` files are not present yet, so legal/distribution review remains a release gate.

**RAR notice:** the UnRAR-derived code used for RAR extraction may not be used to develop a
RAR (WinRAR) compatible archiver. NOBA Archive does not and will not create RAR archives.

## Privacy

No telemetry. No analytics. No cloud uploads. No network access required for any archive operation.
Auto-update is disabled in 1.0 and no update URL exists in the codebase.
