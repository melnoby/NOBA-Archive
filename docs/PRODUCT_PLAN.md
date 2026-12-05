# NOBA Archive — Product Execution Plan (Drops 01–15)

> **What this file is.** The single tracker for taking NOBA Archive from its current V4 evaluation
> candidate to a production release. One row per drop, one status per row, and a rule that a status only moves
> on evidence. It is meant to be read at a glance and updated at the end of every drop.
>
> **Owner:** m.a.elnoby · **Created:** 2026-08-26 · **Baseline drop:** `2026-08-26-drop-01-product-baseline` · **Current drop:** `2026-11-22-v4-shell-bundled-runtime`

## Current release checkpoint — 2026-12-05

**Where we are:** NOBA Archive V4 is a usable **x64 evaluation candidate**, not a production-ready
release. The current source was committed and pushed to `origin/review-fixes` as
`a3d1e5fac0dfd8011f4a47edf6b50fd5fbc42f33` (`feat: finish V4 product and release tooling`). The
remote branch matched this commit at review time and the worktree was clean. The full Windows Release
transcript remains green: **1,065 tests, 12 suites, 0 failed/errored/skipped, all 18 phases passed**,
with the WinUI x64 build at 0 warnings/errors (`artifacts/r13-windows-validation-20261123-065525.txt`).
A fresh 736-file x64 evaluation payload was rebuilt from this source on 2026-12-01 at
`artifacts/app-v4-20261201-commit-candidate/`; bundled runtime, native manifest, notices, SBOM,
ShellBridge/hostfxr smoke, and the ZIP/7Z/TAR/GZIP synthetic smoke passed. That latest payload is not
production-signed or installed. The smoke output was observed during the build session; a separate
committed smoke transcript was not saved.

| Workstream | Current status | What remains to call it done |
|---|---|---|
| Engine, archive workflows, security regression suite | **Windows automated PASS** | Live application workflow acceptance and remaining security boundaries below |
| Brand and WinUI | **Integrated; partial live acceptance** | Full screen-by-screen workflow, keyboard-only, accessibility, narrow-width, and theme checks |
| MSI / MSIX packaging | **Build and package checks PASS; install lifecycle open** | Install, upgrade, rollback, and uninstall on a clean supported Windows image; prove MSIX/Explorer lifecycle ownership |
| Windows Explorer modern menu | **Blocked by this machine's policy** | Validate on an approved Windows image where AppX package registration is allowed; current policy is `AllowAllTrustedApps=0` |
| Production release | **NOT READY** | Production signing and approved terms, ARM64 runtime execution, sustained native fuzzing, and all acceptance gates above |

### Next work, in order

1. **Live x64 acceptance:** run the GUI from the current payload through Browse, Test, Extract, Create,
   Manage, Settings, cancellation/recovery, Arabic RTL, and representative conflict/error paths; record
   keyboard, accessibility, and narrow-window findings under L38.
2. **Installer lifecycle:** on a clean supported Windows VM, test MSI install/upgrade/uninstall and
   data preservation. Decide and verify how the separate sparse MSIX is installed, upgraded, and
   removed with the product; the current MSI does not own that lifecycle.
3. **Explorer acceptance:** exercise the menu on a machine where AppX registration is permitted.
   Do not change this machine's policy to make the gate pass.
4. **Close technical release gates:** run ARM64 binaries on ARM64 Windows, establish sustained
   coverage-guided native fuzzing, and expand memory-budget evidence beyond recognized LZMA/LZMA2/PPMd
   metadata. Keep BZIP2, XZ, split-volume creation, link creation, and other explicitly unsupported
   capabilities clearly disclosed.
5. **Release decision:** obtain production signing and approved product terms, then rerun the final
   validation and produce signed release artifacts with their hashes and SBOM.

The next implementation batch must bump `BuildStamp` first: the current binaries still identify the
source as `2026-11-22-v4-shell-bundled-runtime`, even though the current source commit is newer.
The 2026-12-01 evaluation payload therefore proves the package build/smoke path but must be rebuilt
after that stamp is corrected.

---

## 1. How to read and update this file

### Status legend

| Symbol | Meaning |
|:--:|---|
| `TODO` | Not started. No code, no tests. |
| `WIP` | In progress. Do not treat any part of it as delivered. |
| `LINUX` | Implemented; automated suite green on the build machine. **Not** proven on Windows. |
| `WINDOWS` | Additionally proven by a real Windows run, with a transcript in `artifacts/`. |
| `DONE` | Windows-proven **and** its exit criteria are all met. |
| `BLOCKED` | Waiting on something named in the Blocker column. |
| `DEBT` | Deliberately deferred. Recorded in §6, not silently dropped. |

### The rule that makes the file worth keeping

**A status only moves when evidence exists.** `LINUX` needs a suite total in §5. `WINDOWS` needs a
named transcript file. Nothing is marked `DONE` because it looks finished, and nothing that was
executed only on Linux is ever recorded as Windows-proven. This project has already spent whole
sessions on an empty folder that was read as proof; the discipline is the point.

### End-of-drop ritual

1. Bump `BuildStamp` if implementation changed.
2. Run `bash scripts/test.sh Release` and `python3 scripts/analyzer-preflight.py`.
3. Deliver the changed files; the human runs `scripts\validate.ps1`, `scripts\create-gate.ps1`
   (when the drop touched creation) and `scripts\app.ps1`.
4. **Save the transcripts those scripts write into `artifacts/`**, then append a row to §5 with real
   numbers and the real filename. A number quoted from a chat message is not evidence.
5. Update the drop's status and its **Remaining** column here.
6. Move anything deferred into §6.
7. **Stop.** The next drop starts only when explicitly instructed.

---

## 2. Verified baseline — 2026-08-26

Everything here was measured, not assumed. Where a fact is Windows-only and unverified, it says so.

### Architecture (unchanged, and to be preserved)

```
Core ──────────── contracts, primitives, operation model        (no dependencies)
 ├── Security ─── ResourceGuard, path policy
 ├── Windows ──── Mark of the Web, handle verification
 ├── Application  handlers, OperationQueue, PauseToken, PausableStream
 ├── Infrastructure  IFileSystem, extraction writer (ADR-0005)
 ├── Formats ──── managed ZIP provider, registry, magic-byte detector
 ├── Backends.SevenZip  native 7z.dll interop
 ├── Engine ───── composition root
 ├── Presentation  view models, bidi, design tokens (builds on Linux)
 └── App ──────── WinUI 3, Windows-only, cannot compile on the build machine
```

### Formats actually registered today

Read from `noba-ar formats` on the current build — not from the 1.0 target matrix in
`FORMAT_SUPPORT.md`, which is a plan and not a claim.

| Format | Provider | Capabilities reported by the running engine |
|---|---|---|
| **7Z** | native | Open, ListEntries, Extract, Create, AddEntries, Test, Encrypt, EncryptFileNames, SolidCompression, ReadSplitVolumes, RandomAccessRead, ContentIntegrityCheck |
| **ZIP** | managed | Open, ListEntries, Extract, Create, AddEntries, Test, RandomAccessRead, StreamingRead, ContentIntegrityCheck |
| **TAR** | managed *(new in DROP 05)* | Open, ListEntries, Extract, Create, AddEntries, Test, StreamingRead, PreservesUnixMode |
| **GZIP** | managed *(new in DROP 05)* | Open, ListEntries, Extract, Create, Test, StreamingRead, ContentIntegrityCheck |
| **RAR** | native | Open, ListEntries, Extract, Test, SolidCompression, ReadSplitVolumes, RecoveryRecord, ContentIntegrityCheck *(read-only, permanently — ADR-0004)* |

Generated from `noba-ar formats --json`; the full matrix is `docs/FORMAT_CAPABILITY_MATRIX.md`.

**BZIP2 and XZ remain BLOCKED**, and `.tgz`/`.tbz2`/`.tbz`/`.txz` are DEFERRED — reasons in
`docs/DROP05_AUDIT.md` §5. TAR and GZIP were implemented on the BCL (`System.Formats.Tar`,
`System.IO.Compression`), so **no third-party dependency was added**.

### The capability contract (added in DROP 02)

`FormatCapabilityReport` (`Core/Formats`) is the one thing the product asks about a format. It is a
projection of the provider's own `ArchiveCapabilities` flags — it stores no rules of its own, so it
cannot disagree with the engine.

| Property | Derived from | Answers |
|---|---|---|
| `CanOpen` | `Open` | may this file be opened at all |
| `CanBrowse` | `ListEntries` | may its contents be listed |
| `CanTest` | `Test` | may it be integrity-tested |
| `CanExtract` | `Extract` | may it be extracted |
| `CanCreate` | `Create` | may a new one be written |
| `CanAdd` / `CanRemove` / `CanRename` | `AddEntries` / `RemoveEntries` / `RenameEntries` | may an existing one be modified |
| `CanUpdate` | `AddEntries` **and** `RemoveEntries` | may it be updated in place |
| `CanPasswordProtect` | `Encrypt` | may it be encrypted |
| `CanEncryptEntryNames` | `EncryptFileNames` | may the listing itself be hidden |
| `CanSplit` | `SplitVolumes` | may volumes be written |
| `CanCompressSolid` | `SolidCompression` | is solid compression meaningful |
| `CanConfigureCompression` | `CanCreate` | are compression options meaningful |
| `IsReadOnly` | `CanOpen && !CanCreate && !CanAdd` | is this format readable only |

**One deliberate deviation from the requested list.** `CanEncrypt` and `CanPasswordProtect` would be
the same flag in every provider we have or plan. Two properties that must always agree are two
properties that will eventually disagree, so encryption is modelled once, as `CanPasswordProtect`.

Current report, derived from the table above:

| | 7Z | ZIP | RAR |
|---|:--:|:--:|:--:|
| Open / Browse / Test / Extract | yes | yes | yes |
| Create | yes | yes | **no** |
| Add | yes | yes | no |
| Remove / Rename / Update | no | no | no |
| Password protect | yes | no | no |
| Encrypt entry names | yes | no | no |
| Solid | yes | no | yes *(read)* |
| Split volumes | no | no | no *(read only)* |
| Read-only | no | no | **yes** |

`ARC-055` forbids the WinUI project from making any of these decisions for itself: no source or
markup file in `src/NOBA.Archive.App` may name a format constant, test a capability flag, or compare
against a format name or extension. `ARC-056` is its negative control.

### Operations proven to exist

| Capability | State | Proven by |
|---|---|---|
| Open / browse archive | Working | Windows runtime, screenshots |
| Test archive | Working, **and now an operation** | Windows runtime for the verdict; ATF-020…022 for the queue integration added in DROP 01 |
| Extract all → chosen folder | Working | Windows runtime — 3,800 files / 950 MB / 0:47 |
| Progress reporting | Working | Windows runtime |
| Pause / Resume | Working | Windows runtime — paused at 18% / 172 MB / 689 entries |
| Cancel → state `Cancelled` | Working | Windows runtime |
| **Cancel → disk writes stop** | **Unverified on Windows** | Automated only (OPX-006, OPX-016) |
| Clear finished | Automated only | OPX-011 |
| Destination reporting | Implemented this drop | OPX-015; not yet seen on Windows |
| Arabic / RTL, Latin digits | Working | Windows runtime, both languages |
| ResourceGuard refusal | Working | 748:1 fixture refused before a byte was written |
| Batch + fallback extraction | Working | OPX-005/006/013/016, with negative controls |
| **Create archive → queue** | Implemented this drop | CRT-001…013, UI-040…054; **not yet seen on Windows** |
| **Create → pause inside one large file** | Implemented this drop | `PausableStream` read gating; DEBT-02 still applies |
| **Queue admission order** | Fixed in DROP 02 | OPQ-021, with a negative control |
| **Extraction conflict policy** | Implemented in DROP 04 | EXT-005…010 against a real disk; UI-060 for the seam |
| **Cancelling state** | Implemented in DROP 04 | OPQ-022/023 with a negative control; UI-066/067 |
| **Mark of the Web from the window** | **Repaired in DROP 04** | ARC-057 (source rule — see §2 note) |

### Test totals — build machine, this drop

| Suite | Passed | Skipped |
|---|--:|--:|
| Core | 95 | 0 |
| Security | 41 | 0 |
| Application | 35 | 0 |
| Infrastructure | 19 | 0 |
| Formats | 18 | 0 |
| Integration | 161 | 6 *(Mark-of-the-Web needs NTFS)* |
| Architecture | 57 | 0 |
| Cli | 26 | 0 |
| Parity | 23 | 0 |
| Presentation | 167 | 0 |
| **Total** | **642** | **6** |

Build: 0 warnings, 0 errors. `analyzer-preflight`: PASS (CS0103 / CS0104 / **CS1061** / CA1822 /
CA1859 / shadowing).

**How the runner counts.** Each suite prints `passed/ran`, where `ran = discovered − skipped`; a
skipped test is counted as neither a pass nor a failure. So for this run:

| | |
|---|--:|
| Discovered | **648** |
| Ran | **642** |
| Passed | **642** |
| Failed | **0** |
| Skipped | **6** |

The ten rows above sum to 642 exactly. Log: `artifacts/test-20260826-205122/`.

**Correction to the DROP 01 row of this table (was wrong).** Its per-suite numbers were right and its
`Total` cell said **536**, which is not what those rows add up to — they add up to **543**. The
accompanying sentence then attributed 543 to *Windows*, which compounded it. The logs settle both:

| Run | Linux passed | Skipped | Log |
|---|--:|--:|---|
| Feature 02 — destination observability | 537 | 6 | `artifacts/test-20260826-152913/` |
| Feature 02 — FlowDirection ambiguity | 539 | 6 | `artifacts/test-20260826-163307/` |
| DROP 01 close | **543** | 6 | `artifacts/test-20260826-163614/` |
| DROP 02 close | **574** | 6 | `artifacts/test-20260826-175634/` |

The Windows figure of 543 came from a run made at 15:15, when Linux stood at 537 — and 537 + 6 is
543, because the six Mark-of-the-Web tests skip on Linux and run on NTFS. That is the most likely
reading, not a proven one: **the transcript it cites, `r13-windows-validation-20260826-151539.txt`,
is not in `artifacts/`.** It was pasted into a conversation and never saved, so by this file's own
evidence rule that Windows row is unbacked and is marked so in §5.

Two counting defects were behind the confusion above, and both are fixed rather than explained:
`scripts/test.sh` printed nine summary lines while running ten suites — the Presentation row was
missing from the label array, so a Presentation failure set the exit code but never appeared in the
summary. And `validate.ps1` already sums the Windows totals itself, so the Windows number has not
been added up by hand since it was written. The Linux total is now taken from the per-suite logs
rather than transcribed.

### Known limitations at baseline

