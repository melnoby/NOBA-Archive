# Performance

> Numbers only. `docs/TESTING.md` §3 names this file as where DROP 11's measurements are recorded,
> and rule 25 is explicit: **optimisation happens only after measurement.** Nothing here is a target
> or an SLA — it is what this build did, on this machine, on this date. A regression test that
> actually fails on a real regression lives in `tests/NOBA.Archive.Integration.Tests/PerformanceAndScaleTests.cs`
> (`PRF-###`); this file is measurement, not assertion.

## How to reproduce

- Linux (managed ZIP only — see "What is not measured here" below): `bash scripts/benchmark-linux.sh
  "200 2000 20000" 4096 Release`. Builds `noba-ar` in Release if it is not already built, builds a
  source tree per entry count, and times `create`/`list`/`search`/`extract`/`test` through the real
  CLI, sampling each process's peak resident set size from `/proc/<pid>/status` every 20ms (there is
  no `time -v` on this build image). Also times the native `7z` CLI (`/usr/bin/7z`, already on this
  build image) against the same ZIP format, for a real "competes with 7-Zip" answer on the one format
  both sides can open here.
- Windows (native 7Z backend, solid-archive scaling — R17/R18): `.\scripts\benchmark.ps1`. The
  corrected Windows run below uses a Release CLI build and installed 7-Zip. RAR parsing is not
  measured by this benchmark.

## 2026-10-18 — Linux, managed ZIP, this build container

One run each, no warm-up, no repetition — exactly the caveat `scripts/benchmark.ps1` already states
about its own numbers, and the same reason applies here: a wall clock on shared hardware measures the
hardware as much as the code. Read growth *between* rows, not the absolute seconds, as the thing worth
trusting.

| Entries | noba create | noba create peak RSS | noba list | noba search | noba extract | noba extract peak RSS | noba test | 7z create | 7z list | 7z extract | 7z test |
|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|
| 200 | 0.162 s | 42.3 MB | 0.208 s | 0.213 s | 0.341 s | 46.1 MB | 0.158 s | 0.030 s | 0.028 s | 0.053 s | 0.026 s |
| 2,000 | 0.264 s | 50.3 MB | 0.240 s | 0.216 s | 1.510 s | 54.0 MB | 0.162 s | 0.151 s | 0.027 s | 0.456 s | 0.052 s |
| 20,000 | 1.805 s | 109.9 MB | 0.713 s | 0.507 s | 6.261 s | 117.2 MB | 0.424 s | 1.023 s | 0.081 s | 0.978 s | 0.289 s |

Payload: 4096 bytes per file, flat directory, repeated-character text. Full CSV:
`artifacts/benchmark-linux-20261018-201204.csv` (`scripts/benchmark-linux.sh` timestamps a new one
per run; this is the one behind the table above).

### What this says

- **Extraction scales sub-linearly in entry count, not quadratically.** Entries grew 10x twice
  (200→2,000→20,000); extract time grew 4.4x then 4.1x each step. That is the opposite of R18's
  concern for solid 7z (each step costing *more* than proportionally) — here each 10x step costs
  *less* than proportionally. `PRF-003`/`PRF-004` (new this drop) turn this specific shape into a
  real regression assertion rather than a one-off observation.
- **Peak RSS grows far slower than entry count**: 2.6x the memory for 100x the entries (200 → 20,000).
  Not flat — some growth is expected and correct, since entry metadata itself is O(entries) — but
  nowhere near proportional, which is the empirical shape `ARCHITECTURE.md`'s "constant memory
  regardless of archive size" target asks for. `PRF-001` turns the single-large-file half of that
  claim into a real, repeatable assertion (ratio-based, not an absolute byte ceiling, so it does not
  flake on different hardware).
- **noba-ar is 3–6x slower than the native `7z` CLI at this range**, worse at the smallest size (where
  per-process .NET startup and JIT dominate a sub-second operation) than at 2,000 entries. Expected,
  and not alarming: `7z` is a long-lived native binary doing no path validation or handle
  re-verification; `noba-ar` pays a fresh process start on every CLI invocation *and* routes every
  extracted byte through the hardened extraction writer (`ExtractionWriter`, post-open handle
  re-check, guarded stream) that `7z` simply does not have. The two are not doing the same amount of
  work, and the number says so rather than hiding it.
- **`search` costs about the same as `list`** at every scale (0.21s vs 0.21–0.71s here) — consistent
  with `SearchArchiveHandler` reusing the same metadata-only `ListEntriesAsync` seam `ListArchiveHandler`
  does, filtering as it goes rather than adding a second full pass.

## 2026-10-28 — Windows, native 7Z backend, solid and non-solid

