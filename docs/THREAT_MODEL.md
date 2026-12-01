# NOBA Archive — Security Threat Model

> **Status:** Phase 0. Every mitigation listed here has a corresponding test ID in
> [TESTING.md](TESTING.md); a mitigation without a passing test is not a mitigation.
> **Date:** 2026-08-19 · **Method:** asset/trust-boundary analysis with STRIDE per boundary

---

## 1. Why an archiver is a high-value target

An archive manager routinely opens files that arrived by email, chat, or download from a stranger, and
then writes their contents to the user's disk. It is a file-parsing engine with write privileges — the
same shape as the bugs that have been exploited in the wild against this product category:

| CVE | Product | Class | Lesson taken |
|---|---|---|---|
| `CVE-2025-8088` | WinRAR | Path traversal via NTFS **alternate data stream** entry names; exploited as a zero-day by multiple actors | The entry name is attacker data in *every* Windows-specific dimension, not just `..` |
| `CVE-2025-6218` | WinRAR | Directory traversal on extraction | Traversal defence must be canonical-path based, not string-based |
| `CVE-2025-11001` / `-11002` | 7-Zip | **Symlink** handling → directory traversal → RCE; actively exploited | A trusted backend is still a source of unsafe writes |
| `CVE-2025-55188` | 7-Zip | Symlink handling → arbitrary file write | Same |
| `CVE-2023-38831` | WinRAR | Filename/extension spoofing leading the user to execute the wrong file | Display safety is a security control, not cosmetics |

**Architectural consequence:** the backend never decides where a byte lands (ARCHITECTURE.md §5.3).
NOBA Archive's extraction writer is the only component that touches the destination filesystem, so this
whole class is defended once, in code we control and test — including against defects in `7z.dll` itself.

---

## 2. Assets

| # | Asset | Why it matters |
|---|---|---|
| A1 | The user's filesystem outside the chosen destination | Arbitrary write ⇒ persistence ⇒ code execution |
| A2 | Archive passwords and derived keys | Compromise unlocks the user's protected data |
| A3 | Archive contents (confidentiality) | Must not leak to temp files, logs, or other users |
| A4 | Archive contents (integrity) | Silent corruption is worse than a loud failure |
| A5 | Process integrity of NOBA Archive | Memory-safety / interop abuse ⇒ code execution |
| A6 | Host availability (CPU, RAM, disk) | Bombs cause DoS and can fill the system drive |
| A7 | User's trust decisions | Spoofed names cause the user to run the wrong thing |
| A8 | The install directory and shell registration | Tampering ⇒ persistent code execution as the user |

## 3. Trust boundaries

```text
   ┌──────────────── UNTRUSTED ────────────────┐
   │ archive bytes · entry names · link targets │
   │ declared sizes · CRCs · attributes         │
   │ comments · timestamps · volume references  │
   └──────────────────┬────────────────────────┘
                      │  TB1: parse
        ┌─────────────▼─────────────┐
        │ Provider (managed / 7z.dll)│   decode only, no filesystem access
        └─────────────┬─────────────┘
                      │  TB2: validate  ◄── NOBA.Archive.Security
        ┌─────────────▼─────────────┐
        │ Extraction writer          │   sole owner of destination writes
        └─────────────┬─────────────┘
                      │  TB3: write
        ┌─────────────▼─────────────┐
        │ User filesystem            │
        └────────────────────────────┘

   TB4: UI ↔ user (password entry, conflict prompts, name display)
   TB5: process ↔ native 7z.dll (interop / DLL loading)
   TB6: installer ↔ OS (shell registration, install directory ACLs)
```

**TB2 is the security core of the product.** Everything crossing it is hostile until proven otherwise.

---

## 4. Threats and mitigations

### T1 — Path traversal (A1) · *Elevation / Tampering*

