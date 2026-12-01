# NOBA Archive — Testing Strategy

> **Status:** current test map. No test result may be reported as PASS unless the command ran and its
> output was observed. The latest Windows Release validation (2026-11-10) ran 1,036 tests across 12
> suites with no failures, errors, or skips; see `docs/PRODUCT_PLAN.md` for the transcript and current
> release gates.

## 1. Test pyramid

| Layer | Project | Count target | Runs where |
|---|---|---|---|
| Unit | `Core.Tests`, `Security.Tests`, `Application.Tests`, `Infrastructure.Tests`, `Formats.Tests` | fast, <5 s total | every build, CI |
| Architecture | `Architecture.Tests` | 47 tests as of Phase 1 | every build, CI |
| CLI contract | `Cli.Tests` | exit codes, JSON purity, password channel | every build, CI |
| Parity | `Parity.Tests` | `PAR-###`: both surfaces, one engine | every build, CI |
| Integration | `Formats.Tests`, `Integration.Tests` | real archives on a real filesystem | CI + local |
| Security | `Security.Tests`, `Integration.Tests`, and cross-cutting suites | current scenario map in §3 and `docs/THREAT_MODEL.md` | CI and release gates |
| Performance | `Integration.Tests` tagged `Category=Perf`, BenchmarkDotNet harness | manual + nightly | Phase 8 onward |
| UI | `Presentation.Tests`, `App.Tests` | automated presentation/composition coverage; live picker, keyboard and accessibility checks remain manual release gates | pre-release |

## 2. Fixtures — generated, not committed blobs

`NOBA.Archive.TestKit` generates fixtures deterministically from a seed, so tests are reproducible and
the repository does not carry binary archives whose provenance nobody remembers.

```csharp
var tree = FixtureTree.Create(seed: 1234)
    .WithFile("readme.txt", size: 1.KiB())
    .WithFile("مستند عربي.txt", ContentKind.Utf8Text)   // Arabic
    .WithFile("файл.bin",  ContentKind.Random)
    .WithFile("emoji 🗜️.dat", size: 3.MiB())
    .WithFile("spaces and (parens) [brackets].log")
    .WithFile("very.long.name.with.many.dots.tar.gz")
    .WithEmptyFile("zero.bin")
    .WithEmptyDirectory("empty-dir")
    .WithDeepTree(depth: 40)
    .WithDuplicateNamesDifferingByCase("Data.txt", "data.TXT")
    .WithIncompressible(size: 64.MiB())      // random bytes
    .WithHighlyCompressible(size: 256.MiB()); // zeros — bomb-adjacent, legitimate
```

Hostile fixtures are **byte-crafted**, not produced by a normal archiver, because a normal archiver will
not emit `..\` entries:

| Builder | Produces |
|---|---|
| `MaliciousZip.WithTraversalEntry("..\\..\\Windows\\System32\\evil.dll")` | classic traversal |
| `MaliciousZip.WithAbsoluteEntry("C:\\Windows\\evil.dll")` | rooted path |
| `MaliciousZip.WithAdsEntry("readme.txt:payload.ps1")` | CVE-2025-8088 class |
| `MaliciousTar.WithSymlink("link", "..\\..\\")` then `.WithFileThrough("link/evil")` | write-through-symlink |
| `MaliciousZip.WithReservedName("CON")`, `.WithTrailingDot("file.")` | Win32 name traps |
| `MaliciousZip.WithRtlOverride("cod\u202Etxt.exe")` | extension spoofing |
| `BombBuilder.Ratio(10_000)`, `.Nested(depth: 6)`, `.EntryCount(2_000_000)` | DoS class |
| `CorruptionBuilder.Truncate(pct)`, `.FlipBits(n)`, `.MismatchCentralDirectory()` | integrity class |

Large fixtures (>1 GiB) are generated sparsely at test time and marked `Category=Large` so the default
`dotnet test` run stays fast.

## 3. Test catalogue

### Security — current automated evidence and gaps

`SEC-###` labels in older reports and fixture names have drifted and are reused; they are not a unique
catalogue of current tests. Use the test class and method names below as the current evidence.