| # | Limitation | Feeds |
|--:|---|---|
| ~~L1~~ | ~~No Create screen and no Settings screen.~~ **Both screens now exist in V4:** `CreatePage` and `SettingsPage` are wired into `MainWindow`; Settings exposes language, theme, default format/profile, and native-library status. Automated build/test coverage passes. Live visual acceptance is still pending under L38. | Closed in implementation; visual acceptance under L38 |
| ~~L2~~ | ~~No TAR / GZIP / BZIP2 / XZ provider.~~ **TAR and GZIP implemented in DROP 05** on the BCL, no new dependency. BZIP2 and XZ remain **BLOCKED** (`docs/DROP05_AUDIT.md` §5) | a later drop |
| ~~L3~~ | ~~No archive modification: add, remove, rename, update are absent from the engine handlers.~~ **Closed in DROP 03.** `ManageArchiveHandler` (Application layer) rewrites an archive to add, remove and rename entries — opened read-only, every surviving entry restaged, then rebuilt and published atomically through the same `IArchivePublisher` path `CreateArchiveHandler` already uses. Registered in DI, wired into the WinUI app (`BrowseViewModel`'s Add/Remove/Rename commands), and covered by MAN-001..010 (Integration) and UI-013..020 (Presentation). `FormatCapabilityReport.CanUpdate/CanRemove/CanRename` now reflect it honestly (true for ZIP/7Z/TAR via rewrite, false for GZIP/RAR). The CLI `manage` verb (this session's work) closes the one surface this had been missing | Closed |
| ~~L4~~ | ~~No search or filter inside an open archive.~~ **Closed in DROP 07**: `SearchArchiveHandler` (Application layer) filters by name/path substring, extension, kind, size range and modified-date range, with a deterministic sort, and is reachable through a new CLI `search` verb. The existing WinUI `BrowseViewModel` search is unchanged — see L35. | DROP 07 |
| L5 | Explorer implementation exists (sparse MSIX, `IExplorerCommand`, registration lifecycle scripts, and a core WiX MSI), but production end-to-end integration remains blocked: the MSI does not install/register the sparse package, the available package is DEV-signed rather than production-signed, and Windows policy `AllowAllTrustedApps=0` blocks fresh registration on this machine | production signing + packaging + clean-machine acceptance |
| ~~L6~~ | ~~Extraction conflict policy exists in the engine but the UI never offers it.~~ **Closed in DROP 04**: chosen in the extract dialog, carried through the seam, one list for every surface. | — |
| L7 | Split archives are read-only; no writing of volumes | DROP 05 |
| L8 | `artifacts\alpha\noba-ar.exe` is refreshed only by `alpha.ps1`; `validate.ps1` warns when stale | operational |
| ~~L9~~ | ~~426 xUnit analyzer warnings in the forced Release build (418 cancellation-token warnings and 8 assertion-style warnings).~~ **Closed 2026-11-05:** added xUnit test cancellation tokens and modern collection assertions; forced Release rebuilds of both solutions now report 0 warnings and 0 errors (`artifacts/rebuild-warning-review-20261105-after-fixes.txt`, `artifacts/app-rebuild-review-20261105.txt`). | Closed |
| ~~L10~~ | ~~Creation has no usable password entry.~~ **Closed in V4:** the Create screen gates encryption from provider capabilities; the 7-Zip provider requests a password; the desktop host registers `DialogPasswordProvider` and displays the localized `PasswordDialog`. Host-dialog tests cover cancel, empty, Arabic, retry, and sensitive-buffer clearing; Windows integration tests cover encrypted 7-Zip creation and encrypted names. Live visual acceptance remains under L38 | Closed (source + automated tests) |
| L11 | Creation offers no split-volume control. No provider advertises `SplitVolumes`, so there is nothing honest to offer yet | DROP 05 |
| ~~L12~~ | ~~Create accepts inputs only through pickers and has no compress entry point.~~ **Closed in V4 implementation:** CreatePage accepts Explorer drops and `CreateViewModel.AcceptDrop` validates each path; the Explorer menu builder exposes Create archive and format-specific Compress to actions. Actual shell registration on this machine remains blocked under L5 | Closed (implementation; registration gate tracked by L5) |
| ~~L13~~ | ~~Disk-full, permission-denied and locked-source behaviour during creation is not covered by an automated test.~~ **Stale — closed by DROP 06, never struck here.** `CreationFailureInjectionTests.cs` (CRT-014/015/016, commit `5cd8bde`) added exactly this: a real `IFileSystem` wrapping the real filesystem, faulting at the one call site a genuine disk-full/access-denied/locked-source error would hit, rather than a fake that "proves only that the fake throws." DROP 12 found this row still open and fixed the paperwork, not the code | Closed |
| L14 | Creation **creates the destination folder** if it does not exist. Deliberate — a typed folder name is an instruction — but it means "invalid destination" only covers paths that cannot exist at all (CRT-010) | — |
| ~~L15~~ | ~~Windows cancellation did not prove that physical extraction writes stop.~~ **Closed by the Windows Release validation:** `OperationLifecycleTests.Cancelling_stops_the_writing_for_good_on_the_batch_path` waits until real NTFS output is being written, cancels the native 7-Zip batch path, then confirms bytes and file count remain unchanged for 800 ms and the operation state is Cancelled. The same suite also covers pause/resume on the batch path | Closed (Windows integration test) |
| ~~L16~~ | ~~The Extract dialog requires a new destination every time and lacks an Extract here shortcut.~~ **Closed in V4:** dialog includes Extract here for the archive folder, seeds a still-existing saved destination, and persists the accepted destination through `NobaSettings.LastExtractDestination`. Explorer Extract here action also exists in code; registration remains blocked under L5 | Closed (source) |
| ~~L17~~ | ~~Disk-full and permission-denied during extraction have no automated test.~~ **Stale — closed by DROP 06, never struck here.** `ExtractionFailureInjectionTests.cs` (EXT-018/019) plus the pre-flight check in `ExtractionDiskSpaceTests.cs` (EXT-017) already cover this, same mechanism as L13 | Closed |
| L19 | **BZIP2 and XZ are detected and cannot be opened.** No BCL codec exists and no third-party dependency has been approved; extending the native interop would make the capability depend on which handlers the installed `7z.dll` carries | next format drop |
| L20 | **`.tgz`, `.tbz2`, `.tbz`, `.txz` do not open.** They are a TAR inside a compressor and need a layered session; the extensions are deliberately no longer claimed by the plain compressors, which is a behaviour change from before DROP 05 | next format drop |
| L21 | **GZIP cannot store a non-Latin-1 file name.** RFC 1952 §2.3.1 defines the field as ISO-8859-1, so an Arabic or Japanese name is not written and the reader falls back to the archive's own name minus `.gz`. Content always round trips exactly; only the name is lost, and only for names the format cannot represent | — |
| L22 | **A TAR test cannot verify contents.** The format has no checksum over file data. Modelled as `ArchiveCapabilities.ContentIntegrityCheck` and said on screen, rather than left for the reader to assume | — |
| L23 | The registry **unions** capabilities across providers claiming the same format, so `CapabilitiesFor(Zip)` reports what *some* provider can do rather than what the resolved one will. Defensible and currently harmless — no pair disagrees in a way that matters — but it would mislead once two providers of one format differ | a later drop |
| L18 | Two archive entries that map to the same destination path are handled by the conflict policy — the second is a collision with the first. Correct, and covered by EXT-006…008, but it means "keep both" produces a renamed second copy rather than reporting the archive as malformed | — |
| L24 | `PathKey` compares path text, not identity. Two paths reaching one file through a junction, `subst` drive or UNC alias are listed twice, and the archive holds the contents twice | DROP 06 |
| ~~L25~~ | ~~Drop is Create-only; dropping an archive onto Browse does not open it.~~ **Closed in V4:** `BrowsePage` accepts file drops and opens the first dropped archive via `BrowseViewModel.OpenAsync`. A multi-archive drop remains outside this item (see L31) | Closed (implementation; live interaction under L38) |
| L26 | No drag *out*: entries cannot be dragged from NOBA Archive to Explorer | DROP 06 |
| L27 | The drag cursor shows "copy" over items that will then be refused by name. Deciding earlier would mean touching the disk on every pointer move | DROP 06 |
| L28 | ADR-0006 implementation is partial, not absent: WiX core MSI, sparse MSIX manifest/assets, native `IExplorerCommand` server, and lifecycle scripts exist. The MSI currently installs only the core GUI/CLI; it does not integrate the sparse package. Production signing and registration/live acceptance remain open under L5 | packaging completion + signing + Windows acceptance |
| L29 | The classic registry fallback is English-only because `MUIVerb` holds one string. The modern `IExplorerCommand` bridge already returns localized titles and tests English/Arabic, but its menu is not registered or acceptance-tested on this machine (L5/L38) | closed in implementation; deployment tracked by L5 |
| L30 | No single instance. Each shell action starts a new process; `ShellCommandLine.Parse` is the seam a future activation redirection would feed | a later drop |
| L31 | Batch archive actions are absent. Open, Test and both Extracts require exactly one archive | a later drop |
| L32 | `Compress to` does not avoid a name collision. The engine refuses an occupied target through the existing overwrite contract rather than the menu inventing "name (2).7z" | by design |
| ~~L33~~ | ~~Native 7Z/RAR and WinUI workspace concurrency were unverified.~~ **Closed in V4 Windows validation:** native backend concurrency tests and `EngineWorkspaceConcurrencyTests` ran with 7-Zip present; the current app suite passed without skips. The production default remains `MaxConcurrentOperations = 1`; stress behavior beyond the automated gate remains a performance question, not an untested safety claim | Closed (Windows automated gate); default 1 |
| L34 | **Sustained coverage-guided fuzzing is still open.** ZIP/TAR/GZIP have managed-format fuzz coverage; 7Z/RAR additionally have bounded, process-isolated native mutation tests (`NativeArchiveMutationTests`), but those runs are not sustained coverage-guided fuzzing and do not close THREAT_MODEL.md §6 acceptance | a sustained native fuzzing gate |
| ~~L35~~ | ~~WinUI search matched only entry names with culture-aware comparison.~~ **Closed in V4:** the Browse search box calls `SearchArchiveHandler` through `IArchiveWorkspace.SearchAsync`; the same ordinal path-aware result contract is used by the CLI. Presentation tests cover nested paths and Arabic names (`Search_finds_entries_in_any_folder`, UI-006) | Closed (source + presentation tests) |
| ~~L36~~ | ~~"Deterministic and fast search" is proven deterministic, not measured fast.~~ **Closed in DROP 11.** `docs/PERFORMANCE.md` now measures `search` against `list` at 200/2,000/20,000 entries (`scripts/benchmark-linux.sh`); they cost about the same at every scale, confirming `SearchArchiveHandler` adds no second pass. `PRF-003` turns the shape ("grows with entries scanned, not quadratically") into a repeatable allocation-ratio regression test | Closed |
| ~~L37~~ | ~~WinUI loaded the complete archive tree at open.~~ **Closed in V4:** `BrowseViewModel.OpenAsync` lists only the root directory; entering a folder requests that directory through `BrowseDirectoryAsync`, and search streams matching metadata before building only the result view. Integration browse tests and 500-vs-5,000/large-directory scale tests cover the contract. Live native archive memory/latency measurement remains under L38 | Closed (source + integration/scale tests) |
| L38 | **Focused live WinUI acceptance remains incomplete.** An early 2026-10-29 payload did fail during `MainWindow` construction (`artifacts/v4-live-gates-20261029-0615.txt`); that result was superseded the same day by the scoped native-loader fix and a successful launch of the full `NOBA Archive` window (`artifacts/v4-self-contained-launch-20261029.txt`). The 2026-11-10 source passed Windows release validation. On 2026-11-13, the built app opened and Browse, Create, and Settings were visually checked in English and Arabic at 1426×746; the branded purple surfaces and RTL layout rendered correctly. Keyboard-only use, accessibility, narrow-width responsiveness, and full operation walkthroughs still need acceptance. | focused WinUI acceptance, keyboard/accessibility, and responsiveness measurement |
| ~~L39~~ | ~~`ExtractionWriter`'s per-entry temp files have no orphan sweep.~~ **Closed in a second DROP 13 follow-up, on the user's explicit override of this row's own caution.** `ExtractionWriter`'s per-entry temp name now carries the owning PID (`.noba-{pid}-{guid}.tmp`, the same shape `ArchivePublisher` already used), and the first time a destination directory is touched any same-shaped sibling owned by a dead process is swept before this entry's own temp file opens — once per directory, not once per entry, so an archive with thousands of entries in one folder does not pay a directory listing per file. Nothing about the TOCTOU handle re-verification, the path policy, or the 2025 CVE mitigations changed; the sweep runs before a temp file is opened, never after, so it cannot be the thing a crafted entry races | Closed |
| ~~L40~~ | ~~No real process-kill test harness exists anywhere.~~ **Closed in the DROP 13 follow-up.** `RealProcessCrashTests.cs` spawns the real compiled `noba-ar` apphost as a genuine OS child process, polls (never sleeps) for the staging file and write-lock to appear, issues a real `Process.Kill(entireProcessTree: true)` (actual SIGKILL) while it is provably still writing, then runs the real `ArchivePublisher` against what that kill actually left behind — proving the sweep and lock-reclaim mechanisms survive an authentic crash, not just a hand-placed artifact | Closed |
| ~~L41~~ | ~~Native 7-Zip interop materialised an un-wipeable plaintext password string.~~ **Closed in V4:** `Reveal` decodes into a temporary `char[]`, callbacks pass it through the BSTR allocator without constructing a managed string, and callback disposal clears the array; Windows integration tests exercise the native 7-Zip path and the full validation passed | Closed (code + Windows tests) |
| L42 | **Link creation is unsupported.** `LinkPolicy.WhenInsideDestination` is reserved: `ExtractionWriter` refuses every symbolic-link and hardlink entry under every policy, including a target inside the destination. No entry is silently materialized as an ordinary file. No symbolic-link or hardlink creation call exists; a future implementation needs dedicated security review and tests. The CLI currently uses `LinkPolicy.Never` for extraction | a later drop, if real link creation is ever built |
| L43 | **Decoder memory coverage is now enforced for native LZMA, LZMA2 and PPMd methods; nested-depth is still helper-only.** A first probe incorrectly expected a 64 MiB dictionary from a tiny input; 7-Zip had reduced the actual method to `LZMA2:12` (4 KiB). The corrected fixture uses 96 MiB of synthetic data and confirms the native method properties `LZMA2:26`, `LZMA:26`, and `PPMD:o6:mem26`. Under a 1 MiB test budget, all three are refused before extraction/test writes. The backend estimates from the native `Method` metadata and also supplies the optional memory callback. These properties are untrusted: unrecognized codecs and handlers that omit method details are not covered by the estimate. Nested-depth remains inactive because no feature auto-opens nested archives. | add method-format coverage for additional shipped codecs/handlers, or constrain them with a verified process memory boundary; retain explicit unsupported coverage in T3 |
| ~~L44~~ | ~~Shell argument quoting and dash-leading shell paths lacked coverage.~~ **Closed in V4:** the native `QuoteArgument` helper has nine Windows `CommandLineToArgvW` round-trip cases; `ShellCommandLine.Parse` treats arguments after a recognized verb as paths, and presentation tests explicitly cover `-report.zip` for open and create | Closed (native + parser tests) |
| ~~L45~~ | ~~Architecture-test coverage has two unenforced gaps, no live violation found behind either.~~ **Closed in the DROP 13 follow-up.** `MemberLevelRuleTests`' sync-over-async and console-write rules now also run against `Presentation`, `Windows`, and `ShellBridge` (verified clean by `grep` before adding coverage, to avoid a false-positive failure); `DependencyDirectionTests` gained `Nothing_references_shell_bridge_back`, enforcing the other half of `ShellBridge`'s documented rule. `NOBA.Archive.App` remains unpoliced, stated in the test's own remarks, because it cannot be built from this session | Closed |

---

### The DROP 02 Windows gate — what was executed

Run on 2026-08-26 at 19:26. The engine half is closed; the screen half is not, because `app.ps1` was
not run. `validate.ps1`: 580 discovered / 574 ran / **0 failed** / 6 skipped → on NTFS the six
Mark-of-the-Web tests run, giving 580 passed. `create-gate.ps1`: **19 passed, 0 failed, 0 skipped**.

| # | Check | Proven by | Status |
|--:|---|---|:--:|
| 1 | Solution compiles on Windows (**the WinUI app is not in this solution**) | `validate.ps1` | **PASS** |
| 1b | WinUI app project compiles | `app.ps1` | OPEN |
| 2 | Application starts | `app.ps1` | OPEN |
| 3 | Browse an existing archive | eyes | OPEN |
| 4 | Test an archive | eyes | OPEN |
| 5 | Create nav item is enabled and opens the screen | eyes | OPEN |
| 6 | Create 7Z/ZIP from file / files / folder / Arabic / Unicode | `create-gate.ps1` (engine) **+** eyes (screen) | **engine PASS**, screen OPEN |
| 7 | Destination picker returns a folder | eyes | OPEN |
| 8 | Format list shows only creatable formats | `create-gate.ps1` reported 7z, zip creatable; screen OPEN | partial |
| 9 | Compression profile selection | eyes | OPEN |
| 10 | Progress appears in Operations | eyes | OPEN |
| 11–13 | Pause / Resume / Cancel | eyes | OPEN |
| 14–15 | Completed and Failed states are correct | eyes | OPEN |
| 16 | Cancellation is never reported as success | eyes | OPEN |
| 17 | Arabic / RTL layout | eyes, both languages | OPEN |
| 18 | The row says "Creating", not "Extracting" | eyes | OPEN |
| 19 | Operation destination is visible | eyes | OPEN |
| 20 | Existing-archive collision behaves as contracted | `create-gate.ps1` **+** eyes | **engine PASS**, screen OPEN |
| B | Archive exists, non-zero, right extension, re-opens, tests Valid, names survive | `create-gate.ps1` | **PASS** |

Transcripts: `artifacts/r13-windows-validation-20260826-192638.txt`,
`artifacts/create-gate-20260826-192833.txt` — **both must be committed to `artifacts/`**, or by this
file's own rule the rows above are unbacked.

`create-gate.ps1` covers the engine half of 6, 20 and all of B by building real archives and reading
them back. It cannot cover the screen: the pickers, the progress strip, the state badge and RTL need
the running app. A SKIP it prints is not a pass.

---

## 3. Drop order, dependencies and gates

| # | Drop | Depends on | Primary risk | Status | Remaining |
|--:|---|---|---|:--:|---|
| 01 | Product Baseline | — | none; audit only | `LINUX` | WinUI build + Windows cancel-on-disk + Clear finished still manual |
| 02 | Creation Engine | 01 | Create flow and Settings navigation | `WINDOWS` (engine) / `LINUX` (screen) | Current implementation and automated validation pass; live picker/progress/RTL acceptance remains under L38 |
| 03 | Archive Management | 02, 05¹ | honest capability reporting | `WINDOWS` (automated) | Full Windows R13 includes native archive-management tests; live UI acceptance remains under L38 |
| 04 | Production Extraction | 01 | conflict policy UX | `WINDOWS` (automated) | Full Windows R13 includes extraction gates; live conflict/cancel/accessibility acceptance remains under L38 |
| 05 | Format & Capability Expansion | 01 | four providers do not exist yet | `WINDOWS` (automated) | Supported-format matrix is covered in Windows R13; BZIP2/XZ and composite tar remain blocked by design |
| 06 | Security | 04, 05 | adversarial corpus needs building | `WINDOWS` (automated, partial) | Windows R13 and bounded process-isolated mutation tests pass; sustained 7Z/RAR fuzzing (L34) remains open |
| 07 | Archive Intelligence (no AI) | 05 | large-archive listing performance | `WINDOWS` | Lazy directory browsing and path-aware search are implemented and covered by tests (L35, L37); live UI acceptance remains under L38 |
| 08 | Shell Integration | 02, 04, packaging | signed deployment and Explorer policy | `PARTIAL` | Core MSI builds; sparse MSIX and lifecycle scripts exist. Production signing, integrated deployment, and Explorer acceptance remain open under L5 |
| 09 | Operations Center | 02, 03, 04 | concurrency; queue is currently `MaxConcurrentOperations = 1` | `WINDOWS` (automated) | Current Windows R13 covers queue and workspace behavior; live progress, cancellation, and accessibility acceptance remain under L38 |
| 10 | Windows UX | 02, 04, 07, 09 | live screen acceptance | `PARTIAL` | Current source builds and automated tests pass; live picker, progress, RTL, accessibility, and Explorer checks remain open under L5/L38 |
| 11 | Performance and Scale | 05, 07 | must measure, not guess | `WINDOWS` (partial) | Current x64 payload benchmarked on 2026-11-05 at 200/800/3,200 native 7Z entries; R17/R18 remain indicative single-run evidence. Repeated runs, larger sizes, RAR, and UI responsiveness remain open; see L38 and `docs/PERFORMANCE.md` |
| 12 | Recovery and Failure Safety | 03, 04, 06 | fault injection needs a seam | `WINDOWS` | Real process-kill harness and per-entry orphan sweep are covered; WinUI startup now also invokes `SweepOrphans()` (`src/NOBA.Archive.App/App.xaml.cs`). The current Windows Release validation passes |
| 13 | Release Security Audit | 06, 12 | hostile review of everything | `WINDOWS` (automated) | Windows Release validation passes; L34 sustained native fuzzing and L5/L38 production deployment and live UX acceptance remain open. L42 remains intentionally unsupported; L43 now guards LZMA/LZMA2/PPMd method memory, while other codec estimates and nested-depth remain open. L39/L40/L41/L44/L45 are closed. |
| 14 | Product Polish | 10 | must not redesign | `PARTIAL` | Brand assets are integrated; keyboard, accessibility, narrow-width, and full live workflow acceptance remain open under L38. |
| 15 | Release Candidate | all | evidence, not optimism | `PARTIAL` | 2026-12-05 checkpoint: Windows R13 and x64 evaluation payload pass; production signing, installer lifecycle, Explorer, complete live UX, ARM64 execution, sustained fuzzing, product terms, and BuildStamp refresh remain open. |