One run per measurement on a Windows host, using the Release `noba-ar.exe` built for this checkout
and `C:\Program Files\7-Zip\7z.exe`. Each archive contains flat, deterministic 4096-byte binary
files with distinct seeded payloads; this keeps the compression ratio below the extraction bomb
guard. The harness drains redirected process pipes asynchronously to `Stream.Null`, so JSON output
is neither decoded nor materialized, avoiding PowerShell capture overhead.

| Shape | Entries | NOBA list | 7-Zip list | NOBA test | 7-Zip test | NOBA extract | 7-Zip extract | Extract ratio |
|---|--:|--:|--:|--:|--:|--:|--:|--:|
| non-solid | 200 | 0.302 s | 0.034 s | 0.247 s | 0.034 s | 0.591 s | 0.125 s | 4.7× |
| solid | 200 | 0.327 s | 0.036 s | 0.254 s | 0.035 s | 0.585 s | 0.134 s | 4.4× |
| non-solid | 800 | 0.288 s | 0.031 s | 0.248 s | 0.057 s | 1.280 s | 0.428 s | 3.0× |
| solid | 800 | 0.283 s | 0.036 s | 0.238 s | 0.040 s | 1.203 s | 0.421 s | 2.9× |
| non-solid | 3,200 | 0.311 s | 0.042 s | 0.244 s | 0.071 s | 4.407 s | 1.615 s | 2.7× |
| solid | 3,200 | 0.297 s | 0.038 s | 0.258 s | 0.042 s | 4.706 s | 1.631 s | 2.9× |

Full CSV: `artifacts/benchmark-20261028-221319.csv`; console transcript:
`artifacts/benchmark-windows-20261028-r17-r18-corrected.txt`.

### What this says

- **R18's quadratic solid-extraction concern was not observed through 3,200 entries.** From 800 to
  3,200 entries, count grew 4× and NOBA solid extraction grew 3.9× (1.203 s to 4.706 s). This is
  evidence about this archive shape and size, not proof for all solid block layouts or larger counts.
- **The performance comparison is now quantified.** NOBA listing took about 8–10× as long as 7-Zip;
  extraction took 2.7–4.7× as long. NOBA also validates paths, rechecks destination handles, and uses
  its guarded extraction writer, so the two extraction paths do different work. The current data
  measures the gap; it does not establish parity with 7-Zip.
- These are single runs without warm-up or repetitions. Treat the numbers as indicative. Earlier
  exploratory numbers from the same date are excluded: repetitive text fixtures tripped the archive
  bomb guard, and the original PowerShell pipeline captured every JSON line into memory.

### What is not measured here

- **RAR and other 7-Zip formats through the native backend.** The Windows run measured 7Z only; RAR
  sample coverage and timings remain open (L33/L34).
- **UI responsiveness and startup-to-interactive.** A full window launch succeeded after the scoped
  native-loader fix (`artifacts/v4-self-contained-launch-20261029.txt`), closing the earlier startup
  crash report. Screen-by-screen responsiveness and accessibility have not been measured in a focused
  acceptance session; see L38.
- **Anything above 20,000 managed-ZIP entries on Linux or 3,200 native-7Z entries on Windows.** These
  are the largest sizes measured by the respective runs.

## 2026-11-05 — current V4 x64 payload follow-up

The freshly published self-contained x64 payload was measured once on the same Windows host with
`scripts/benchmark.ps1`, 4 KiB deterministic binary files, and the installed 7-Zip CLI. This run
confirms the earlier scale shape against the current build; it does not replace repeated or broader
hardware measurements.

| Shape | Entries | NOBA list | NOBA test | NOBA extract | 7-Zip extract | Extract ratio |
|---|---:|---:|---:|---:|---:|---:|
| non-solid | 200 | 0.276 s | 0.245 s | 1.179 s | 0.193 s | 6.1× |
| solid | 200 | 0.293 s | 0.263 s | 0.572 s | 0.167 s | 3.4× |
| non-solid | 800 | 0.288 s | 0.234 s | 1.382 s | 0.506 s | 2.7× |
| solid | 800 | 0.275 s | 0.238 s | 1.377 s | 0.631 s | 2.2× |
| non-solid | 3,200 | 0.314 s | 0.351 s | 6.980 s | 2.723 s | 2.6× |
| solid | 3,200 | 0.374 s | 0.413 s | 5.663 s | 2.458 s | 2.3× |

Solid extraction grew 4.1× for a 4× entry-count increase from 800 to 3,200 entries, consistent with
linear growth at this range. NOBA extraction was 2.2–6.1× slower than 7-Zip in these cases. The
measurements are one run without warm-up and remain indicative, not a parity claim. RAR, repeated
runs, and sizes above 3,200 native-7Z entries remain unmeasured. Transcript:
`artifacts/benchmark-v4-20261105.txt`; CSV: `artifacts/benchmark-20261105-224728.csv`.