| Area | Current evidence | Boundary / status |
|---|---|---|
| Path validation and containment | `PathPolicyTests`; `HostileArchiveTests.A_hostile_entry_is_refused_and_writes_nothing_outside_the_destination`; `DualSurfaceParityTests.Both_surfaces_refuse_the_same_entries` | Traversal, rooted paths and ADS are covered at policy and extraction boundaries. |
| Reparse-point and link defense | `HostileArchiveTests.A_planted_link_in_the_destination_chain_is_refused`; `When_inside_destination_policy_still_refuses_unimplemented_links_instead_of_writing_plain_files` | Fail-closed behavior is tested; OS permission can affect whether the planted-link case runs. |
| Archive-bomb thresholds | `ResourceGuardTests`; `HostileArchiveTests.A_compression_bomb_is_stopped_while_it_expands`; `The_guard_counts_produced_bytes_not_declared_ones`; `An_archive_that_is_only_a_bomb_in_aggregate_is_stopped`; `SevenZipBackendTests.Large_native_decoder_memory_is_refused_before_extract_and_test` | Active size, ratio and count checks reject. Native LZMA, LZMA2 and PPMd method parameters are conservatively checked against the memory budget before extract/test; the integration probe uses a 96 MiB source and verifies the actual 64 MiB decoder parameter. Missing/unrecognized codec metadata and nested-depth are not covered (L43). There is no user override prompt. |
| Malformed archives | `HostileArchiveTests.A_corrupted_payload_fails_the_test_command_and_publishes_nothing`; `A_truncated_archive_is_rejected_as_corrupt`; `A_truncated_zip_is_still_reported_as_damaged`; `ManagedFormatFuzzTests`; `NativeArchiveMutationTests` | Native mutation tests are process-isolated; sustained coverage-guided fuzzing remains outstanding. |
| Password handling | `PrimitiveTests.PasswordTests`; `SecretRedactorTests`; `RedactionTests`; `CompositionRootRedactionTests` | Tests cover ToString/log redaction, disposal and buffer zeroing. No end-to-end filesystem/registry scan proves non-persistence. |
| Bidi names and Mark of the Web | `Presentation.Tests.BidiTests`; `HostileArchiveTests.A_deceptive_but_contained_name_lands_inside_the_destination`; `MarkOfTheWebTests` | MOTW behavior requires NTFS; Arabic text itself remains supported. |
| Preview and crash cleanup | `PreviewSessionStoreTests`; `TempWorkspaceTests`; `RealProcessCrashTests` | Expiry and real process-kill cleanup are covered. Preview files remain plaintext until cleanup; secure erasure is not claimed. |
| Native-library integrity | `SevenZipLibraryIntegrityVerifierTests` | Match, mismatch and missing-manifest cases are covered; live Settings display and signed-install ACL are release gates. |

### Integration

`INT-001..019` round-trips per format (create → list → extract → byte-compare → test);
`INT-020` legacy-code-page, **Arabic and emoji** ZIP names. The Windows interop spike showed the native
ZIP handler round-tripping UTF-8 names **exactly**, so this test exists for real-world legacy archives —
CP437/CP1256 names written by older tools, with no UTF-8 flag — rather than for anything the backend does
to us; the code page must still be configurable. **Entry-name fidelity is asserted separately from
decoded content**, because verifying content *by name* lets a name-decoding difference masquerade as a
decode failure (that is exactly how the spike first misreported it);
`INT-021` Unicode normalisation and case-collision;
`INT-030` Zip64 (>4 GiB member, >65,535 entries); `INT-031` 8 GiB single file, constant memory;
`INT-040` multi-volume incl. a missing volume; `INT-050` corrupt/truncated archives;
`INT-060` password-protected create+extract per format, wrong password, empty password;
`INT-070` long paths >260 chars; `INT-080` cancellation at 10%/50%/90% leaves no partial output;
`INT-090` network path (UNC) source and destination; `INT-091` removable drive removed mid-operation;
`INT-092` disk full mid-write.