¹ **Recommended adjustment, not a change to your order.** DROP 03 (management) needs the provider
capability model that DROP 05 defines, otherwise the UI has to hardcode "7z can add, RAR cannot" —
exactly the scattered format checks DROP 05 forbids. Two options, your call at the time:
either pull the *capability contract* (not the new providers) forward into DROP 02, or run 05 before
03. Everything else follows your order as written.
**Resolved:** the capability contract was pulled forward into DROP 02 as `FormatCapabilityReport`,
so DROP 03 no longer depends on DROP 05 for it. The dependency column above is left as written
because DROP 03 still benefits from more than three formats to be honest about.

**A second dependency worth naming now:** DROP 08 needs packaging that does not exist yet
(ADR-0006 specifies a sparse package for the shell menu). Either DROP 08 absorbs the installer work
or it is lifted into its own drop when we reach it.

---

## 4. Per-drop contracts

Each drop is finished when its **exit criteria** are met — not when the code compiles.

### DROP 01 — Product Baseline
- **Scope:** audit only. WinUI build, preflight, open/browse, test, extraction, progress, pause,
  resume, cancel, destination, history, clear finished, Arabic/English, ResourceGuard, both
  extraction paths, existing tests. Fix real defects found; record optional gaps.
- **Exit:** this document's §2 verified and signed off; WinUI build PASS on Windows; no known
  unfixed defect in the audited list.
- **Evidence:** `validate.ps1` transcript + `app.ps1` transcript + this file.

### DROP 02 — Creation Engine
- **Scope:** Create screen (closes L1), files + folders, multi-selection, destination and name,
  collision policy, compression level/method/store, recursion, empty directories where the format
  keeps them, Unicode and Arabic, long paths, large input sets, progress, pause, cancel, partial
  output cleanup, disk-full, permission and lock failures.
- **Must not:** create a second engine; `CreateArchiveHandler` and the existing provider builder are
  the only creation path.
- **Exit:** creation runs through the Operation Queue reporting source, destination, state, progress,
  bytes, files, errors, result; tests for normal, empty directory, Arabic, large input, cancellation,
  failure, collision, invalid destination; no timing-based assertions.

#### The Create workflow as built

1. **Choose inputs.** Add files (multi-select) or a folder; the same path twice is added once, case-
   insensitively. Remove one, or clear all.
2. **Choose a destination folder** and **type a name.** The extension is *not* what was typed — it is
   the chosen format's, so naming an archive `backup.zip` and picking 7Z produces `backup.7z`.
3. **Choose a format.** The list is the formats this build can genuinely write, asked of the provider
   registry: no native `7z.dll`, no 7Z in the list. RAR is never in it (ADR-0004).
4. **Choose a compression profile** — Fast, Balanced, Maximum compression, Smallest size. `Custom` is
   deliberately absent: it is what the model *reports* after a manual level, not something to pick.
5. **Solid** is offered only when the format supports it, disabled with a reason when it does not, and
   cannot be switched on regardless — a ticked box the backend ignores is worse than no box.
6. **Start.** The button is enabled only when nothing blocks it, and the line beneath it names the
   blocker: no inputs, no destination, no name, or nothing this build can create.
7. **Watch.** The creation is enqueued on the same Operation Queue as extraction and testing, and
   appears in the same history, typed `Create`, carrying its destination. Pause is offered because the
   create handler genuinely honours it — between entries *and* inside a single large file, through the
   `PausableStream` wrapping each source.
8. **Result.** Completed, Cancelled or Failed, read back from the queue rather than inferred. A null
   outcome means "did not complete", which is two different things to a user; reporting a cancellation
   as a failure sends somebody looking for a fault that was their own decision.

**Collision.** An existing archive is refused before a byte is compressed, reported as a collision
rather than a mysterious failure, and replaced only after the user ticks Overwrite. That consent is
spent on success and reset whenever the target changes, so agreeing to replace one file never carries
silently to the next.

**Formats this build can create:** 7Z (when `7z.dll` is present) and ZIP. Nothing else — and the list
is derived, not written down, so it shrinks honestly on a machine missing the native library.

### DROP 03 — Archive Management
- **Scope:** add files/folders, update, replace, remove, rename, move where supported; integrity
  preserved; test-after-modify where appropriate; UX distinguishes in-progress / success / cancelled
  / failed / partial.
- **Must not:** fake a capability a provider does not have.
- **Exit:** every operation gated on real provider capability; integration and negative tests;
  a partial failure is reported as partial, never as success.

#### What this drop built

This row sat `TODO` for longer than it should have: the Application-layer work and the WinUI wiring
were actually done earlier in this engagement (`ManageArchiveHandler`, committed 2026-10-14), but this
file was never updated to say so — discovered only when research for a later session turned it up.
Recorded here now, together with what this session actually added to close the gap.

- **Already in place (2026-10-14, not previously reflected here):** `ManageArchiveHandler` (Application)
  adds, removes and renames entries by rewriting the archive — open old archive read-only, restage every
  surviving entry (skipping removals, remapping renames through the same `ArchivePath.TryCreate`
  traversal-safety gate extraction uses), build a fresh archive from that plus whatever is being added,
  publish atomically through `IArchivePublisher`. No provider mutates an archive's bytes in place
  anywhere in this codebase, so "update" is answered the same way "create" already is. Registered in DI
  next to `CreateArchiveHandler`/`ExtractArchiveHandler`; `FormatCapabilityReport.CanUpdate/CanRemove/
  CanRename` report it honestly per format (true for ZIP/7Z/TAR via rewrite, false for GZIP/RAR — GZIP
  has no `AddEntries`, RAR is permanently read-only by ADR-0004). Wired into the WinUI app
  (`EngineWorkspace.StartManage`, `BrowseViewModel`'s capability-gated Add/Remove/Rename commands,
  `ConfirmDialog`/`RenameDialog`). Tested by MAN-001..010 (Integration) and UI-013..020 (Presentation).