**Vectors:** `..\`, `../`, mixed separators, `....\\`, over-long paths that truncate, `%2e%2e`,
Unicode look-alike separators, absolute paths (`C:\Windows\...`), drive-relative (`C:file`),
UNC (`\\server\share`), device paths (`\\?\`, `\\.\`), and NTFS **ADS** suffixes (`readme.txt:run.ps1`).

**Mitigation (`IPathPolicy`, `NOBA.Archive.Security`):**

1. Reject any entry path containing `\0`, a control character, or `:` other than a legal drive colon
   that we already reject anyway. **ADS in an entry name is always rejected** — no exceptions.
2. Normalise separators, reject rooted paths, reject any `..` segment (do not "resolve" it — reject it).
3. Reserved device names (`CON PRN AUX NUL COM1..9 LPT1..9`, including with extensions) and names with
   trailing dots or spaces are **not an escape vector — they are Win32 naming impossibilities.** They are
   therefore *deterministically renamed and reported* by default (Skip is a setting), because a Linux
   source tarball containing `aux.h` is legitimate and blocking it would be a usability defect masquerading
   as security. What is never allowed is writing under the requested name.
4. Combine with the destination root, then `Path.GetFullPath`, then verify with
   `destinationRoot` prefix comparison **on the canonicalised, `\\?\`-prefixed form**, with
   `OrdinalIgnoreCase` and a required directory separator at the boundary
   (so `C:\out-evil` is not accepted as inside `C:\out`).
5. Re-verify **after** the file handle is opened, using `GetFinalPathNameByHandle`, to defeat TOCTOU and
   junction swaps that occurred between validation and write.

**Fail mode:** the entry is skipped, the operation continues, and the entry is reported in a "Blocked
entries" summary with the reason. The user is never silently protected — they are told.
**Tests:** `PathPolicyTests` and `HostileArchiveTests.A_hostile_entry_is_refused_and_writes_nothing_outside_the_destination`.

### T2 — Symlink / junction / hardlink abuse (A1) · *Elevation*

**Vectors:** (a) the archive contains a symlink entry whose target escapes the destination;
(b) the archive contains a symlink *and then* a file that writes through it; (c) a pre-existing
junction in the destination redirects our writes; (d) hardlink entries targeting sensitive files.

**Mitigation:**

1. Link entries are currently **always refused**. `WhenInsideDestination` and `Ask` are reserved
   policy values; actual link creation and interactive approval are not implemented.
2. Every write opens with `FILE_FLAG_OPEN_REPARSE_POINT` semantics — we never follow a reparse point we
   did not create — and every intermediate directory is created by us, not assumed.
3. After opening the handle, `GetFinalPathNameByHandle` must still resolve inside the destination
   (this is what defeats vector (b) and (c)).
4. Directory creation is performed one component at a time, rejecting any component that already exists
   as a reparse point unless the user explicitly extracted into that path.
5. All symbolic-link and hardlink entries are refused; this build does not create links or silently
   materialize them as regular files.

**Tests:** `HostileArchiveTests.A_planted_link_in_the_destination_chain_is_refused` and `When_inside_destination_policy_still_refuses_unimplemented_links_instead_of_writing_plain_files`.

**DROP 13 correction:** point 1's "create only if inside destination" setting
(`LinkPolicy.WhenInsideDestination`) does not create links; link creation remains unsupported.
Extraction now refuses every link entry under every `LinkPolicy`, including links whose targets
resolve inside the destination. No link is silently materialized as an ordinary file. A TAR
integration test covers this fail-closed behavior. The CLI's own `extract` always passes
`LinkPolicy.Never` regardless of any flag (a dead `--no-links` ternary was fixed to say that plainly).
Tracked as `L42`.

### T3 — Decompression bombs and resource exhaustion (A6) · *DoS*

**Vectors:** 42.zip-style nesting, single-entry ratio bombs, millions of tiny entries, absurd declared
dictionary sizes, quines, deeply recursive archives.

**Implemented extraction checks fail closed; they do not offer an override prompt.** The two rows marked
inactive below describe policy targets, not protections provided by this build.

| Guard | Default | Behaviour on trip |
|---|---|---|
| Expansion ratio per entry | > 1000:1 | reject while streaming when the observed ratio trips |
| Total expanded size vs archive size | > 500:1 | reject from declared totals, then enforce again against observed totals |
| Total expanded size vs free disk | exceeds free space | block with the disk-space dialog |
| Entry count | > 1,000,000 | reject extraction |
| Path depth | > 64 | reject entry |
| Declared dictionary / memory need | > 25% of physical RAM | Native LZMA/LZMA2 dictionary exponents and PPMd memory exponents in `kpidMethod` are checked before extract/test; verified using 96 MiB input fixtures. Unknown codecs or missing/malformed method metadata remain unbounded by this estimate (L43) |
| Nested-archive auto-open depth | 2 (no auto-open feature; **not active**) | no production call site; no nested archive is auto-opened (L43) |

The active thresholds are code-level defaults, not user-facing settings. There is no override flow for
a legitimate large archive. Declared totals can refuse an archive before writing, but cannot establish
that it is safe; observed streaming totals provide the second check because declared sizes are
attacker-controlled. The native backend conservatively refuses recognized LZMA/LZMA2 and PPMd method
memory estimates above the budget before calling into 7-Zip for extract or test. A native integration
fixture verifies each method using a 96 MiB synthetic source. The optional 7-Zip memory-use callback is
also implemented, but not all handlers invoke it; unsupported or missing method metadata is not proof
of safety. Nested-depth remains inactive until a nested-open feature exists.
**Tests:** `ResourceGuardTests`, the three bomb cases in `HostileArchiveTests`, and
`SevenZipBackendTests.Large_native_decoder_memory_is_refused_before_extract_and_test`. The first
small-source probe was invalid because 7-Zip reduced its effective dictionary; the corrected fixture
asserts the actual native method metadata. Helper tests alone do not establish runtime protection. See L43.

**DROP 13 corrections, hostile re-review of this table against the real code:**

- **"Pause and ask" never happens, for any row.** `ResourceGuard`'s trip is a hard, unconditional
  throw (`GuardedWriteStream.Check`, `ExtractArchiveHandler.Trip`); nothing anywhere in
  `Presentation`/`App`/`Cli` catches a `BombSuspected` error and re-offers with relaxed thresholds.
  Every row above fails closed, not "ask once, informed of the numbers." Documented as the real
  behavior rather than as an environment-specific build limitation. A resumable override prompt is
  not implemented and would require a separate product feature across the engine and presentation.
- **The per-entry ratio guard was provably dead for most entries of a normal solid 7z archive.**
  `ResourceGuard.ObserveEntry` treated a reported `compressed` size of zero as automatically safe —
  but a solid 7z block attributes its whole packed size to the first entry and reports zero for every
  sibling (a provider fact, not a crafted edge case; the managed ZIP path can report the same zero
  from an attacker-declared central-directory field). A crafted archive could put the real packed
  size on an innocuous first entry while every later entry in the block individually expanded to
  gigabytes, and the "expansion ratio per entry" row never fired for any of them. Fixed: a zero
  compressed size at or past the ratio floor now trips the same way an extreme ratio would.
- **"Declared dictionary/memory need > 25% RAM" and "nested-archive auto-open depth > 2" are not
  wired to anything.** `ResourceGuard.CheckMemoryBudget`/`CheckNestedDepth` exist and are unit-tested
  in isolation, but no caller in `Application`/`Backends.SevenZip`/`Formats` ever calls either one —
  the same "built, tested alone, never actually called" shape this document's own T9 DROP 12
  correction already found once in `ITempWorkspaceFactory.SweepOrphans()`. Nothing this product does
  today surfaces a declared dictionary size as a pre-allocation decision or auto-opens a nested
  archive at all, so there is no real call site to wire these into without inventing one; left as a
  documented gap rather than built against a feature that does not exist. Tracked as `L43`.

### T4 — Password and key exposure (A2) · *Information disclosure*

**Mitigations:**

- `Password` is a dedicated type over pooled, pinned memory, zeroed on `Dispose`, with a sealed
  `ToString()` ⇒ `***` and `[JsonIgnore]`/non-serialisable by construction. `SecureString` is not used —
  it is no longer recommended for new development and offers no real protection on modern .NET.
- Never persisted. An in-memory, per-session cache keyed by archive path with a short idle timeout
  prevents re-prompting; it is cleared on window close, session end, and lock/sleep.
- The redacting logger provider (ARCHITECTURE.md §10) is in front of every sink, and a test asserts
  a password passed to `ILogger` does not appear in the output.
- Passwords never reach the command line of a child process (a further reason to prefer in-process
  `7z.dll` over shelling out to `7z.exe`) and never land in temp files.
- Crash dumps: `Environment.FailFast` paths scrub the cache first; minidump collection is off by default.
- Password strength is shown at entry, with a clear statement that ZIP AES-256 and 7z AES-256 key
  strength is bounded by the password.

**Tests:** `SecretRedactorTests`, `RedactionTests`, `CompositionRootRedactionTests`, and `PrimitiveTests.PasswordTests` cover redaction and buffer zeroing. No end-to-end settings/temp/registry scan currently proves non-persistence.

**DROP 13 — TB5 finding, closed 2026-10-28.** The native 7z path now decodes pinned UTF-8
password bytes directly into a clearable `char[]`; it no longer creates an intermediate plaintext
`byte[]` or immutable managed `string`. The callback allocates the required BSTR directly from that
character span. On Windows, `SysAllocStringLen` supplies the allocator 7-Zip expects and owns; on
Linux, the 7-Zip-compatible 4-byte-wide BSTR uses the correct encoded byte length and its temporary
encoded bytes are zeroed after copying. The callback-owned character array is cleared on disposal, and
the writer also clears it if cancellation happens before the callback starts. The BSTR itself remains
plaintext in memory until 7-Zip frees it; its lifetime is imposed by the native callback contract and
is not claimed to be wipeable by this process. Built and exercised on Windows with the installed
`7z.dll`, including 7-Zip password integration coverage and BSTR round trips for empty, ASCII, Arabic,
and non-BMP text. Tracked as `L41`, now closed.

### T5 — Malicious / malformed metadata (A4, A5) · *Tampering, DoS*

Declared sizes, CRCs, entry counts, and offsets are never trusted for allocation or for loop bounds.
Sizes are used as hints for progress and can only make the extraction pre-check refuse; observed bytes
are checked again while streaming. Buffers are pooled and fixed. The managed formats have bounded
mutation coverage, and native 7Z/RAR have process-isolated mutation tests; sustained coverage-guided
fuzzing across every parser remains unverified (L34). CRC/hash verification failures produce
`CorruptData`, and a partially extracted file is deleted rather than left in place.

**Tests:** `HostileArchiveTests` covers corrupt payloads and truncated archives; `ManagedFormatFuzzTests` and `NativeArchiveMutationTests` cover bounded mutation runs. Sustained coverage-guided fuzzing remains open.

### T6 — Filename spoofing at the point of user trust (A7) · *Spoofing*

Right-to-left override (U+202E) and other bidi controls, homoglyphs, double extensions
(`invoice.pdf.exe`), and very long names are rendered so the user sees reality:

- Bidi control characters are stripped from display and replaced with a visible marker; the raw name is
  shown in the details pane.
- The **real** extension and file type are shown in their own column, derived from the actual name tail.
- Executable content types get a distinct icon treatment and a confirmation before *Open from archive*.
- Homoglyph/mixed-script names in the same directory are flagged.

Note that Arabic UI is RTL by design; the mitigation targets *embedded bidi control characters inside a
filename*, not Arabic text, which must render correctly and normally. **Tests:** `Presentation.Tests.BidiTests` and `HostileArchiveTests.A_deceptive_but_contained_name_lands_inside_the_destination`.

### T7 — Mark of the Web loss (A7) · *Spoofing / bypass*

If the archive carries a `Zone.Identifier` ADS (downloaded from the internet), every extracted file
receives the same zone. This is what makes SmartScreen and Office Protected View work downstream.
Losing MOTW on extraction is treated as a **security defect**, not a feature gap. **Tests:** `MarkOfTheWebTests`.

### T8 — Native interop abuse and DLL hijacking (A5, A8) · *Elevation*

- `7z.dll` is loaded by **absolute path** from the install directory with
  `LOAD_LIBRARY_SEARCH_SYSTEM32 | LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR`; the current directory is never in
  the search path. These flags apply only to that load, leaving the process-wide DLL search order intact for Windows App SDK.
- The architecture-specific vendored DLLs' SHA-256 values are recorded in `installer/native-manifest.json` for supply-chain
  traceability. Before loading an application-origin DLL, the runtime compares its SHA-256 with the
  matching architecture entry in the adjacent `native-manifest.json`. A missing manifest or mismatch
  appears as a localized Settings warning; loading continues so replaceable 7-Zip builds remain usable.
  This detects an unexpected DLL change only while the packaged manifest remains trusted; it does not
  authenticate a manifest replaced alongside the DLL.
- All interop is `SafeHandle`-based; no raw `IntPtr` ownership, no `unsafe` outside the interop project.
- Install directory is `%ProgramFiles%` with default ACLs (non-admin users cannot write to it).
- The app requests `asInvoker` — never `requireAdministrator`, never auto-elevation.

**Tests:** `SevenZipLibraryIntegrityVerifierTests` cover a matching hash, a mismatch, and a missing manifest. The x64 app and payload build pass; live Settings display and the signed-install ACL remain release gates. Packaging test `PKG-004` is still required.

### T9 — Temp-file leakage (A3) · *Information disclosure*

Preview files are extracted one entry at a time under the app's per-user `%LOCALAPPDATA%` data root,
never in shared `%TEMP%`. Each preview gets a random session directory and an ownership marker. On app
startup, marked non-reparse-point session directories older than seven days are removed. The file is
kept after launching its associated viewer because that process may still need it; closing the viewer
does not trigger cleanup. Encrypted previews therefore remain as plaintext until cleanup succeeds, and
the app does not claim secure erasure. **Tests:** `PreviewSessionStoreTests` cover session file
resolution, deletion and seven-day expiry; `RealProcessCrashTests` prove orphan cleanup after a real
extraction-process kill. These tests do not claim secure erasure.

**DROP 12 correction and follow-up, 2026-10-28:** the sweeper (`ITempWorkspaceFactory.SweepOrphans()`)
existed and was tested in isolation, but nothing called it from a real startup path — this paragraph
described that as live before it was true. The CLI calls it on every invocation; WinUI now schedules it
after first activation on a worker thread, so it does not delay first paint. Scratch workspace names
include their creator PID as well as the operation id: this prevents collisions between per-process
operation sequences and lets a concurrent sweep recognize a directory as live before `.noba-owner` is
written. `TempWorkspaceTests` plus a marker-window test cover workspace cleanup and safe concurrent
creation. The create/update staging file beside the destination
(`ArchivePublisher`) had the same gap — reclaimed only on a thrown exception, never on a killed
process — and now gets the identical PID-stamped-name-plus-sweep treatment. Extraction's per-entry temp
files now carry the owning PID and are swept once per destination directory; `RealProcessCrashTests`
prove cleanup after a real mid-extraction process kill (L39 closed in DROP 13 follow-up).

### T10 — Destructive-operation mistakes (A4) · *Tampering by accident*

"Delete source files after archiving" runs **only after** the created archive has been re-opened, listed,
and integrity-tested; a failure anywhere aborts the delete. Overwrite never happens under any policy the
user did not choose. Files are sent to the Recycle Bin where possible, not hard-deleted.
**Tests:** `APP-030`, `APP-031`.

### T11 — Supply chain (A5, A8) · *Tampering*

Central package management with pinned versions and a committed lock file, NuGet package signature
verification enabled, dependency review before any addition (DEPENDENCIES.md), `dotnet list package
--vulnerable` in CI, SBOM generated at release, and code-signing readiness for the app, the installer,
and the shell extension. No dependency is added without a licence and maintenance check.

### T12 — Update channel (deferred, A5)

Auto-update is **disabled in 1.0**. The `IUpdateService` seam exists with no URL. When enabled, the
design requires: HTTPS-only, signature verification of the payload before execution, no auto-install
without consent, and rollback on failure. Shipping an unverified updater is a worse vulnerability than
having no updater.

---

## 5. Explicitly out of scope

- Defending against an attacker who already has code execution as the user.
- Defending against a malicious local administrator or a compromised OS.
- Anti-malware scanning of archive contents (we set MOTW and stay out of AV's way).
- Side-channel resistance of the underlying crypto implementations in `7z.dll`.
- Protecting archive contents from the user who owns them.

## 6. Security acceptance gate

NOBA Archive does not ship 1.0 unless:

- [ ] Every current security scenario in [TESTING.md](TESTING.md) has passing evidence or remains an explicit release blocker; all required release gates are closed.
- [ ] A fuzz run over ZIP/7Z/TAR/RAR parsing completes with no crash and no unhandled exception.
      *(Bounded process-isolated mutations for synthetic 7Z/RAR now pass on Windows; sustained
      coverage-guided fuzzing remains outstanding (L34).)*
- [x] No path in the codebase writes to the destination outside the extraction writer (architecture test).
      *(`Nothing_outside_infrastructure_writes_to_the_filesystem_by_path`, Architecture.Tests — DROP 06.)*
- [x] The redaction test passes for every logging sink.
      *(`SEC-024`, `CompositionRootRedactionTests.cs` — DROP 06. Proves the real `CliApplication.
      CreateHostServices` composition root, not only the isolated `RedactingLoggerProvider`; the
      WinUI `App.xaml.cs` call site got the identical fix but is WINDOWS-UNVERIFIED, reviewed by
      inspection only.)*
- [x] Extraction is verified to preserve MOTW on NTFS (`MarkOfTheWebTests`; included in Windows Release validation).
- [ ] The packaged 7-Zip 26.05 binaries match the architecture hashes in the manifest and are the latest upstream release verified on 2026-10-29 ([official releases](https://github.com/ip7z/7zip/releases)). Repeat the release-note/CVE review when cutting a release.
- [ ] A written security review of the extraction writer has been completed and signed off (Phase 7).