### Application behaviour (`APP-###`)

| ID | Scenario | Expected |
|---|---|---|
| APP-030 | "Delete source after archiving" with a successful archive | delete happens only after re-open + list + integrity test succeed; files go to the Recycle Bin |
| APP-031 | "Delete source after archiving" where the integrity test fails | **nothing is deleted**; the failure is reported with the operation ID |
| APP-032 | Overwrite policy not chosen by the user | no existing file is ever replaced |
| APP-033 | Conflict "…All" latching | one decision applies to the remainder and is shown in the operation summary |
| APP-034 | Disk-space pre-flight underestimates and the disk fills mid-write | typed `DiskFull` error, temp file removed, no partial file under the final name |

### Packaging (`PKG-###`, Phase 9)

| ID | Scenario | Expected |
|---|---|---|
| PKG-001 | Clean install on a fresh Windows image | app launches; no associations claimed unless the user ticked them |
| PKG-002 | Upgrade over a previous version | settings preserved and migrated; no duplicate shell entries |
| PKG-003 | Uninstall | binaries, sparse package registration, associations, classic handlers and registry keys all removed; `%LOCALAPPDATA%` data left or removed per the user's choice |
| PKG-004 | `7z.dll` version + SHA-256 manifest check | shipped binary matches the manifest; a mismatch surfaces the documented warning |
| PKG-005 | Sparse package signature | package is signed and installs without Developer Mode |
| PKG-006 | Install + smoke + current security suite + uninstall on a **Windows 10 1809-level image** (LTSC 2019) | passes, or the release notes state explicitly that the minimum-build image was not validated |
| PKG-007 | `noba-ar.exe` present after install; `HKLM\SOFTWARE\NOBA\Archive` written with `InstallPath`, `CliPath`, `Version`; the **optional** `PATH` entry added only if the user opted in | discovery works with `PATH` untouched; everything added is removed on uninstall |

### Dual-surface parity (`PAR-###`)

Every scenario below runs twice — once through the `Application` handlers directly, once by invoking
`noba-ar.exe` — and asserts identical outcomes. This is how ADR-0009's "exactly one engine" rule is
verified rather than trusted.

| ID | Scenario | Expected |
|---|---|---|
| PAR-001 | Hostile entry refusal | `Both_surfaces_refuse_the_same_entries` compares blocked entries and resulting trees |
| PAR-002 | Benign extraction | `Both_surfaces_produce_the_same_tree_for_a_benign_archive` compares extracted trees |
| PAR-003 | Bomb refusal | `A_bomb_is_refused_by_both_surfaces` proves engine and CLI both refuse |
| PAR-004 | Listing parity | `The_cli_listing_matches_the_engine_listing` compares CLI and engine listing results |
| PAR-005 | Cross-surface archive compatibility | `An_archive_created_by_the_cli_is_read_identically_by_the_engine` |
| PAR-006 | CLI exit-code contract | `The_cli_reports_documented_exit_codes` |
| PAR-007 | Search parity | `The_cli_search_matches_the_engine_search` |
| PAR-008 | Archive-management parity | `The_cli_manage_matches_the_engine_manage` |

### Unit

State-machine transitions (exhaustive over `state × trigger`); `ArchivePath` normalisation (property-based,
with a generator of hostile strings); conflict-resolution matrix including "…All" latching;
compression-profile → provider-option mapping per format; settings migration `v1→v2→v3` including from a
corrupt file; `ByteSize`/speed/ETA formatting in en-US and ar-EG; capability gating (a command bound to a
missing capability is disabled).

### Architecture (`Architecture.Tests`)