- **Added this session:** the one surface that work never got — a CLI verb. `noba-ar manage <archive>
  [<inputs...>] [--remove <path[,path...]>] [--rename <from=to[,from=to...]>]` calls the same handler
  the WinUI app uses, through the same `CreateHostServices`/`OperationIdFactory` path `create` already
  follows (no `IOperationQueue` involvement — consistent with the CLI's one-command-per-process model).
  `--remove`/`--rename` follow the exact comma-separated-list convention DROP 07's `--ext` already
  established, rather than inventing a second one. New tests: 6 CLI-level facts
  (`tests/NOBA.Archive.Cli.Tests/ManageCommandTests.cs` — usage errors, a bad path/rename pair named in
  the error, and a full add+remove+rename round trip through the CLI alone) and PAR-008
  (`DualSurfaceParityTests.cs`) proving the CLI and the engine produce the identical rewritten archive
  for the same request.
- **Also fixed:** `docs/ARCHITECTURE.md`'s Application-layer table still named a design that was never
  built (`AddToArchiveHandler`/`RemoveFromArchiveHandler` as two handlers) instead of the one that
  actually ships (`ManageArchiveHandler`, a single rewrite pass) — corrected to match the real code.
- **Left open, named rather than silently dropped:** the rewrite strategy has never been exercised
  against the native 7Z backend — `7z.dll` is not present on this Linux build machine, the same gap
  L33/L34 already disclose for concurrency and fuzzing. A Windows run is still needed before this can
  move past `LINUX`.

### DROP 04 — Production Extraction
- **Scope:** extract all / selected / here / to…; folder picker; destination display; overwrite,
  skip, rename conflict policy in the UI; nested directories, Unicode, Arabic, long paths, large
  files and archives; progress, pause, resume, cancel.
- **Exit:** cancellation is real — state `Cancelled`, no false `Completed`, **no continued disk
  writes**, deterministic partial-output behaviour; pause stops output, not just the badge; both
  extraction paths tested; the Windows cancel-on-disk gate from DROP 01 closed here if still open.

#### The extraction workflow as built

1. **Extract all** or **Extract selected** opens one dialog rather than a bare folder picker. It shows
   the archive, what is being extracted, the destination once chosen, and what should happen to a file
   already there. Nothing is written until Extract is pressed, and the button stays disabled until a
   folder has actually been named.
2. **The conflict policy is one product decision, listed once** in `ExtractPlanner.Policies` and passed
   through the workspace seam as a `ConflictPolicy` — the same value `noba-ar --conflict` takes. A
   future "NOBA → Extract to…" verb calls the same method with a policy of its own; there is no second
   place to add one.

   | Policy | What happens | Existing file |
   |---|---|---|
   | **Ask** *(default)* | one dialog per collision, with "apply to all" | untouched unless the person says otherwise |
   | Keep the existing file | entry skipped, counted in `EntriesSkipped` | untouched |
   | Keep both | the incoming entry gets a new name | untouched |
   | Replace | the entry is overwritten | **replaced** |
   | Stop | the operation fails at the first collision | untouched; what was written before it stays |

   A destination **directory** that already exists is never a conflict — that is the normal case. Only
   a colliding **file** is a decision.
3. **Cancelling** is now a state of its own. Pressing Cancel moves the badge immediately, the writer
   unwinds, and the badge becomes Cancelled when it has. Work that runs to the end after Cancel was
   pressed is still reported Cancelled — never Completed.
4. **Partial extraction is a fact, not a failure to hide.** Files written before a cancellation or a
   Stop remain; no temporary file survives under a name that looks like content.

### DROP 05 — Multi-Format Platform
- **Scope:** audit and complete provider support; build the provider capability model; TAR / GZIP and
  the other formats the architecture already intends.
- **Must not:** scatter format checks through WinUI; claim unsupported functionality.
- **Exit:** a capability model the UI consumes to enable/disable operations; architecture test
  forbidding format checks in the App project; per-format integration tests; `FORMAT_SUPPORT.md`
  updated so "Supported" means "a test proves it".

### DROP 06 — Drag & Drop Experience

> **Numbering note.** This plan already had a "DROP 06 — Security" below, written before the drag and
> drop work was scheduled. The delivered DROP 06 is this one; the security drop keeps its content and
> is renumbered when it is scheduled. Two sections briefly share a number rather than a plan quietly
> disagreeing with the build stamps.

- **Objective:** drag files and folders from Windows Explorer into the Create screen, as a native
  desktop gesture rather than a second way to run the picker.
- **Architecture:** `CreatePage` resolves `DataPackageView` → `StorageItems` → `IStorageItem.Path`
  and hands strings to `CreateViewModel.AcceptDrop`. Every rule lives in the view model, which has
  no WinUI dependency and is tested where WinUI cannot be built. No second creation pipeline: a
  dropped path and a picked path are indistinguishable by the time the engine sees them.
- **Accepted inputs:** one file, many files, one folder, many folders, and any mixture. A folder
  becomes exactly one input — `ARC-058` fails the build if a WinUI source enumerates a directory, so
  a folder of thirty thousand files costs what a folder of three costs. Nothing is read or copied;
  the drop transfers path references only.
- **Duplicate policy:** never listed twice, in one drop or against the existing list. `PathKey` folds
  case and separators and drops one trailing separator, so `C:\Docs\File.txt`, `c:\docs\file.txt` and
  `C:\Docs\File.txt\` are one path. It deliberately does not resolve `..`, junctions or `subst` —
  that needs the disk, and the comparison must answer identically on the test machine (see L24).
- **Invalid item policy:** each item is judged alone and the good ones are kept. Refusals are
  `NotAFilesystemItem`, `Unreachable`, `AlreadyListed`, `SelfTarget`; the most serious reaches the
  screen as one localized sentence, never an HRESULT. A plain duplicate is silent when the drop added
  something else.
- **Self-target:** the archive being written is refused as its own input, by exact path only.
- **GZIP behaviour:** more than one input with a single-member format blocks Create with
  `CreateBlocker.TooManyInputsForFormat`. The condition is the absence of
  `ArchiveCapabilities.AddEntries`, not the format's name — so it is not a drag-and-drop rule, it
  applies to picker-added files identically, and it lifts the moment a multi-member format is chosen.
- **RTL:** the zone mirrors with the shell; Arabic text is product text, not a translation layer.
  Paths stay LTR and isolated. A dropped path is stored byte for byte — not reversed, reshaped or
  normalized, or the file will not be found.
- **What a drop never changes:** destination, name, format, profile, solid, encryption, overwrite.
  Only the input collection moves, and creation still happens only when Create archive is pressed.
- **Test coverage:** `DragDropTests` DD-001…DD-023 (Presentation, no timing-based tests, filesystem
  injected); `ARC-058`/`ARC-059` guard the no-walk rule and prove it fires.
- **Windows verification status:** **NOT VERIFIED.** The engine suite is green on Linux; the WinUI
  shell has not been compiled and the gesture has not been performed. `scripts/dragdrop-gate.ps1`
  builds both, lays out awkward material, and walks the 20 manual steps.
- **Known limitations:** L24 (text-only path comparison), L25 (Create-only target), L26 (no drag
  out), L27 (the cursor cannot promise acceptance before the drop).

### DROP 08 — Windows Shell Integration

- **Objective:** right-click a file or folder in Explorer and reach NOBA Archive's real actions.
- **Architecture:** `ShellSelection` → `ShellMenuBuilder` (capability report in, menu out) →
  `ArchiveActionRequest` → `ShellLauncher` (executable + `string[]`) → `noba-ar.exe` or
  `NOBA.Archive.App.exe` → `ShellCommandLine.Parse` → `ShellRequestSeed` → the existing
  `IArchiveWorkspace`/`OperationQueue`. One engine. `ARC-060` fails the build if anything under
  `Core/Actions` names a handler, provider, queue or ResourceGuard.
- **Actions:** Open, Test, Extract here, Extract to…, Compress to *FORMAT* (one line per creatable
  format), Create archive…
- **Capability rules:** every line derives from `FormatCapabilityReport`. RAR shows Open/Test/Extract
  and can never show Compress to RAR; BZIP2 and XZ appear nowhere; GZIP is disabled with a reason on
  a multi-member selection. The single-member rule is `PermitsMemberCount`, with exactly one
  implementation shared by the menu, the Create screen and the CLI — `SHELL-025` asserts they agree.
  **The parameter is members, not clicks (D7):** `ShellSelection.MemberCount` reads
  `ShellItem.IsDirectory`, which Explorer supplies, so a folder counts as `Many` without anything
  touching the disk. The complete 13-row selection matrix is measured in `docs/DROP08_REAUDIT.md`
  §14.2. `PermitsInputCount` survives as a thin adapter over the same method and still carries the
  clicks assumption; `CreateViewModel.Blocker` is its last caller and the debt is recorded in §14.3.
- **One action contract:** `ShellInvocations.For(action)` is the only definition of what an action
  runs. `ShellLauncher.PlanFor` fills its slots, `noba-ar shell-manifest` publishes them as tokens,
  and `shell-register.ps1` translates tokens to registry substitutions — none of them composes a
  command. `SHELL-054` compares manifest to model per entry; `SHELL-054b` and `SHELL-072` hold the
  script to translation only.
- **The resolver verb:** two argument shapes — a containing folder and a suggested archive name — are
  computed from the selection and cannot be expressed as a registry substitution. Those entries
  register as `noba-ar shell <entry-id> <selection>`, which rebuilds the selection, re-asks
  `ShellMenuBuilder` and dispatches through the same `ShellLauncher` path in-process. `SHELL-066`…
  `SHELL-073` are its inventory.
- **Registration scope:** each entry carries a `ShellScope` (`Archives` / `Files` / `Folders`) decided
  in Core from the capability model; the installer spells it as `SystemFileAssociations\<ext>`, `*`
  and `Directory`. Archive verbs are no longer registered on every file (D5), and *Compress to GZIP*
  is not registered on folders. `MultiSelectModel` comes from the command shape: `Player` with `%*`
  for whole-selection entries, `Single` for the rest (D4).
- **Create archive… seeds** `CreateViewModel.AddInputs`, the same method the picker and the DROP 06
  drop zone use, so duplicate folding comes free (`SHELL-028`).
- **Security:** there is no command string, so there is nothing to escape — `ShellLaunchPlan` is an
  executable plus an argument list, and `SHELL-024` asserts `cmd.exe` and `powershell` never appear.
- **Performance:** menu construction touches nothing. `ARC-061` forbids any filesystem call under
  `Core/Actions`; `SHELL-021` counts probe calls to prove it.
- **Installation:** `noba-ar shell-manifest` generates `scripts/shell-verbs.json` from the one
  manifest in Core; `scripts/shell-register.ps1` reads it in both directions. `SHELL-023` asserts
  uninstall removes exactly what install creates, deepest first.
- **PARTIAL — ADR-0006's mechanism is not built.** No WiX project, no `AppxManifest`, no
  shell-extension project, and no signing certificate; a sparse package will not register unsigned,
  and a COM handler cannot be compiled on the build machine. `shell-register.ps1` writes the classic
  `ContextMenuHandlers` entries — which ADR-0006 already names as the Windows 10 fallback — so **on
  Windows 11 the entry lands under "Show more options"**. ADR-0006 is unchanged and still the plan of
  record.
- **Registration defect, found and fixed on Windows:** the provider-based script appeared to hang.
  Traced: `Set-ItemProperty` on a path containing the literal `*` class key resolves the wildcard
  against all 801 subkeys of `HKCU\Software\Classes`, and the cost compounds per segment — 35 ms
  without `*`, 24,693 ms at depth 3, 840,771 ms at depth 5, no return at depth 6. `New-Item` was not
  the cause (75 ms). Fixed by using `Microsoft.Win32.Registry` throughout, with read-back
  verification and stray-entry detection. Guarded by `SHELL-032`…`SHELL-037`.
- **SHIPPING TARGET, NOT YET MET.** DROP 08 ships when NOBA Archive appears in the **Windows 11
  modern context menu, above "Show more options", as the "NOBA Archive" submenu** (OPEN-6). The
  classic `ContextMenuHandlers` registration built in Phase 2 lands **under** "Show more options" and
  is compatibility/fallback only. Closing this is SHELL-063/064/065 and SHELL-W1/W2 on the packaging
  track — Phase 5, not started.
- **Windows verification status:** **PARTIAL.** `validate.ps1` PASS (724 tests, 0 failed, 6 skipped)
  and both solutions build; the WinUI shell builds and the registration hang is diagnosed and
  repaired. The 34-step Explorer gate has **not** completed, and `%*` / `MultiSelectModel` have
  **never been observed on Windows** (SHELL-L8) — that is the first thing the gate must measure.
  `scripts/shell-gate.ps1` builds both solutions, generates the manifest, registers, and walks the 34
  manual steps including unregistration.
- **Test inventory:** SHELL-001…037 (model, script shape), SHELL-054…054c, 055…059b, 062 (Phase 1/2
  contracts), **SHELL-066…073** (the resolver verb, the script's translation, and malformed-selection
  safety). SHELL-060/061 are Phase 3; SHELL-063/064/065 are Phase 5.
- **Phase 3 result: PASS.** SHELL-060/061/074/075/076/077/078 all green. SHELL-075 was red on
  discovery — a folder named `Project.Alpha` proposed `Project.zip`, colliding with `Project.Beta` —
  and was closed by carrying `ShellItem` on `ArchiveActionRequest.Inputs` so the directory flag
  Explorer supplies is read rather than guessed from the input count. Same correction as D7, one layer
  down; no filesystem access added. `docs/DROP08_REAUDIT.md` §16.
- **Four separate gates, not one:** MODEL ✅ · REGISTRATION ⚠️ · WINDOWS CLASSIC RUNTIME ⚠️
  **executed 2026-08-28, INCOMPLETE** · WINDOWS 11 MODERN MENU ❌ not implemented.
- **The classic surface cannot compress a multi-selection, and that is now measured rather than
  suspected.** 15/15 automated gate checks pass on Windows 11, including SHELL-075. Manual M7 and M8
  fail because `%*` delivers nothing — and the obvious fix, `"%1"` with `MultiSelectModel = Player`,
  was measured to launch **one process per file**, which would make three archives instead of one
  (D4/SHELL-057). `SelectedPaths` therefore has no correct spelling on surface B.
  **`IExplorerCommand` (ADR-0006) is required, not preferred** — it receives an `IShellItemArray`.
  Four options with costs in `docs/DROP08_REAUDIT.md` §20; the decision is not made and no product
  code has been changed.
- **Phase 4 gate:** `scripts/shell-gate.ps1`, rewritten around SHELL-W3…W10 — **15 automated checks**
  that read the registry and run the command it actually contains, plus **9 manual steps** for what
  only eyes can settle. The old 34-question version was never completed once; most of what it asked a
  person to eyeball was a registry read. Guarded by SHELL-079/080/081. `docs/DROP08_REAUDIT.md` §17.
- **PHASE 5 DECIDED 2026-08-28:** it starts from ADR-0006 and the **modern Windows 11 surface that
  receives `IShellItemArray`** — not from patching the classic registry. Option A (restricting the
  classic surface) was considered and **not taken**; surface B stays as ADR-0006 always described it,
  the Windows 10 fallback, with `SHELL-L8` documented rather than disguised. The mechanism closes
  SHELL-L2, L8 and L9 structurally, and supplies `IsDirectory` from the shell. Blocker: a sparse MSIX
  will not register unsigned — a dev certificate unblocks gating, Phase 6 owns procurement. Shape and
  open questions: `docs/DROP08_REAUDIT.md` §21. **Not started.**
- **Known limitations:** SHELL-L1…L10 in `docs/SHELL_INTEGRATION.md`.

### DROP 06 — Security
- **Scope:** traversal, destination escape, absolute paths, `../`, Windows reserved names, invalid
  filenames, symlink/reparse, bombs, expansion, resource and disk exhaustion, oversized entries,
  malformed and corrupt archives, encrypted archives, password handling, temporary files, partial
  output cleanup.
- **Exit:** adversarial corpus in the repository; ResourceGuard strengthened, never weakened; no
  password in any log, description, history entry or diagnostic; **NOBA fails safely** is
  demonstrated, not asserted.

#### What this drop found, rather than built

Most of Scope's named shapes — traversal, destination escape, reserved names, symlink/reparse,
bombs, oversized entries — were already covered by `SEC-001…023` before this drop opened (Security
+ Integration suites, all passing). What THREAT_MODEL.md's own §6 acceptance gate named and nothing
in the repository yet proved were three specific items, closed here:

1. **Resource and disk exhaustion, the part that reads real free space.** `DiskSpaceEstimator`
   (`NOBA.Archive.Application.Policies`) existed and was registered in the container, but was never
   called — `ResourceGuardTests.cs` only ever checked a fixed configured ceiling, never the
   destination volume's actual free space. `EXT-017` now wires it into `ExtractArchiveHandler`
   (refuses before a byte is written when the declared uncompressed total exceeds free space, no
   override — THREAT_MODEL.md T3 is explicit that this one never asks). `CRT-014…016` and
   `EXT-018…019` cover the write-path half of the same risk — disk-full mid-write, access-denied,
   and a locked source — injected at the one seam (`IFileSystem`) a real OS failure would actually
   arrive through, since none of the three can be provoked deterministically on a shared build
   machine. All five leave nothing behind: no partial archive, no orphaned staging file.
2. **"A fuzz run over ZIP/7Z/TAR/RAR parsing completes with no crash and no unhandled exception"
   had never been run.** `FUZ-001…003` (`ManagedFormatFuzzTests.cs`) now feed a seeded, deterministic
   corpus of scattered bit-flips, random byte blocks and truncations — 300 mutations per format,
   through both `TestAsync` and `ExtractAsync` — into ZIP, TAR and GZIP, the three managed formats
   that need no native library. Pass criterion is the gate's own wording: a mutation may be refused
   (`ArchiveOperationException`/`OperationCanceledException`), never anything else. 1,800 mutated
   parses, zero crashes. 7Z and RAR parse through `7z.dll`, which does not exist on this build
   machine — recorded as **L34** rather than silently counted as covered by the ZIP/TAR/GZIP result.
3. **"No path writes to the destination outside the extraction writer" was true, but unenforced.**
   A scratch probe confirmed it empirically — zero write-oriented `File`/`Directory`/`FileStream`
   member references anywhere outside `NOBA.Archive.Infrastructure` — and
   `Nothing_outside_infrastructure_writes_to_the_filesystem_by_path` (Architecture.Tests) now locks
   it in as a real, currently-passing test across every other assembly including the two the
   existing blanket `Does_not_touch_the_filesystem_directly` rule has to leave out (the CLI and the
   native backend both legitimately read via `File.Exists`/`File.ReadAllText`).
4. **"The redaction test passes for every logging sink" was proving the wrong thing.**
   `RedactingLoggerProvider` had its own passing unit tests (`RedactionTests.cs`), but neither real
   composition root — `CliApplication.CreateHostServices` nor `App.xaml.cs`'s `services.AddLogging()`
   — ever called `AddRedaction`, and no real sink was registered anywhere either, so the gap was
   silent. `CreateHostServices` now takes an optional `configureLogging` parameter and wraps every
   provider, including one added through it, before returning — `SEC-024`
   (`CompositionRootRedactionTests.cs`) drives the real static factory with a fake sink and proves a
   password never reaches it. `App.xaml.cs` gets the same fix; it is **WinUI-only and cannot be
   compiled or exercised from this build machine**, so it is reviewed by inspection against the
   pattern the CLI now has test coverage for, not claimed as tested.

**Also found and fixed, outside this drop's scope but discovered while gathering its evidence: a
genuine race in DROP 09's `OperationQueue.DisposeAsync`.** Running the full suite repeatedly (the
same discipline DROP 09 itself used) surfaced
`Disposing_cancels_both_running_and_still_queued_operations` failing roughly one run in five —
`SemaphoreSlim.WaitAsync` races a slot becoming available against its cancellation token firing, and
during shutdown either can win; a queued operation could win that race and run to completion instead
of being cancelled. `OperationQueue.RunAsync` now checks the shutdown and per-entry cancellation
tokens directly after acquiring a slot (the derived linked token's own cancellation lagged behind its
sources by a few scheduler steps, which is why a first fix attempt checking it instead of the sources
did not hold up under repetition) and releases the slot instead of starting work. Confirmed against
375+ repeated runs of the specific scenario (the race itself re-triggered in roughly 40% of them) and
three full-suite runs, zero failures. This changes production code DROP 09 shipped, not DROP 06's own
scope, so it is called out here rather than folded silently into either drop's narrative.

### DROP 07 — Archive Intelligence Without AI
- **Scope:** search by filename and path, extension/type/size/date filters, sorting, multi-selection,
  entry and archive metadata, ratios, CRC, counts, properties; large-archive browsing without
  loading everything into the UI; correct Arabic and Unicode matching.
- **Exit:** deterministic and fast search; application-level contracts a future Intelligence layer
  can extend without touching the archive core. **No AI in this drop.**

#### What this drop built

`docs/ARCHITECTURE.md` named `SearchArchiveHandler` ("metadata-only search over the entry index —
never extracts to match a name") since before this drop opened, and nothing had ever implemented it.
This drop builds it, in the Application layer beside `ListArchiveHandler`, and exposes it two ways:

1. **`SearchArchiveHandler`** (`NOBA.Archive.Application.Handlers`) filters `ArchiveEntry` metadata
   only — name/path substring (ordinal, case-insensitive, matched against the *full* displayed path,
   not only the file name — the literal "filename and path" the Scope line asks for), extension, entry
   kind, uncompressed-size range, and modified-date range, every filter ANDed together. A sort
   (`SearchSortKey`: path, name, size, compressed size, modified, ratio) is optional and always
   tie-broken by path (ordinal), so a repeated identical request returns the identical order every
   time — "deterministic" proven by `SRC-006`, not assumed. `StreamAsync` yields matches one at a
   time via `IAsyncEnumerable<ArchiveEntry>` and holds nothing else; `HandleAsync` buffers only the
   *matched* subset (never the whole archive) when a sort needs to see every match before placing the
   first one — `SRC-008` proves both sides agree and that a consumer can abandon the stream early
   without throwing. A rejected entry (traversal, say) still matches a metadata filter — `SRC-010`
   searches for `.exe` across a hostile archive and finds one planted behind `../`, because the filter
   reads `DisplayPath`/`RawPath` rather than requiring `Path` to be set, which is what lets a security
   sweep find what extraction would have refused anyway.
2. **`ArchiveEntry.CompressionRatio`** (entry-level, same null-when-zero convention as the existing
   `ArchiveStatistics.CompressionRatio`) — the one piece of "ratios" the Scope line asked for that did
   not already exist somewhere on the model. CRC, counts, dates, attributes, and archive-level ratio
   were already there.
3. **A CLI `search` verb** (`--name`, `--ext`, `--kind`, `--min-size`/`--max-size`,
   `--modified-after`/`--modified-before`, `--sort`, `--desc`) — the same handler the desktop app will
   eventually call into, proven end to end rather than only unit-tested in isolation (`PAR-007`,
   ADR-0009's "one engine, two surfaces").

**Deliberately not done, and why — see L35, L36, L37 for the full write-up:** the existing WinUI
`BrowseViewModel` search (name-only, culture-aware) was left exactly as it was rather than widened to
also match path, because its own comment already explains that the culture-aware comparison is
deliberately scoped to a display name and never a path — folding ordinal path-matching into the same
keystroke-driven field would mix two comparison semantics behind one text box rather than extend it
safely. No benchmark exists proving search is *fast* against a large archive — only that it is
deterministic and that it does not materialize more than the matched subset. And the WinUI tree itself
(`ArchiveNode.BuildTree`) still loads every entry at open time regardless of search; the new handler
honors "without loading everything into the UI" at the Application-layer contract, not yet inside the
screen that will eventually call it.

### DROP 08 — Shell Integration
- **Scope:** one `NOBA` entry with a concise, context-aware submenu; correct executable path and
  arguments; multi-selection; quoted, Unicode, Arabic and long paths; Explorer refresh; startup;
  errors; uninstall and cleanup.
- **Must not:** duplicate archive logic in shell code — it calls the existing contracts.
- **Exit:** verified on real Windows. Cannot be validated on the build machine at all.

### DROP 09 — Operations Center
- **Scope:** type, archive, source, destination, state, progress, files, bytes, speed, remaining,
  start, duration, error, result; deterministic states; pause/resume/cancel/clear; concurrency if the
  architecture allows; failure isolation; shutdown behaviour; history.
- **Exit:** the engine owns state and the UI never becomes the source of truth; stress tests for
  multiple operations.

#### What this drop found, rather than built

Most of the field list in Scope was already true when this drop opened: `OperationSnapshot` /
`OperationProgress` already carry type, description (the archive), destination, state, progress,
items/bytes done and total, instant and average speed, ETA, start/finish timestamps and the derived
duration, and error — none of it invented for this drop, all of it read from `IOperationQueue.cs` and
`OperationProgress.cs` as they already stood. `OperationsViewModel` (Presentation) already tracks more
than one operation independently and correctly — `OPS-023` proved that before this drop touched
anything. "History" is the queue's own entry dictionary, already kept until `RemoveFinished` is called.
So the open question this drop actually had to answer was the one named in this table's own **Primary
risk** column: concurrency, and specifically whether `OperationQueue` — built around a `SemaphoreSlim`
sized to `MaxConcurrentOperations` since DROP 01 — can truly be given more than one slot, or whether
`MaxConcurrentOperations = 1` is load-bearing and not just the shipped default.

**Answer, with evidence.** The scheduler itself tolerates any slot count: `OPQ-025` (Application.Tests)
proves three fake operations genuinely overlap — not merely "never exceed the cap" (`Honours_the_
concurrency_limit` already covered that) but actually *reach* three concurrent, by making every one of
them wait for the other two to arrive before any may proceed, so a queue that quietly serialised them
would hang the test rather than pass it by accident. `OPQ-026` proves one operation failing while two
siblings are genuinely mid-flight does not touch them — each ends in exactly the state its own work
earned. `OPQ-027` proves `DisposeAsync` cancels both a running operation and one that never reached the
slot gate, and returns rather than hanging. These three joined `OPQ-019…024` in
`OperationQueueTests.cs`; Linux run: 38/38.

That is the scheduler against fake delegates. Whether the *real* handlers — resolved once as singletons
by `AddNobaArchiveEngine`, `CreateArchiveHandler`, `ExtractArchiveHandler`, and the `IArchiveProviderRegistry`
/ `IFormatDetector` underneath them — tolerate two callers at the same moment had never been asked.
`OPX-017…019` (`OperationLifecycleTests.cs`, Integration.Tests) ask it: two real creations, and two real
extractions, each pair enqueued on the real `IOperationQueue` with `MaxConcurrentOperations = 2` and
released from the same rendezvous gate so neither can start before the other has arrived, each produce
correct, non-cross-contaminated output; and a real extraction failing on a missing archive, released
from the same gate as a real sibling extraction that is genuinely running at that moment, leaves the
sibling to finish correctly. All three are against the managed ZIP provider, for the reason
`CreationMatrixTests`/`ExtractionMatrixTests` already give: it needs no native library, so these run
unconditionally. Linux run (whole Integration suite): 183/183, 6 skipped.

**What is still not proven, and is not claimed to be.** `EngineWorkspace` (`NOBA.Archive.App`) is the one
place that actually parks concurrent outcomes by operation id (DEBT-06's `_outcomes` / `_testResults` /
`_created` / `_managed`), and it cannot be compiled or referenced from a test on this build machine —
the same WinUI restriction previously tracked as DEBT-10, now behaviorally covered for Mark of the Web by `EngineWorkspaceMarkOfTheWebTests`. `OPX-017…019` prove the identical concurrency pattern — a
`ConcurrentDictionary<string, TOutcome>` written from concurrently running queue-driven work and read
once by the caller that awaited it — is safe; they do not and cannot exercise `EngineWorkspace` itself.
And the native backend's own thread safety under two simultaneous `IInArchive`/`IOutArchive` handler
objects (`SevenZipLibrary.CreateObject`, `src/NOBA.Archive.Backends.SevenZip`) has no automated coverage
anywhere in this repository and cannot get any from Linux, where `7z.dll` does not exist to load. Both
are recorded as **L33** rather than assumed either way.

**Decision: the shipped default stays `MaxConcurrentOperations = 1`.** Nothing above argues for raising
it — the comment that has stood on `OperationQueueOptions` since DROP 01 (compression already saturates
every core) is unaffected by any of this, and the native-backend half of L33 is a real reason not to
turn concurrency on by default before a Windows run exists to check it. What changed is that "if the
architecture allows" now has an answer for the half of the architecture Linux can test: it does, with
evidence, for the managed providers; it is unverified, honestly, for the native one.

### DROP 10 — Windows UX
- **Scope:** drag files/folders/archives in, contextual actions, keyboard shortcuts, copy/paste,
  confirmations, dialogs, progress, notifications, empty states, errors, responsiveness; Settings
  screen (closes the rest of L1).
- **Must not:** put business logic in code-behind.
- **Exit:** English and Arabic, LTR and RTL, technical paths LTR, consistent digits, keyboard
  accessible, NOBA visual identity intact.

### DROP 11 — Performance and Scale
- **Scope:** thousands to tens of thousands of entries, large archives and files, many small files,
  deep nesting, Arabic and mixed Unicode, slow and fast disks, limited memory. Measure startup,
  open, list, search, extract, create, update, memory, UI responsiveness.
- **Exit:** decisions backed by measurements; regression tests on the boundaries that matter;
  correctness, security, cancellation, pause and architecture unchanged.

#### What this drop built

- **`scripts/benchmark-linux.sh`** — the Linux counterpart to the pre-existing, Windows-only
  `scripts/benchmark.ps1`. Times `create`/`list`/`search`/`extract`/`test` through the real CLI at
  200/2,000/20,000 entries against the managed ZIP provider (the only format `7z.dll`'s absence on
  this build machine allows), sampling peak RSS from `/proc/<pid>/status` (no `time -v` on this
  image) and comparing against the native `7z` CLI on the same ZIP shape. Run twice; both runs
  produced the same shape of result. Real CSV: `artifacts/benchmark-linux-20261018-201204.csv`.
- **`docs/PERFORMANCE.md`** (new) — the file `docs/TESTING.md` §3 already named as DROP 11's
  destination. Records the real numbers above with honest "what this says" / "what is not measured
  here" sections, rather than targets or an SLA (rule 25: optimise only after measuring).
- **`tests/NOBA.Archive.Integration.Tests/PerformanceAndScaleTests.cs`** (new, `PRF-001`…`PRF-004`) —
  regression tests built on `GC.GetTotalAllocatedBytes(precise: true)` deltas and **ratio**
  assertions, not wall-clock assertions, following `CRT-013`'s own stated reason ("there is no time
  assertion, because a wall clock on shared CI hardware measures the hardware"): `PRF-001` asserts an
  8x larger single extracted file does not allocate proportionally more (the single-file half of
  `ARCHITECTURE.md`'s "constant memory regardless of archive size" claim); `PRF-002` round-trips
  6,000 files at mixed nesting depth with every 5th file Arabic-named, through create/list/search/
  extract/test together at that combined scale; `PRF-003` asserts search allocation grows with
  entries scanned, not quadratically, across a 10x entry-count step; `PRF-004` asserts the same for
  extracting many small files. All 4 passed on the first real run against the engine, with no bound
  tuning needed.
- **Confirmed, not merely asserted:** extraction scales sub-linearly in entry count (4.4x then 4.1x
  cost for each 10x entry-count step, 200→2,000→20,000) — the opposite shape from R18's solid-7z
  O(n²) concern, on the format this session can measure. Peak RSS grew only 2.6x for 100x more
  entries. `noba-ar` is 3–6x slower than the native `7z` CLI here, which the numbers attribute
  honestly to per-process .NET startup plus the hardened extraction writer's path/handle
  re-verification that `7z` does not do — not hidden as a win.
- **Windows follow-up, 2026-11-05:** the freshly published V4 x64 payload was measured with
  `scripts/benchmark.ps1` against 7-Zip at 200, 800 and 3,200 entries (4 KiB deterministic payloads).
  For solid extraction, 800→3,200 entries grew 4× while NOBA time grew 4.1× (1.377→5.663 s),
  consistent with linear growth at this size. Across the run, NOBA extraction was 2.2–6.1× slower
  than 7-Zip; these are single-run indicative measurements, not a parity claim. RAR, repeated runs,
  larger archives and UI responsiveness remain open. See `docs/PERFORMANCE.md` and L38.
- Correctness, security, cancellation, pause and architecture were not touched — no production code
  changed this drop, only new scripts, docs and tests.

### DROP 12 — Recovery and Failure Safety
- **Scope:** close during operation, cancellation, provider failure, corrupt archive, bad password,
  access denied, disk full, destination or source disappears, locked source, invalid path,
  interrupted extraction and creation, partial output.
- **Exit:** deterministic temporary-file behaviour; **never reports success for an operation that did
  not complete**; never silently discards a failure; user-readable messages with developer detail
  retained; recovery tests.

#### What this drop built

Research first: most of this scope turned out to already be closed by DROP 06 (commit `5cd8bde`),
with the paperwork never updated to say so — the same class of gap DROP 03 and DROP 11 each found in
their own research this engagement. Confirmed directly rather than assumed:

- **Already closed, now correctly marked (L13, L17 struck through):** disk-full, access-denied and
  locked-source for Create (CRT-014/015/016); disk-full and access-denied for Extract (EXT-017/018/019);
  disk-full for Manage's rewrite (MAN-007, added with `ManageArchiveHandler` itself); cancellation
  mid-flight for Create (INT-013) and thoroughly for Extract (OPX-006/010/014/016, OPQ-022/023); the
  atomic-publish structure for both Create (`IArchivePublisher`) and Extract (`ExtractionWriter`'s
  per-entry temp-then-move); password/corrupt-archive/invalid-path error codes and test coverage.
- **Genuinely missing, and built this drop:**
  - **`ArchivePublisher` now survives a killed process, not only a thrown exception.** The staging
    file's name carries the PID that created it (`.noba-{pid}-{guid}.tmp`); `BeginAsync` sweeps
    same-directory siblings whose PID belongs to a process that no longer exists before opening its
    own, using the identical liveness check `TempWorkspaceFactory.SweepOrphans()` already used for
    workspace directories — now extracted into one shared `ProcessLiveness` helper instead of two
    copies. New: `ArchivePublisherTests.cs` (4 facts) proves a dead-PID staging file is swept, a
    live-PID one survives, an unrelated file is never touched, and the ordinary publish path still
    works and leaves nothing behind.
  - **`ITempWorkspaceFactory.SweepOrphans()` is now actually called.** It existed, was unit-tested in
    isolation, and was described by both `ARCHITECTURE.md` and `THREAT_MODEL.md` as running "on
    startup" — but nothing in `App`, `Cli`, or `Engine` ever called it. `CliApplication.CreateHostServices`
    now does, which is the CLI's real equivalent of "on startup" under its one-command-per-process
    model. The WinUI side of the same gap remains — see L39/§3's Remaining column; this session cannot
    build or verify `NOBA.Archive.App`.
  - **`ManageArchiveHandler` had zero cancellation, access-denied, or locked-source coverage** despite
    the propagation code already being structurally present. New:
    `ManageArchiveFailureInjectionTests.cs` (MAN-011/012/013) — an unopenable write and a locked source
    archive both fail cleanly with the original archive byte-for-byte untouched, and cancelling
    mid-rewrite (mirroring INT-013's technique for Create) leaves the same guarantee.
- **Looked at, decided, and documented rather than redesigned:**
  - `ArchiveError` has exactly one text field (`TechnicalDetail`), shown verbatim in both the CLI and
    WinUI today, despite its own docstring implying a user-message/developer-detail split exists. Every
    sampled message is already written in plain, user-safe language ("There is not enough space on the
    destination volume.", not a stack trace), so this drop treats that as the real design — one
    message serving both roles by convention — and corrects the docstring rather than adding a second
    field across every call site for a split that was never actually missing in practice.
  - `IFileSystem.ReplaceFile` (backup-on-overwrite) is fully implemented and fully unused — nothing in
    `ConflictPolicy`/`ExtractionOptions`/`CreateRequest` can ever request it. `ARCHITECTURE.md` and
    `THREAT_MODEL.md` both described it as live behaviour; corrected to say it is implemented but
    unused, rather than inventing a backup-on-overwrite feature nobody asked for just to make the docs
    true.
  - A genuine process kill was not reproduced by an out-of-process harness — recorded honestly as L40
    rather than claimed as tested. `ExtractionWriter`'s per-entry temp files keep the same orphan gap
    `ArchivePublisher` just closed, deliberately deferred (L39): that file is explicitly security-
    critical and editing it without a Windows run to verify the result was judged the wrong trade.
- Correctness, security (beyond the fixes above), cancellation's existing guarantees, pause, and
  architecture were otherwise unchanged.

### DROP 13 — Release Security Audit
- **Scope:** hostile review of the whole product against the DROP 06 surface plus queue, cancellation,
  pause, shell integration, races and boundary violations.
- **Exit:** every real defect fixed; every unverified assumption documented as unverified. No
  manufactured results.

#### What this drop built

A hostile re-review of three surfaces — the operation queue/cancellation/pause machinery, the
security surface DROP 06 and DROP 12 already closed, and shell integration/architectural boundaries —
each read end to end against the real code before trusting a single claim, including claims this
document itself had made. Every finding below was independently re-verified by reading the cited
code paths directly; nothing here is reported on the strength of a search alone.

**Fixed, with new tests:**

- **`OperationQueue.TryPause`/`TryResume` could desync the pause gate from the reported state.** The
  state-machine transition and the `PauseToken` call were two separate critical sections; an
  overlapping `TryPause`/`TryResume` pair on the same id could interleave so the operation reports
  `Running` while the gate stays closed, with no cancellation involved to rescue it. Both now happen
  under one lock.
- **A concurrently-enqueued operation could slip past `DisposeAsync`'s shutdown sweep.** `Enqueue`'s
  disposed-check and `DisposeAsync`'s flag-flip-then-snapshot used to be two independent moments
  racing a weakly-consistent `ConcurrentDictionary` enumeration; an entry inserted in the gap would
  never be awaited or cancelled by shutdown and would instead race the semaphore and shutdown token
  being disposed out from under it. Both now share one lock, so an enqueue and a dispose are always
  strictly before or strictly after one another.
- **Progress reports had no ordering guarantee and could regress `OperationSnapshot`'s progress
  field.** `Progress<T>` built inside a `Task.Run` runner has no captured `SynchronizationContext`, so
  each `Report()` posts independently to the thread pool with no guarantee later work items don't run
  first. A new `SequencedProgress` assigns the sequence number on the reporting thread, in call order,
  before posting, so a stale report can never overwrite a newer one in `entry.LastProgress` (now also
  written under the entry's own lock, closing an unsynchronised read/write pair the old code had).
  Subscriber-visible event ordering is unchanged and can still reorder under contention — a full fix
  needs a dedicated serialising dispatch queue, tracked as a documented limitation rather than built
  under this drop.
- **The per-entry bomb-ratio guard was provably dead for most entries of a normal solid 7z archive.**
  `ResourceGuard.ObserveEntry` treated a reported compressed size of zero as automatically safe. A
  solid 7z block attributes its whole packed size to the first entry and reports zero for every
  sibling — a provider fact, not a crafted edge case — so a crafted archive could put the real packed
  size on an innocuous first entry while every later entry in the block individually expanded to
  gigabytes, and the one guard THREAT_MODEL.md T3 names for exactly this never fired. A zero
  compressed size at or past the ratio floor now trips the same way an extreme ratio would.
- **A shell double-click (or two near-simultaneous CLI invocations) could race the same destination
  archive.** The CLI runs one process per invocation and builds no `IOperationQueue`
  (ARCHITECTURE.md §8.4); `ArchivePublisher.BeginAsync` did a plain check-then-act against the
  destination, so two overlapping `Create`/`Manage` calls could both pass the existence check, both
  do the full compression independently, and only collide at the final `MoveFile` — after however
  long the work took, with a raw filesystem exception instead of a clean refusal. `BeginAsync` now
  claims a sibling `.noba-write-lock` file (PID-stamped and swept the same way DROP 12's staging-file
  orphan sweep works) for the life of the publication; a second writer is refused up front with a
  clean `AccessDenied` error, released as soon as `PublishAsync` lands the rename rather than waiting
  for disposal.
- **The CLI's own argument parser could misparse a legitimate shell-selected filename.** Any token
  starting with `-` was treated as an option regardless of position — a file named `-backup.zip`
  (right-click "Test archive" on it) was silently absorbed as an unrecognised bare flag, leaving
  `Positional` empty, and a filename colliding with a real value-option's name (e.g.
  `-password-file`) could silently consume the *next* selected path as that option's value, dropping
  it from the operation with no error at all. An unrecognised `-`-leading token now falls through to
  positional instead of being swallowed, and a `--` end-of-options terminator was added for a caller
  that cannot risk the collision at all (the value-option-collision behaviour itself is unchanged by
  design — that is what `--` is for).
- **A dead ternary made `extract --no-links` a no-op in both directions**, and `THREAT_MODEL.md`
  claimed `--password-file` was ACL-checked when no ACL check exists anywhere in the codebase. Both
  corrected to say what the code actually does.

**Release-audit findings and current status** (`L41`–`L45` in §2; see `THREAT_MODEL.md` for T2/T3/T4):
V4 closed `L41` by clearing temporary native password buffers and closed `L44` with native quoting
round trips plus shell-argument parser coverage. `L42` remains an explicit limitation: all archive
links are refused, and link creation is unsupported. `L43` now refuses LZMA, LZMA2 and PPMd decoder
memory above the configured budget using 7-Zip's reported method properties; other codecs without a
validated estimate and nested-depth remain open. The DROP 13 follow-up closed `L45` by enforcing the
architecture invariants in tests.
The `930 / 6` evidence below records the original DROP 13 baseline before these follow-ups.

**Evidence:** `930 / 6` (Linux unit + integration + architecture + CLI + parity + presentation),
analyzer preflight PASS, `artifacts/test-20261019-063213/`.

#### DROP 13 follow-up — closing L40 and L45

Same session, after DROP 13 was already committed and pushed. DROP 14/15 need WinUI (cannot be
built or verified here); DROP 10 is genuinely blocked on a real Windows UX session; DROP 08's
manual gate and anything touching the forbidden shell files are out of bounds without the user.
`L40` and `L45` were the two DROP 13 findings that were real, Linux-doable, and did not depend on
a capability this session lacks — so they were closed rather than left for "a later drop."

- **L40 — a real process-kill test harness.** `RealProcessCrashTests.cs`
  (`tests/NOBA.Archive.Integration.Tests/`) spawns the actual compiled `noba-ar` apphost as a genuine
  OS child process (not `dotnet exec`), polls for the staging file and write-lock to appear (never a
  fixed sleep), issues a real `Process.Kill(entireProcessTree: true)` while it is provably still
  mid-write, and then runs the real `ArchivePublisher` against what that kill actually left behind.
  Every earlier "crash recovery" test in this codebase, DROP 12's included, proved the sweep
  *mechanism* by hand-placing a dead-PID-stamped artifact; this is the first proof against an
  authentic crash.
- **L45 — two unenforced architecture invariants.** `MemberLevelRuleTests`' sync-over-async and
  console-write rules were extended to also run against `Presentation`, `Windows`, and `ShellBridge`
  (each confirmed clean by `grep` for the actual violating call shapes before adding the
  `InlineData`, specifically to avoid introducing a false-positive failure). `DependencyDirectionTests`
  gained `Nothing_references_shell_bridge_back`, machine-enforcing the other half of `ShellBridge`'s
  own documented rule — that nothing may reference it back — which was previously true only by
  inspection. `NOBA.Archive.App` stays unpoliced by necessity, stated in the test's own remarks,
  because it cannot be built from this session.

Both closures were re-verified end to end: the Integration suite was rebuilt and rerun clean three
consecutive times (206/206 each run, including the pre-existing `OperationLifecycleTests` flake
that had reappeared once during this same session's earlier run) to confirm that flake is unrelated
to this drop's `OperationQueue.cs` changes — it only exercises `Enqueue`'s new `_lifecycleGate`, a
narrow critical section around the disposed-check-and-insert that has no bearing on the test's
completion-state assertions, and never touches `TryPause`/`TryResume` or progress sequencing at all.

**Evidence:** `941 / 6` (Linux unit + integration + architecture + CLI + parity + presentation),
analyzer preflight PASS, `artifacts/test-20261019-065508/`.

#### DROP 13 follow-up, part two — closing L39, and a real race found along the way

The user explicitly authorised going past this row's own caution — L39 was deliberately left open
in DROP 13 because `ExtractionWriter` is security-critical and this session cannot run a Windows
verification pass — so it is closed here, on that explicit instruction, not on this session's own
initiative.

- **L39 — `ExtractionWriter`'s per-entry temp files now carry a PID and are swept the same way
  `ArchivePublisher`'s staging file already is.** The temp name changed from `.noba-{guid}.tmp` to
  `.noba-{pid}-{guid}.tmp`, and the first time a destination directory is touched, any same-shaped
  sibling owned by a dead process is swept before this entry's own temp file opens — once per
  directory rather than once per entry, so an archive with thousands of entries in one folder does
  not pay a directory listing on every single one. Nothing about the TOCTOU handle re-verification
  or the path policy changed; the sweep runs strictly before a temp file is opened, so it is not
  something a crafted entry can race. Proven two ways, the same mechanism-plus-reality pattern L40
  established: `PhysicalFileSystemTests`/`ExtractionOrphanSweepTests` prove the sweep mechanism
  directly, and a new real-kill fact in `RealProcessCrashTests.cs` extracts from a real archive,
  kills `noba-ar` mid-write with a real SIGKILL, and proves a second real extraction into the same
  destination sweeps the real orphan and succeeds.
- **A genuine, previously-dismissed concurrency bug, found and fixed.** Re-running the full
  Integration suite to confirm the earlier `OperationLifecycleTests` flake was really unrelated to
  this session's `OperationQueue.cs` changes (per part one, above) reproduced it again on a later
  run — `Two_real_creations_run_concurrently_without_cross_talk` failed with
  `BackendFailure: Could not find file '...b.zip.noba-write-lock'`. Diagnostic output (added
  temporarily, reverted after) traced it to `PhysicalFileSystem.EnumerateEntries`: the lazy
  `FileInfo.Length` read inside its enumeration loop had no `try`/`catch` around it, so when one of
  two concurrent `ArchivePublisher.BeginAsync` calls writing *different* archives into the *same*
  directory swept that shared directory while the other deleted its own `.noba-write-lock` file,
  the enumeration could throw a raw `FileNotFoundException` for an entry it never needed to report —
  aborting the whole sweep over one file that was never this call's to look at in the first place.
  DROP 12 had hit this same symptom once and, without this reproduction, dismissed it as unrelated
  hardware timing; it was not. Fixed by catching `IOException`/`UnauthorizedAccessException` around
  each entry's property read and skipping that entry, the same "gone is not an error" treatment
  every caller of this method already gives a missing file everywhere else. Reproduced
  deterministically (not by waiting for the race) in a new `PhysicalFileSystemTests.cs`: an
  enumerator is pumped by hand, and the entry it has not yet reached is deleted in between steps —
  confirmed to fail without the fix and pass with it, by building and running both ways.

Re-verified end to end again: the full suite was rebuilt and the Integration suite alone rerun five
consecutive times after the fix, clean every time (210/210 each run, `OperationLifecycleTests`
included), then the full `scripts/test.sh` and the analyzer preflight both ran clean once more.

**Evidence:** `947 / 6` (Linux unit + integration + architecture + CLI + parity + presentation),
analyzer preflight PASS, `artifacts/test-20261019-073522/`.

### DROP 14 — Product Polish
- **Scope:** every screen and state — spacing, typography, icons, hierarchy, buttons, keyboard, dark
  mode, both languages, path rendering, progress, operation states.
- **Must not:** redesign. Fix what makes the product feel unfinished.

### DROP 15 — Release Candidate
- **Scope:** no new features. Full release audit across archive, operations, security, Windows,
  reliability, quality.
- **Exit:** a checklist where every item is `PASS` / `FAIL` / `NOT VERIFIED` / `NOT SUPPORTED`, with
  evidence for every PASS; capabilities, formats, test totals, build status, security status, Windows
  validation status, limitations, debt, and a release recommendation.

---

## 5. Drop log

**Every Windows number in this table needs a file in `artifacts/`.** A transcript pasted into a
conversation is not evidence this repository holds; `validate.ps1` and `create-gate.ps1` both write
one, and the row stays marked unbacked until that file is committed.

Append one row per drop. Windows totals come from `validate.ps1`; leave the cell empty until it has run.

| Date | Drop | BuildStamp | Linux passed / skipped | Windows total | Preflight | WinUI build | Transcript |
|---|---|---|--:|--:|:--:|:--:|---|
| 2026-08-26 | Feature 02 — batch control repair | `…-batch-control-repair` | 530 / 6 | — | PASS | — | — |
| 2026-08-26 | Feature 02 — destination observability | `…-destination-observability` | 537 / 6 | 543 *(unbacked — see §2)* | PASS | FAIL (CS0104) | **transcript not saved** |
| 2026-08-26 | Feature 02 — FlowDirection ambiguity | `…-flowdirection-ambiguity` | 539 / 6 | — | PASS | — | — |
| 2026-08-26 | DROP 01 — Product Baseline | `…-drop-01-product-baseline` | 543 / 6 | — | PASS | — | `artifacts/test-20260826-163614/` |
| 2026-08-26 | DROP 02 — Creation + Capability Contract | `…-drop-02-create-capabilities` | 574 / 6 | **580 / 0** | PASS | not run | `r13-windows-validation-20260826-192638.txt` + `create-gate-20260826-192833.txt` |
| 2026-08-26 | DROP 04 — Production Extraction | `…-drop-04-production-extraction` | 614 / 6 | reported by owner | PASS | reported PASS | transcript not committed |
| 2026-08-26 | DROP 05 — Format & Capability Expansion | `…-drop-05-format-capability-expansion` | 642 / 6 | — | PASS | — | `artifacts/test-20260826-205122/` |
| 2026-08-27 | DROP 06 — Drag & Drop Experience | `…-drop-06-drag-drop` | 665 / 6 | — | PASS | not run | `artifacts/test-20260827-064539/` |
| 2026-08-27 | DROP 08 — Windows Shell Integration | `…-drop-08-windows-shell-integration` | 700 / 6 | — | PASS | not run | `artifacts/test-20260827-111109/` |
| 2026-10-18 | DROP 09 — Operations Center (concurrency) | `…-drop-09-operations-center-concurrency` | 875 / 6 | — | PASS | not run | `artifacts/test-20261018-202535/` |
| 2026-10-18 | DROP 06 — Security (fuzzing, redaction, disk exhaustion) | `…-drop-06-security-fuzzing-and-redaction` | 888 / 6 | — | PASS | not run | `artifacts/test-20261018-215418/` |
| 2026-10-18 | DROP 07 — Archive Intelligence (search, no AI) | `…-drop-07-archive-intelligence-search` | 904 / 6 | — | PASS | not run | `artifacts/test-20261018-224305/` |
| 2026-10-18 | DROP 11 — Performance and Scale | `…-drop-11-performance-and-scale` | 908 / 6 | — | PASS | not run | `artifacts/test-20261018-232238/` |
| 2026-10-18 | DROP 03 — Archive Management (CLI surface + doc reconciliation) | `…-drop-03-archive-management-cli` | 915 / 6 | — | PASS | not run | `artifacts/test-20261018-235106/` |
| 2026-10-18 | DROP 12 — Recovery and Failure Safety | `…-drop-12-recovery-and-failure-safety` | 922 / 6 | — | PASS | not run | `artifacts/test-20261019-002711/` |
| 2026-10-19 | DROP 13 — Release Security Audit | `…-drop-13-release-security-audit` | 930 / 6 | — | PASS | not run | `artifacts/test-20261019-063213/` |
| 2026-10-19 | DROP 13 follow-up — L40/L45 closure | `…-drop-13-followup-l40-l45` | 941 / 6 | — | PASS | not run | `artifacts/test-20261019-065508/` |
| 2026-10-19 | DROP 13 follow-up — L39 closure + race fix | `…-drop-13-followup-l39-race-fix` | 947 / 6 | — | PASS | not run | `artifacts/test-20261019-073522/` |

| 2026-10-29 | V4 native dependency — 7-Zip 26.05 x64/ARM64 + distribution notices | `2026-10-29-v4-7zip-26.05-payload-gate` | — | 1,018 / 0 (12 suites; 0 skipped; Architecture 169 / 0) | PASS (full Windows Release validation; app x64 build 0 warnings/errors) | PASS (83-file DROP 08 payload; 9 argument round-trips) | `artifacts/r13-windows-validation-20261029-031752.txt`; `artifacts/payload-v4-20261029-payload-gate.txt`; ARM64 runtime, MSI/signing, runtime hash warning display and live Explorer remain open. |
| 2026-10-29 | User-designated RAR sample smoke (redacted) | `2026-10-29-v4-7zip-26.05-payload-gate` | — | 6 RAR archives passed integrity; 33 Arabic entry paths listed with codepage 1256; 1 non-archive refused | PASS (read-only Windows x64 payload) | — | `artifacts/v4-rar-sample-smoke-20261029.txt`; fresh counts in `artifacts/v4-live-gates-20261029-0615.txt`. No extraction or sample writes; names and contents omitted. |
| 2026-10-29 | V4 Windows engine gates — Create and formats | `2026-10-29-v4-7zip-26.05-payload-gate` | — | Create 19 / 0; Format 39 / 0 (3 RAR cases NOT RUN) | PASS (synthetic fixtures; Release CLI) | — | `artifacts/create-gate-20261029-032113.txt`; `artifacts/format-gate-20261029-032134.txt`. |
| 2026-10-29 | V4 test isolation — temporary AppData roots | `2026-10-29-v4-test-appdata-isolation` | — | CLI 44 / 0; Integration 233 / 0; Parity 25 / 0 | PASS (three affected projects built Release) | — | `artifacts/appdata-isolation-validation-20261029/`; tests use temporary AppData roots. |
| 2026-10-29 | V4 7-Zip runtime integrity notice | `2026-10-29-v4-7zip-runtime-integrity` | — | 1,021 / 0 (12 suites; 0 skipped); Integration 236 / 0; Architecture 169 / 0; App.Tests 2 / 0 | PASS (full Windows Release validation; x64 app build 0 warnings/errors) | PASS (83-file payload; x64 7z.dll SHA-256 matches manifest; 9 argument round-trips) | `artifacts/r13-windows-validation-20261029-035146.txt`; live notice, ARM64, MSI/signing and blocked Explorer remain open. |
| 2026-10-29 | V4 security-evidence reconciliation and password-zeroing assertion | `2026-10-29-v4-7zip-runtime-integrity` | — | 1,021 / 0 (12 suites; 0 skipped); Core 127 / 0; Security 43 / 0; Integration 236 / 0 | PASS (full Windows Release validation; app x64 build 0 warnings/errors) | — | `artifacts/r13-windows-validation-20261029-041252.txt`. |
| 2026-10-29 | V4 elevation-boundary follow-up | `2026-10-29-v4-elevation-boundary` | — | 1,023 / 0 (12 suites; 0 skipped); Architecture 171 / 0 | PASS (full Windows Release validation; x64 app build 0 warnings/errors) | — | `artifacts/r13-windows-validation-20261029-042609.txt`. |
| 2026-10-29 | V4 Windows App EngineWorkspace MOTW integration | `2026-10-29-v4-workspace-motw` | — | 1,024 / 0 (12 suites; 0 skipped); App.Tests 3 / 0 | PASS (full Windows Release validation; x64 app build 0 warnings/errors) | — | `artifacts/r13-windows-validation-20261029-043249.txt`; engine workspace carries Zone.Identifier through queued extraction. |
| 2026-10-29 | V4 sparse-package lifecycle scripts | `2026-10-29-v4-package-lifecycle` | — | 1,026 / 0 (12 suites; 0 skipped); Architecture 173 / 0; App.Tests 3 / 0 | PASS (full Windows Release validation; WinUI x64 build 0 warnings/errors) | — | `artifacts/r13-windows-validation-20261029-043915.txt`. Elevated per-machine registration/removal scripts parse under Windows PowerShell 5.1; WiX MSI, signing and live acceptance remain open. |
| 2026-10-29 | V4 sparse-package branded assets | `2026-10-29-v4-sparse-assets` | — | 1,029 / 0 (12 suites; 0 skipped); Architecture 176 / 0; App.Tests 3 / 0 | PASS (full Windows Release validation; WinUI x64 build 0 warnings/errors) | PASS (x64 payload with three assets; MakeAppx pack/unpack; logo hashes match) | `artifacts/r13-windows-validation-20261029-045049.txt`; MSIX remains unsigned and unregistered. |
| 2026-10-29 | V4 shipping payload dependencies | `2026-10-29-v4-runtime-shipping-deps` | — | 1,030 / 0 (12 suites; 0 skipped); Architecture 177 / 0; App.Tests 3 / 0 | PASS (full Windows Release validation; WinUI x64 build 0 warnings/errors) | PASS (352-file x64 payload; native integrity and 9 argument round-trips) | `artifacts/r13-windows-validation-20261029-050821.txt`; `artifacts/app-v4-20261029-runtime-shipping-deps/` (106,004,653 bytes). ShellBridge, CLI and app runtimeconfigs now require `Microsoft.NETCore.App 10.0.0`; no ASP.NET Core shared framework required. |
| 2026-10-29 | V4 self-contained Windows App SDK runtime | `2026-10-29-v4-self-contained-runtime` | — | 1,030 / 0 (12 suites; 0 skipped); Architecture 177 / 0; App.Tests 3 / 0 | PASS (full Windows Release validation; WinUI x64 build 0 warnings/errors) | PASS (352-file x64 payload; Windows App SDK runtime included) | `artifacts/r13-windows-validation-20261029-045935.txt`; `artifacts/app-v4-20261029-self-contained-runtime/` (106,011,209 bytes). The .NET shared runtime remained a ShellBridge prerequisite; live install/start not verified. |
| 2026-10-29 | V4 core WiX MSI and current-source validation | `2026-10-29-v4-wix-core-msi` | — | 1,032 / 0 (12 suites; 0 skipped); Architecture 179 / 0; App.Tests 3 / 0 | PASS (full Windows Release validation; WinUI x64 build 0 warnings/errors) | PASS (531-file self-contained x64 payload; `noba-ar.exe formats --json` lists 5 formats; MSI 55,797,488 bytes, 531 File rows, embedded `#cab1.cab`, HKLM InstallPath, Start Menu shortcut) | `artifacts/r13-windows-validation-20261029-053710.txt`; `artifacts/noba-archive-0.1.0-x64-v4-unsigned.msi` (SHA-256 `2A3B36B6D4210E4CE60E482E080952276E49BE8F5E24D028EC3FEA7806784B05`); matching `.wxs`. MSI database was inspected read-only; no installation attempted. |
| 2026-10-29 | V4 self-contained WinUI scoped native loading | `2026-10-29-v4-scoped-native-loader` | — | 1,032 / 0 (12 suites; 0 skipped) | not run | PASS (x64 self-contained GUI opens; 5 CLI formats; unsigned MSI 531 File rows, 55,785,200 bytes) | `artifacts/r13-windows-validation-20261029-072502.txt`; `artifacts/v4-self-contained-launch-20261029.txt`; `artifacts/noba-archive-0.1.0-x64-v4-scoped-native-loader-unsigned.msi` (SHA-256 `A95B42074B748517AA290C418EF5789FE970F0E21948FD406014BD4F9DAB25E7`). MSI not installed or signed. |
| 2026-11-05 | V4 current-source revalidation | `2026-10-29-v4-scoped-native-loader` | — | 1,032 / 0 (12 suites; 0 skipped) | PASS (shipping Release restore/build; 0 warnings/errors) | PASS (WinUI x64 Release build; 0 warnings/errors) | `artifacts/r13-windows-validation-20261105-215500.txt`; 1,032 tests passed, including 236 integration and 3 App.Tests. |
| 2026-11-05 | V4 test-analyzer cleanup and revalidation | `2026-10-29-v4-scoped-native-loader` | — | 1,032 / 0 (12 suites; 0 skipped) | PASS (forced shipping Release rebuild; 0 warnings/errors) | PASS (forced WinUI x64 Release rebuild; 0 warnings/errors) | `artifacts/rebuild-warning-review-20261105-after-fixes.txt`; `artifacts/r13-windows-validation-20261105-221103.txt`; 1,032 tests passed after analyzer fixes. |
| 2026-11-05 | V4 release payload, Windows benchmark, and final validation | `2026-11-05-v4-release-candidate` | — | 1,032 / 0 (12 suites; 0 skipped); final CLI recheck 44 / 0 | PASS (shipping Release validation; 0 failures/errors/skips; final payload rebuild has no warnings/errors) | PASS (531-file self-contained x64 payload; 9 native argument round trips; 5 CLI formats; unsigned MSI has 531 File rows) | `artifacts/r13-windows-validation-20261105-225328.txt`; `artifacts/build-shell-payload-20261105-release-candidate.txt`; `artifacts/cli-tests-20261105-release-candidate.txt`; `artifacts/benchmark-v4-20261105.txt`; `artifacts/noba-archive-0.1.0-x64-v4-20261105-release-candidate-unsigned.msi` (SHA-256 `EACDB73A5619D62D826F64C4D231F5E4618A6735348A61FCA6FB62D812CA3302`). MSI is unsigned and the Explorer sparse package remains separate. |
| 2026-11-07 | Expert compression levels and persisted defaults | `2026-11-07-v4-expert-compression-level` | — | 1,035 / 0 (12 suites; 0 skipped) | PASS (Windows Release validation; 0 warnings/errors in WinUI x64 build) | PASS (531-file x64 payload; self-contained runtimes; 9 native argument round trips; 5 CLI formats; MSI has 531 File rows) | `artifacts/r13-windows-validation-20261107-231645.txt`; `artifacts/build-shell-payload-20261107-expert-level.txt`; `artifacts/noba-archive-0.1.0-x64-v4-20261107-expert-level-unsigned.msi` (SHA-256 `9F439F47C0E1D106A0BC2723A2B1F5BF7DA58A3E61517ACC73751E6BDB1A383C`). The visual attempt stopped because the Windows UI helper returned `GetCursorPos: Access is denied`. MSI is unsigned; sparse Explorer package remains separate. |
| 2026-11-10 | Approved NOBA identity and Browse toolbar layout | `2026-11-10-v4-approved-brand-and-browse-layout` | — | 1,036 / 0 (12 suites; 0 skipped) | PASS (Windows Release validation; WinUI x64 build 0 warnings/errors) | PASS (self-contained x64 payload; GUI, CLI, ShellBridge, ShellAdapter, licensed native runtime, official icons; ZIP and 7Z synthetic round trips with Arabic/nested/empty files and SHA-256 equality; unsigned MSI 55,928,650 bytes) | `artifacts/r13-windows-validation-20261110-214022.txt`; `artifacts/app-v4-20261110-brand-layout/`; `artifacts/noba-archive-0.1.0-x64-v4-20261110-brand-layout-unsigned.msi` (SHA-256 `4AA690C105264A9FF856BA8650B7998F1197B7AAD2C76BB0C3C055E9D5F47863`). On 2026-11-13 the built app opened and Browse, Create, and Settings were visually checked in English and Arabic at 1426×746; RTL and purple identity rendered correctly. Keyboard/accessibility, responsive widths, and full workflow walkthrough remain open. MSI unsigned; Explorer sparse package remains separate and blocked by machine AppX policy. |
| 2026-11-13 | Live Arabic UI and real-world RAR read-only recheck | `2026-11-10-v4-approved-brand-and-browse-layout` | — | RAR sample folder: 6 valid archives passed integrity; 1 non-archive/invalid input was refused; no archive names or contents emitted | PASS (read-only Windows x64 CLI) | PASS (launch and visual inspection of Browse, Create, and Settings in English and Arabic at 1426×746; branded purple identity and RTL rendered; MSI database contains 532 File rows including app, title-bar image, and 7z.dll) | Current payload `artifacts/app-v4-20261110-brand-layout/`; MSI `artifacts/noba-archive-0.1.0-x64-v4-20261110-brand-layout-unsigned.msi`. Keyboard/accessibility, narrow-width behavior, and full archive workflow visual acceptance remain open; MSI remains unsigned and Explorer registration blocked by machine policy. |
| 2026-11-13 | V4 runtime notices, SBOM, and full Windows revalidation | `2026-11-13-v4-runtime-third-party-notices` | — | 1,037 / 0 (12 suites; 0 skipped; includes 236 integration, 180 architecture, and 3 Windows app tests) | PASS (shipping Release restore/build; WinUI x64 build 0 warnings/errors; all 18 phases passed) | PASS (547-file self-contained payload; ZIP and 7Z synthetic create/test/list/extract with Arabic/nested/empty paths and matching hashes; CycloneDX 1.6 SBOM with 10 components; unsigned MSI embeds SBOM and notices) | `artifacts/r13-windows-validation-20261113-201944.txt`; `artifacts/build-shell-payload-20261113-runtime-notices-sbom.txt`; `artifacts/build-msi-20261113-runtime-notices-sbom.txt`; `artifacts/app-v4-20261113-runtime-notices-sbom/`; `artifacts/noba-archive-0.1.0-x64-v4-20261113-runtime-notices-sbom-unsigned.msi` (SHA-256 `C85187B949FDEA918C63CAD3A25D50CB5626022F8924D70E06E189D4F0A07EB7`); `artifacts/smoke-20261113-runtime-notices-sbom/`. Production signing, clean-machine MSI lifecycle, official SBOM schema validation, NOBA product terms, keyboard/accessibility and narrow-width acceptance, Explorer AppX policy, ARM64, and sustained native fuzzing remain open. |
| 2026-11-22 | V4 SBOM dependency graph accuracy and shipping revalidation | `2026-11-22-v4-sbom-dependency-graph` | — | 1,037 / 0 (12 suites; 0 skipped; includes 236 integration, 180 architecture, and 3 Windows app tests) | PASS (shipping Release restore/build; WinUI x64 build 0 warnings/errors; all 18 phases passed) | PASS (547-file self-contained payload; ZIP/7Z/TAR synthetic create/test/list/extract with Arabic/nested/empty files and matching hashes; GZIP create/test/list/extract with matching hash; CycloneDX 1.6 with 10 third-party components, 8 direct dependencies and full reachability; unsigned MSI embeds 16 license/notice/SBOM files; MSI administrative image extracted successfully and all four CLI format workflows passed from it) | `artifacts/r13-windows-validation-20261122-111015.txt`; `artifacts/build-shell-payload-20261122-sbom-dependency-graph.txt`; `artifacts/build-msi-20261122-sbom-dependency-graph.txt`; `artifacts/app-v4-20261122-sbom-dependency-graph/`; `artifacts/noba-archive-0.1.0-x64-v4-20261122-sbom-dependency-graph-unsigned.msi` (SHA-256 `3B3A192FF8E06D1EDEC3CA60582A5809945E22A3A2F27EC2E3AA35BC9DFBED58`); `artifacts/smoke-20261122-sbom-dependency-graph/`; `artifacts/smoke-20261122-format-matrix/`; `artifacts/msi-admin-image-20261122/`; `artifacts/smoke-from-msi-20261122/`. Signing, clean-machine MSI install/upgrade/uninstall, official SBOM schema validation, NOBA product terms, keyboard/accessibility and narrow-width acceptance, Explorer AppX policy, ARM64, and sustained native fuzzing remain open. |
| 2026-11-22 | V4 SBOM schema compliance, MSI-image smoke, and full revalidation | `2026-11-22-v4-sbom-schema-valid` | — | 1,037 / 0 (12 suites; 0 skipped; includes 236 integration, 180 architecture, and 3 Windows app tests) | PASS (shipping Release restore/build; WinUI x64 build 0 warnings/errors; all 18 phases passed) | PASS (547-file self-contained payload; ZIP/7Z/TAR/GZIP CLI smoke passed from MSI administrative image with matching hashes; CycloneDX 1.6 official JSON Schema PASS; 10 components, 8 direct dependencies, full reachability; MSI embeds 16 license/notice/SBOM files) | `artifacts/r13-windows-validation-20261122-113805.txt`; `artifacts/build-shell-payload-20261122-sbom-schema-valid.txt`; `artifacts/build-msi-20261122-sbom-schema-valid.txt`; `artifacts/sbom-schema-validation-20261122.txt`; `artifacts/app-v4-20261122-sbom-schema-valid/`; `artifacts/noba-archive-0.1.0-x64-v4-20261122-sbom-schema-valid-unsigned.msi` (SHA-256 `745E445C5E2DFC75EFF0E7110F5773A5B987C3648F009DB46D5AB522F65DB8D0`); `artifacts/msi-admin-image-20261122-schema-valid/`; `artifacts/smoke-from-msi-20261122-schema-valid/`. Production signing, clean-machine MSI lifecycle, NOBA product terms, keyboard/accessibility and narrow-width acceptance, Explorer AppX policy, ARM64, and sustained native fuzzing remain open. |
| 2026-11-22 | Sparse Explorer package-only build and signature verification | `2026-11-22-v4-sparse-package-build` | 183 / 0 (Architecture; 3 package-builder contract cases included) | PASS (PowerShell parse; Architecture suite 0 failures/errors/skips) | PASS (sparse MSIX build; exact `CN=NOBA-DEV-ONLY` publisher; SignTool verify 0 warnings/errors; MakeAppx sparse unpack; atomic publish after signature verify; temporary cleanup; overwrite refusal preserved hash; no AppX registration/policy change) | `scripts/build-sparse-package.ps1`; `tests/NOBA.Archive.Architecture.Tests/SparsePackageBuildTests.cs`; `docs/TRY_IT.md`; `artifacts/noba-archive-sparse-v4-20261122-atomic.msix` (SHA-256 `9D868BA928557AD80A7AA301DD26A9391148EF1D31A3F2AFE0A747D23408F8BA`). DEV-only packaging does not close production signing, MSI integration, registration, or live Explorer acceptance under L5/L28. |
| 2026-11-22 | Full Windows Release recheck — native mutation timeout flake observed | `2026-11-22-v4-sparse-package-build` | 1,040 / 1 failed across 12 suites (integration 1 failure; 0 skipped) | FAIL (all build and other suites passed; first 7Z native mutation process exceeded the 5-second timeout under full-suite load) | Recorded evidence only; no failed transcript was edited or discarded | `artifacts/r13-windows-validation-20261122-122623.txt`. Follow-up diagnosis showed the isolated 7Z/RAR mutation suite passed, so the process-start timeout—not parser behavior—was raised to 15 seconds while retaining process-tree kill-on-timeout. |
| 2026-11-22 | Full Windows Release after native mutation timeout correction | `2026-11-22-v4-sbom-schema-valid` | 1,040 / 0 across 12 suites (236 integration; 183 architecture; 3 Windows app; 0 skipped) | PASS (all 18 phases; shipping restore/build; WinUI x64 0 warnings/errors) | PASS (native 7Z/RAR mutation test 1/0 under revised 15-second process startup limit; all format and Windows workspace suites passed) | `artifacts/r13-windows-validation-20261122-123402.txt`; focused native mutation result 1 / 0 in 30.8s; `tests/NOBA.Archive.Integration.Tests/NativeArchiveMutationTests.cs`. |
| 2026-11-22 | Core MSI development signing, administrative image extraction, and final Release validation | `2026-11-22-v4-sbom-schema-valid` | 1,043 / 0 across 12 suites (236 integration; 186 architecture; 3 Windows app; 0 skipped) | PASS (shipping Release restore/build; all phases; WinUI x64 0 warnings/errors; MSI-signing contract tests included) | PASS (MSI signed with exact `CN=NOBA-DEV-ONLY` cert; SignTool verify 0 warnings/errors; 548-file admin image extracted; CLI version/formats PASS; no install registration or Program Files payload) | `artifacts/r13-windows-validation-20261122-124911.txt`; `scripts/sign-msi.ps1`; `tests/NOBA.Archive.Architecture.Tests/MsiSigningTests.cs`; `docs/TRY_IT.md`; `artifacts/noba-archive-0.1.0-x64-v4-20261122-sbom-schema-valid-dev-signed-script.msi` (SHA-256 `723182188A5E8D2A937A53D703B0D38A20BFCC5C57FCC7A45740D4D6D80E5122`); `artifacts/msi-admin-image-20261122-dev-signed-script/`. DEV-only signing does not close production signing, clean-machine install/upgrade/uninstall, or Explorer integration. |
| 2026-11-22 | DROP 08 G.1 Windows measurement and asynchronous warmup correction | `2026-11-22-v4-shell-async-warmup` | 1,046 / 0 across 12 suites (236 integration; 188 architecture; 34 ShellBridge; 3 Windows app; 0 skipped) | PASS (R13 Release restore/build and all 18 phases; WinUI x64 0 warnings/errors) | PASS (G.1 Windows: unprimed first menu 186–4,598 ms across 5 runs; with full warmup, bridge ready 221–249 ms and first visible menu 0.90–2.81 ms; warm p95 0.04–0.07 ms. GetState now queues the measured warm path on a background worker; native x64 adapter Release build 0 warnings/errors and expected COM exports. Defender real-time protection was disabled, as recorded in the transcript.) | `harness/phase5-g1/results/g1-windows-20261122-130321.log`; `artifacts/warmup-native-check-20261122/bin/NOBA.Archive.ShellAdapter.dll` (SHA-256 `FD08DADF8CDAB1BEF61F12F41D916CE1E33D4A2412AA51A57CA48F31400891ED`); `artifacts/r13-windows-validation-20261122-192130.txt`; `src/NOBA.Archive.ShellAdapter/ClrHost.cpp`; `src/NOBA.Archive.ShellBridge/ShellBridgeExports.cs`. Explorer activation remains blocked by machine policy; G.2–G.10 and clean-machine deployment remain open. |
| 2026-11-22 | Bundle the Explorer shared runtime and exercise the native hostfxr boundary | `2026-11-22-v4-shell-bundled-runtime` | 1,049 / 0 across 12 suites (236 integration; 191 architecture; 34 ShellBridge; 3 Windows app; 0 skipped) | PASS (R13 Release restore/build; all 18 phases; WinUI x64 0 warnings/errors; .NET SDK 10.0.404 / runtime 10.0.15) | PASS (736-file payload includes app-local hostfxr and .NET 10.0.15 shared framework; native probe initialized the local runtime, ran ShellBridge warmup and queried a real menu; 9 native argv round trips; 737-file MSI administrative image and CLI/hostfxr/format smokes passed; fresh DEV-signed MSIX and MSI verified) | `artifacts/r13-windows-validation-20261122-201250.txt`; `artifacts/app-v4-20261122-shellbridge-runtime-layout/`; `artifacts/noba-archive-0.1.0-x64-v4-20261122-shell-bundled-runtime-final-unsigned.msi` (SHA-256 `6C133D08AF7D755FBEEE678C4C557E42F3D9F7A33DDAE5BBDC7E61856486B22E`); `artifacts/noba-archive-0.1.0-x64-v4-20261122-shell-bundled-runtime-final-dev-signed.msi` (SHA-256 `A5D1D66755EFBE047A37D3EA5B2CE6FE15A0A3918CAD95F8D95CD70FE82386D8`); `artifacts/noba-archive-sparse-v4-20261122-shell-bundled-runtime-final-dev.msix` (SHA-256 `6C261E6892D4799035123FEA7F4318A24EAECB976DF33E593D08602155A6E627`). AppX activation, production signing, MSI/AppX install lifecycle, live UX, ARM64 execution, product terms and sustained native fuzzing remain open. |
---

#### Interim readiness checklist — 2026-11-10

| Area | Status | Evidence / remaining gate |
|---|---|---|
| Windows Release validation | PASS | Final validation on 2026-11-10: 1,036 tests across 12 suites; zero failures, errors, or skips; shipping and WinUI x64 Release builds had 0 warnings/errors; `artifacts/r13-windows-validation-20261110-214022.txt`. |
| WinUI x64 Release build | PASS (compile + prior launch) | Final Release build/publish passed with 0 warnings/errors, and the latest self-contained x64 payload and unsigned MSI were built on 2026-11-10. The full window opened after the scoped `LoadLibraryEx` fix (`artifacts/v4-self-contained-launch-20261029.txt`). A fresh visual check of the branded build could not complete because the Windows UI helper was unavailable; MSI installation and Explorer activation remain unverified. |
| Test analyzer warnings | PASS | Fixed 426 warnings found by forced rebuild (418 xUnit1051 cancellation-token warnings and eight assertion-style warnings). Forced Release rebuilds now report 0 warnings and 0 errors; evidence: `artifacts/rebuild-warning-review-20261105-after-fixes.txt`. |
| ZIP / 7Z / RAR workflows | PASS | Synthetic integration round trips and native tests; real user-designated RAR sample smoke passed integrity on 6 archives and refused 1 non-archive (`artifacts/v4-rar-sample-smoke-20261029.txt`). |
| Browse scale and lazy result shape | PASS (automated) | `BrowseDirectoryAsync` returns the current directory only; search returns matching entries. Integration and managed-ZIP scale tests cover behavior. Native 7Z timing was measured through 3,200 entries; live browsing memory/latency and larger native archives remain NOT VERIFIED. |
| Native concurrency | PASS (Windows automated gate) | Native 7-Zip/RAR backend and EngineWorkspace concurrency tests ran in the current Windows validation; default concurrency stays 1. |
| Native library integrity notice | PASS (automated) | Runtime validates app-local DLL against architecture manifest; verifier tests cover match/mismatch/missing. Live Settings display remains NOT VERIFIED. |
| Sparse package logo assets | PASS (package construction and DEV registration) | MakeAppx pack/unpack succeeded and the three logo SHA-256 hashes match. On 2026-11-05, `NOBA.Archive_0.5.0.0_neutral__48wb89cqs88dj` was registered for the current user with `Status=Ok`, `SignatureKind=Developer`; DEV certificate is present in both TrustedPeople stores. Production signing and live Explorer activation remain unverified. |
| Password buffer zeroing | PASS | Disposal test inspects backing bytes before/after; full Release passed 1,032 / 1,032. |
| Mark of the Web through WinUI workspace | PASS | Windows EngineWorkspace integration verifies ZoneId 3 through queued extraction; App.Tests 3 / 3. This closes DEBT-10. |
| Windows App SDK runtime | PASS (payload and live GUI launch) | Self-contained x64 payload starts the full `NOBA Archive` window after native 7-Zip loading was changed to scoped `LoadLibraryEx` flags; regression evidence: `artifacts/v4-self-contained-launch-20261029.txt`. MSI installation and Explorer activation remain NOT VERIFIED. |
| .NET runtime deployment | PASS for GUI/CLI; Explorer host path PASS (native smoke) | ShellBridge uses hostfxr with a payload-local `Microsoft.NETCore.App` shared runtime. The native probe loaded app-local hostfxr, initialized the bundled runtime, and ran the real ShellBridge warmup and menu query. Live Explorer activation remains blocked by machine policy. |
| Native 7Z/RAR fuzzing | NOT VERIFIED | Process-isolated mutation batches passed; sustained coverage-guided fuzzing remains outstanding (L34). |
| Picker / encrypted-archive path | PASS (source + automated tests) | Create encryption uses the localized host password dialog; encrypted 7-Zip creation is covered. Live visual and accessibility acceptance remain open under L38. |
| Explorer modern menu | NOT VERIFIED | Existing DEV package is registered, but its menu has not been visually verified. On 2026-11-05, machine policy `HKLM\SOFTWARE\Policies\Microsoft\Windows\Appx\AllowAllTrustedApps=0` overrides user `AllowAllTrustedApps=1` and Developer Mode `=1`, so fresh registration is blocked. The live check could not isolate a dedicated Explorer window. No policy change attempted; production signing and stable Explorer acceptance remain open. |
| Signed installer / release packaging | NOT VERIFIED | The core x64 MSI is unsigned and does not integrate sparse-package registration. The package registered on this machine is DEV-signed; no production signing certificate is available. |
| ARM64 runtime | NOT VERIFIED (build PASS) | Self-contained win-arm64 GUI payload built: 512 files, 196,999,415 bytes; app and native 7z.dll present. Execution still needs ARM64 hardware. |
| Split-volume creation | NOT SUPPORTED | No archive provider advertises the capability. |
| Archive link creation / interactive approval | NOT SUPPORTED | Extraction fails closed on link entries (L42). |
| Resource budget / nested-depth live enforcement | PARTIAL | LZMA/LZMA2/PPMd method memory is refused before extract/test; other codecs and nested-depth remain open (L43). |
| Release recommendation | FAIL — not ready for production | The core app/CLI payload and MSI are usable build outputs. The MSI is unsigned; sparse Explorer packaging is not integrated into MSI and cannot be freshly registered under current machine policy; ARM64 runtime and focused live UI acceptance remain open. |
#### Interim readiness checklist — 2026-11-22

**Follow-up verification (2026-11-22, 20:32 Cairo):** the sparse-package builder now accepts a validated four-part `-PackageVersion` and passes it through the CLI to the generated manifest. CLI contract tests pass 45/45, architecture tests pass 191/191, and the full Windows Release validation passes 1,050/1,050 across 12 suites with all 18 phases green and WinUI x64 at 0 warnings/errors (`artifacts/r13-windows-validation-20261122-203203.txt`). A separate DEV-signed 0.5.1.0 MSIX built and verified successfully (`artifacts/noba-archive-sparse-v4-20261122-package-version-0.5.1.0-dev.msix`, SHA-256 `2A1422D3879F1BED58EA7546BF8916367C42F0199F2E486002E7257D3C67DF2D`); it was not registered or installed. This closes version override build coverage only, not AppX registration or Explorer acceptance.

**Follow-up verification (2026-11-22, 21:05 Cairo):** package-version validation now rejects malformed values both in the CLI and manifest generator, and tests cover valid bounds and invalid component count, nonnumeric, signed, and out-of-range values. The payload build script now reports PowerShell helper failures directly instead of consulting a stale native `$LASTEXITCODE`; architecture tests cover these contracts and the safe smoke helper. Full Windows Release validation passed 1,061 tests across 12 suites, all 18 phases, with WinUI x64 at 0 warnings/errors (`artifacts/r13-windows-validation-20261122-210544.txt`). The current-source 736-file portable payload (`artifacts/app-v4-20261122-package-version-validation/`) passed the disposable ZIP/7Z/TAR/GZIP create/test/list/extract smoke with Arabic, nested and empty files, and SHA-256 checks; the same smoke passed from the extracted MSI administrative image (`artifacts/msi-admin-image-20261122-package-version-validation/`). The DEV-signed current MSI and 0.5.1.0 sparse MSIX both verify, but neither was installed or registered. Current artifact hashes and user steps are in `docs/TRY_IT.md`. These are evaluation artifacts; production signing, clean-machine MSI lifecycle, AppX registration and visible Explorer acceptance, fresh GUI acceptance, ARM64 runtime execution, sustained native fuzzing, and approved product terms remain open.

**Follow-up verification (2026-11-22, 21:32 Cairo):** live evaluation found and fixed a light-theme Operations card that had dark background and foreground colors. Operation rows now resolve their surface, border, and state colors from the active design tokens, and the window propagates theme changes to the page. The first full R13 run on this new source recorded 1,062 tests with one architecture-source failure and one corresponding WinUI build failure (`artifacts/r13-windows-validation-20261122-212038.txt`); the uncovered missing `ThemeMode` import and a `Windows.UI.Color` namespace collision were fixed afterward. A fresh WinUI x64 Release build passed with 0 warnings/errors, all 193 architecture tests passed, and the 3 app-workspace tests passed against the rebuilt app. The other 11 suites in that R13 run passed. The complete R13 script was not rerun. The refreshed 736-file portable payload passed its build checks and ZIP/7Z/TAR/GZIP smoke with Arabic, nested and empty entries and matching SHA-256 hashes. Live Browse opened and tested a synthetic ZIP (2 entries, no checksum errors), and the Operations card was visibly clear in the Light theme. Explorer preconditions were re-read only: registration remains blocked by `AllowAllTrustedApps=0`; no policy or package registration was changed. MSI/MSIX/admin-image artifacts listed in `docs/TRY_IT.md` predate this UI fix. Production signing, clean-machine installer lifecycle, Explorer activation, ARM64 runtime execution, sustained native fuzzing, and owner-approved product terms remain open.

**Follow-up verification (2026-11-22, 21:43 Cairo):** the complete Windows Release validation was rerun on the corrected source and passed 1,062 tests across 12 suites with all 18 phases green; WinUI x64 Release built with 0 warnings/errors (`artifacts/r13-windows-validation-20261122-213838.txt`). A fresh 736-file portable payload (`artifacts/app-v4-20261122-r13-verified/`) passed native argument round trips and app-local hostfxr/ShellBridge smoke. Its ZIP, 7Z, TAR, and GZIP create/test/list/extract workflows passed with generated Arabic, nested, and empty files verified by SHA-256. A new unsigned MSI was built and a separate DEV-signed copy verified with SignTool (0 warnings/errors); hashes and exact file names are in `docs/TRY_IT.md`. An administrative-image extraction was attempted but Windows Installer remained idle awaiting elevation and produced no files; it was stopped without installing. The new MSI therefore has not had an administrative-image smoke or install acceptance. AppX policy still blocks Explorer registration; no policy change was attempted. Remaining gates are production signing, integrated sparse-package lifecycle, clean-machine installer lifecycle, Explorer registration/live acceptance, full live UI walkthrough/accessibility/keyboard/responsive checks, ARM64 runtime execution, sustained native fuzzing, and owner-approved product terms.

**Follow-up verification (2026-11-23, 05:49 Cairo):** resumed and completed the full R13 Windows validation after the MSI authoring fix: 1,062 tests across 12 suites passed, no skips, all 18 phases green, WinUI x64 build at 0 warnings/errors (`artifacts/r13-windows-validation-20261123-053458.txt`). The WiX builder now sets neutral language metadata only on WinUI/MUI file-table rows and emits an advertised Start menu shortcut; a new architecture assertion protects this contract. The builder runs WiX ICE validation automatically. A new MSI built from this script passed all ICE checks, and a separate `CN=NOBA-DEV-ONLY` signed copy passed SignTool verification (0 warnings/errors). Its administrative image was extracted without installing the product: all 736 files and their relative paths match the source payload by SHA-256, and ZIP/7Z/TAR/GZIP synthetic smoke passed from the extracted image. A fresh 0.5.2.0 sparse Explorer MSIX from the same payload also built and verified. Exact artifacts and hashes are in `docs/TRY_IT.md`. A fresh read-only gate check confirms Explorer registration is blocked by machine policy `AllowAllTrustedApps=0`; no setting or package registration was changed. The MSI still does not own the sparse-package registration lifecycle; production signing, clean-machine install/upgrade/uninstall, live Explorer acceptance, remaining UI accessibility/keyboard/responsive walkthroughs, ARM64 runtime execution, sustained native fuzzing, and owner-approved product terms remain open.

| Area | Status | Evidence / remaining gate |
|---|---|---|
| Windows Release validation | PASS | Full R13 passed 1,062 tests across 12 suites and all 18 phases on the corrected source; WinUI x64 Release had 0 warnings/errors. Transcript: `artifacts/r13-windows-validation-20261123-053458.txt`. |
| ZIP / 7Z / TAR / GZIP workflows | PASS (payload + MSI image) | Current R13 payload and the extracted current MSI administrative image passed create/test/list/extract for all four formats with synthetic Arabic, nested, and empty files; SHA-256 matched for all extracted files. All 736 MSI files also match the payload by path and SHA-256. Evidence: `docs/TRY_IT.md`. |
| RAR sample smoke | PASS (limited) | 6 user-designated RAR samples passed integrity and 33 Arabic entry paths listed; one non-archive was refused. `artifacts/v4-rar-sample-smoke-20261029.txt`. No extraction or sample writes were performed. |
| WinUI x64 Release payload | PASS (build); live acceptance PARTIAL | The refreshed app built without warnings/errors. Browse opened and tested a synthetic ZIP with 2 entries and no checksum errors; the Operations card is now visually clear in Light theme. Earlier Browse, Create, and Settings checks were on 2026-11-13 (`L38`). Keyboard-only, accessibility, narrow-width, and complete workflow acceptance remain open. |
| Brand identity | PASS (asset integration) | Approved brand assets are present under `assets/brand`; app title bar and package assets reference NOBA marks. Full visual-state acceptance remains part of `L38`. |
| Sparse Explorer package | PASS (DEV build/verification only) | Current-source 0.5.2.0 MSIX built from the R13 payload; exact `CN=NOBA-DEV-ONLY` and SignTool verification passed with zero warnings/errors. SHA-256 and artifact path are in `docs/TRY_IT.md`. It is not production signing or deployment. |
| Explorer cold-start warmup | PASS (harness + code/build) | G.1 measured 5 Windows runs; full warm path completed in 221–249 ms, with first visible menu at 0.90–2.81 ms. Cold GetState now queues that path in a CRT-safe background worker; the adapter is kept loaded while it runs. The native Release DLL compiled cleanly and the full Windows validation passed. Live Explorer behavior is still unverified because package registration is policy-blocked. |
| Core MSI | PACKAGE VALIDATION PASS / INSTALL ACCEPTANCE PARTIAL | Current-source unsigned MSI automatically passed WiX ICE validation; separate DEV-signed MSI passed SignTool. Its administrative image was extracted and all 736 files matched the payload by path and SHA-256; four-format smoke passed from that image. Neither package was installed. Production trust and clean-machine lifecycle acceptance remain unverified (`docs/TRY_IT.md`). |
| Production release signing | NOT VERIFIED | No production signing credential is available; the certificate used is development-only. |
| MSI install / upgrade / uninstall | NOT VERIFIED | No clean-machine lifecycle run has been completed. Sparse MSIX deployment and registration are not integrated into the MSI lifecycle. |
| Explorer modern menu | NOT VERIFIED / BLOCKED HERE | Fresh read-only preconditions check confirms registration is blocked by machine policy `HKLM\SOFTWARE\Policies\Microsoft\Windows\Appx\AllowAllTrustedApps=0` (`L5`). No policy change or registration was attempted. |
| ARM64 runtime | NOT VERIFIED (build PASS) | The self-contained ARM64 payload built; execution still requires ARM64 hardware. |
| Sustained native fuzzing | NOT VERIFIED | Bounded process-isolated 7Z/RAR mutation tests pass; sustained coverage-guided native fuzzing remains open (`L34`). |
| Product terms / license | NOT VERIFIED | No approved NOBA product terms were supplied. Release distribution needs an owner-approved license and notices; legal terms must not be invented as an engineering default. |
| Unsupported capabilities | NOT SUPPORTED | Split-volume creation and archive link creation are unsupported (`L7`, `L42`). Resource-budget checks cover LZMA/LZMA2/PPMd native method metadata; other codec estimates and nested-archive depth remain open (`L43`). |
| Release recommendation | FAIL — not ready for production | Release signing, integrated sparse-package lifecycle, clean-machine MSI lifecycle, Explorer acceptance, remaining live WinUI acceptance, ARM64 execution, sustained native fuzzing, and approved product terms remain release gates. The current output is suitable only for controlled evaluation with explicit DEV-signing limitations. |

---
## 6. Technical debt register

Recorded rather than fixed, because none of these affects product reliability today. Each needs a
decision, not silence.

| ID | Item | Why deferred | Costs us |
|---|---|---|---|
| DEBT-02 | `PausableStream`'s per-write gate is not isolated by a test | Three observables were tried; none can separate it from the per-entry gate — the abandoned temp file is deleted before assertion, and byte progress is only reported on entry completion | The per-write guarantee rests on the argument, not a test |
| DEBT-03 | The alpha CLI is refreshed only by `alpha.ps1` | Rebuilding it in `validate.ps1` would slow every run | A stale binary can be mistaken for the current drop; `validate.ps1` now warns |
| DEBT-06 | `EngineWorkspace._outcomes` / `_testResults` are drained only by the awaiting caller | Every current caller awaits, so nothing accumulates | A future caller that starts an operation without awaiting would leak an entry — DROP 09 concurrency must revisit it |
| DEBT-05 | `FORMAT_SUPPORT.md` still describes the 1.0 target matrix as if current | Rewriting it belongs with DROP 05 | The document overstates what ships |
| DEBT-07 | `CreatePage` rebuilds its whole input list on every notification | The list is what a person selected by hand; a thousand-item selection is not a real case yet | A very large manual selection would redraw more than it needs to |
| ~~DEBT-08~~ | ~~The Create screen offered profiles but not a numeric level.~~ **Closed 2026-11-07:** Create now exposes every numeric level 0–9 alongside named profiles, identifies the custom state, and persists the exact level across restarts. Presentation tests cover all ten values; SettingsStore tests cover round-trip and clamping. | Closed |

| DEBT-09 | `ARC-055` treats any `"zip"`-shaped string literal in the App project as a format decision | A literal used for something innocent would be a false positive | A future unrelated literal needs a rename or a rule refinement — not a suppression |

---

## 7. Standing rules for every drop

These are not restated per drop. They apply always.

- No `#pragma`, no `NoWarn`, no suppression, no catch-all `try/catch`, no timeouts that hide a defect.
- Never weaken `ResourceGuard` to make anything pass.
- Never bypass the Operation Queue.
- No business logic in WinUI code-behind.
- No sync-over-async where the architecture forbids it — an architecture test enforces this.
- No fake tests, no timing-based tests that pass by accident, no test that silently skips the
  behaviour it names.
- Every drop that changes implementation bumps `BuildStamp`.
- Colour alone never carries meaning: icon **and** text **and** state.
- Latin digits for technical values in both languages.
- **Windows runtime results come only from a Windows run.** Nothing executed on the build machine is
  ever reported as Windows-proven.

**Follow-up verification (2026-11-23, 06:04 Cairo):** corrected the opt-in native mutation runner to use the xUnit v3 single-dash `-method` selector. Three deterministic seeds (1001, 2026, 7007) each ran 128 mutations against both synthetic 7Z and RAR inputs in isolated CLI processes: 768 inputs total, with no abnormal exit, unhandled exception, or timeout. Transcript: `artifacts/native-fuzz-20261123-060651.txt`. This is bounded process-isolated mutation testing; it does **not** close sustained coverage-guided fuzzing (L34). After adding the runner and environment-controlled iteration/seed inputs, the complete Windows Release R13 gate was rebuilt and rerun: 1,062 tests across 12 suites, 0 failures/errors/skips, all 18 phases passed, and WinUI x64 built with 0 warnings/errors (`artifacts/r13-windows-validation-20261123-060014.txt`). Production signing, clean-machine MSI lifecycle, integrated sparse-package lifecycle, Explorer registration/live acceptance, full UI accessibility/keyboard/responsive acceptance, ARM64 runtime execution, sustained coverage-guided fuzzing, and owner-approved product terms remain open.

**Follow-up verification (2026-11-23, 06:07 Cairo):** built a fresh 736-file portable x64 release-candidate payload from the then-validated source at `artifacts/app-v4-20261123-release-candidate/`; its native manifest, app-local runtime, ShellBridge, argument round trips, SBOM, notices, and four-format smoke passed. This was superseded by the 06:31 source validation and fresh payload below.

**Follow-up verification (2026-11-23, 06:31–06:38 Cairo):** the complete R13 Windows Release gate passed: 1,062 tests across 12 suites, 0 failures/errors/skips, all 18 phases green, WinUI x64 at 0 warnings/errors (`artifacts/r13-windows-validation-20261123-063104.txt`). A fresh source-built 736-file evaluation payload at `artifacts/app-v4-20261123-final-review/` passed the native library manifest check (7-Zip 26.05 SHA-256 `78BF6B668D75801E3AA180B4CCB16E6D8395FBA80DEC8A065055BB6F8DFABB82`), nine argument round trips, app-local hostfxr/ShellBridge query, notices and CycloneDX SBOM; ZIP/7Z/TAR/GZIP synthetic create/test/list/extract passed with Arabic, nested, and empty-file SHA-256 matches (`artifacts/portable-smoke-20261123-final-review.txt`). The bounded 768-input native mutation run passed (`artifacts/native-fuzz-20261123-063507.txt`). Explorer preconditions remain blocked by machine policy `AllowAllTrustedApps=0`; no policy or registration changes were made. An initial memory probe was invalid because a tiny source caused 7-Zip to reduce its 64 MiB dictionary to 4 KiB. A corrected 96 MiB synthetic-source integration probe now verifies actual LZMA2, LZMA and PPMd method properties and that each is refused under a 1 MiB budget before files are written; see the current validation update below. This remains an evaluation candidate: production signing, MSI clean-machine install lifecycle, integrated Explorer lifecycle/acceptance, keyboard/accessibility/responsive and full live UX acceptance, ARM64 execution, sustained coverage-guided fuzzing, and owner-approved product terms remain release gates.