Reference-direction rules from ARCHITECTURE.md §3.1; `SharpCompress`/`SharpSevenZip`/`7z` referenced only
by `Formats`; no `System.IO.File`/`Directory` outside `Infrastructure`; no `Console.` in product code;
no user-facing string literal outside resources; no `catch (Exception)` without a typed rethrow or a
logged, handled outcome; no `.Result`/`.Wait()`/`GetAwaiter().GetResult()` in product code; no `static`
mutable state.

### UI (`Ui.Tests`)

Open archive → list renders; extract with a conflict → dialog appears and each button behaves; create
archive with password; cancel mid-operation → UI returns to a clean state; error dialog shows a friendly
message with technical detail only behind **Details**; password prompt does not echo or leak into
automation properties; full keyboard-only traversal of the main window; high-contrast rendering;
`ar-EG` RTL layout snapshot.

### Performance (Phase 8)

Startup to interactive; open a 100k-entry archive; open a 1M-entry archive; extraction throughput
(ZIP-Deflate, 7z-LZMA2) vs a baseline; compression throughput per profile; peak working set during an
8 GiB operation (target: bounded, not proportional to archive size); UI frame time during an operation.
Numbers are recorded in `PERFORMANCE.md`; optimisation happens only after measurement (rule 25).

## 4. Regression policy

Every production bug fixed gets a test named `REG-<issue-id>` **written before the fix**, committed in the
same change, and never deleted. A fix without a regression test is not merged (rule 38).

## 5. Validation commands

```powershell
.\scripts\build.ps1                 # restore + build, Release, warnings as errors
.\scripts\test.ps1                  # every suite that exists, with the phase-gate summary

dotnet restore
dotnet build NOBA.Archive.sln -c Release
dotnet test  NOBA.Archive.sln -c Release
dotnet test  NOBA.Archive.sln -c Release --collect:"XPlat Code Coverage"
dotnet list package --vulnerable --include-transitive

# From Phase 2 onward
dotnet test -c Release --filter "Category=Security"
dotnet test -c Release --filter "Category=Large"
# From Phase 5 / Phase 9
dotnet test -c Release --filter "Category=UI"
.\scripts\verify-native.ps1        # 7z.dll version + hash + load-path check
.\scripts\package.ps1              # MSI + sparse package
```

Add `-p:NobaOfflineBuild=true` (and use `scripts/test.sh`) only where nuget.org is unreachable; see
DEPENDENCIES.md §6. A shipping-configuration PASS may not be claimed from an offline run.

Each phase report must state, per suite: **PASS / FAIL / NOT RUN**, with the reason for anything not run.

## 6. CI

| When | Image | Suites |
|---|---|---|
| Every push / PR | `windows-latest` (Windows 11 — the development baseline) | restore → build `-warnaserror` → unit + architecture → security → integration → coverage → vulnerable-package scan |
| Nightly | `windows-latest` + a **Windows 10 22H2** image | above, plus Large, Perf, UI, and the `PAR-###` parity suite |
| Release candidate | above, plus a **Windows 10 1809-level (LTSC 2019)** image | full suite plus `PKG-001..007`: install, upgrade, uninstall, native-manifest check, CLI presence |

Validating the minimum supported build is a release gate wherever the image is available. If it could
not be run for a given release, the release notes say so — implied coverage is worse than no coverage
(rule 49).

## Mark of the Web (`MOTW-###`) — Windows only

| ID | What it pins |
| --- | --- |
| `MOTW-001` | `Zone.Identifier` round-trips, and writing it does not disturb the file |
| `MOTW-002` | A file with no zone reports null rather than throwing |
| `MOTW-003` | A tagged archive's zone reaches **every** extracted file |
| `MOTW-004` | A local archive does not gain a zone it never had |
| `MOTW-005` | Propagation can be switched off |
| `MOTW-006` | An entry requesting an alternate data stream is still refused, and the real file keeps the *archive's* zone rather than the one the archive tried to plant |

These skip off Windows and are reported as skipped, never folded into the pass count. A skip here means
an untested security control, not a working one.
