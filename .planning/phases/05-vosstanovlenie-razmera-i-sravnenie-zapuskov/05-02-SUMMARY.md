---
phase: 05-vosstanovlenie-razmera-i-sravnenie-zapuskov
plan: '02'
subsystem: watcher
tags: [dotnet, watcher, filesystemwatcher, utf8, byte-limits, process-output, tdd, mstest]
requires:
  - phase: 05-vosstanovlenie-razmera-i-sravnenie-zapuskov
    provides: "05-01 WR-01/WR-02 lock ordering, incomplete-snapshot retry and watcher tests"
provides:
  - "WR-03: missing watch targets subscribe recursively to the nearest existing ancestor; overflow and watched-root deletion rebuild subscriptions without duplicates"
  - "WR-04: stdout/stderr are read concurrently with fixed 8 KiB buffers into byte rings (28672 bytes per stream); journal tails are at most 8192 UTF-8 bytes; failure report is at most 65536 UTF-8 bytes"
  - "docs/WATCHER.md updated for WR-01–WR-04 and actual post-fix verification results (157 tests)"
affects: [phase-05, 05-03]
actuals:
  tokens: 12314
  tasks: 3
  commits: 5
plan_head_before: 3c22fe40a30a41c3276f02e06ea14924696d3d7c
plan_head_after: 6f8094649fc796ec9085ace572674fdded919135

tech-stack:
  added: []
  patterns:
    - "ResolveSubscription: existing directory -> itself recursive; existing file -> parent non-recursive; missing target -> nearest existing ancestor inside root recursive"
    - "Subscriptions are deduplicated by directory (OrdinalIgnoreCase) with recursive=true winning; Error/disappeared-root rebuilds are single-flight via ThreadPool and dispose old watchers outside the lock"
    - "ProcessCommand reads StandardOutput/StandardError BaseStream asynchronously with fixed 8192-byte buffers into BoundedOutputTail byte rings (28672 bytes each); readers are awaited up to 2 s after exit/kill/cancel"
    - "Utf8Text.TruncateTailUtf8 keeps the longest suffix that fits the UTF-8 byte limit without splitting a scalar; BoundedOutputTail trims leading continuation bytes before decoding"
    - "RepairCoordinator.BuildFailureReport caps 65536 UTF-8 bytes, keeping the steps header and truncation marker when they fit"
key-files:
  created: []
  modified:
    - src/FloatingWatch.Watcher/WatcherLoop.cs
    - src/FloatingWatch.Watcher/ProcessCommand.cs
    - src/FloatingWatch.Watcher/RepairCoordinator.cs
    - tests/FloatingWatch.Tests/WatcherProcessTests.cs
    - tests/FloatingWatch.Tests/WatcherVerificationTests.cs
    - docs/WATCHER.md
key-decisions:
  - "WR-03: a missing watched target never rejects configuration; it is observed through the nearest existing ancestor recursively, so a later-created directory and files inside it are seen without a manual re-subscribe"
  - "WR-03: existing file targets keep the parent non-recursive subscription; directory targets stay recursive; duplicate directory requests are merged case-insensitively with recursive winning"
  - "WR-03: FileSystemWatcher.Error or an event for a subscribed directory/ancestor schedules a single-flight rebuild; old watchers are disposed outside the subscription lock and a snapshot is requested after the rebuild"
  - "WR-04: ProcessCommand keeps at most 28672 bytes per stream in a fixed byte ring (about 56 KiB per step); no OutputDataReceived/BeginOutputReadLine line buffering remains"
  - "WR-04: journal fields outputTail/stdoutTail/stderrTail are each truncated from the end to at most 8192 UTF-8 bytes via the shared Utf8Text.TruncateTailUtf8 helper"
  - "WR-04: the failure report is capped at 65536 UTF-8 bytes; header and marker are kept when they fit, otherwise a UTF-8-safe tail is returned; the file stays UTF-8 without BOM"
  - "Reader tasks are always awaited after normal exit or timeout (bounded 2 s drain) and before rethrowing a host cancellation; an inherited pipe handle cannot hang the watcher forever"
patterns-established:
  - "TDD commits: test(05-02) RED 7de7ba2/3ab1389 precede fix(05-02) GREEN 2b7f4ae/f6c7ec9"
  - "Process output tests use raw UTF-8 bytes via PowerShell [Console]::OpenStandardOutput/OpenStandardError to avoid console code-page ambiguity"
  - "Byte-limit assertions use Encoding.UTF8.GetByteCount on journal fields and FileInfo.Length on the report, plus strict UTF-8 decoding and BOM checks"
requirements-completed: [BENCH-01]
coverage:
  - id: D1
    description: "WR-03: a directory and file created after startup inside a missing watch target are detected through a recursive subscription to the nearest existing ancestor; existing targets and the path filter still work; overflow/root loss rebuilds subscriptions"
    requirement: "BENCH-01"
    verification:
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherProcessTests.cs#DirectoryCreatedAfterStartIsWatchedRecursively"
        status: pass
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherProcessTests.cs (all pre-existing process tests in full run)"
        status: pass
    human_judgment: false
  - id: D2
    description: "WR-04: multi-megabyte unterminated stdout/stderr lines do not hang the watcher, both streams are drained, captured tails are byte-bounded and journal fields are at most 8192 UTF-8 bytes without split-character corruption"
    requirement: "BENCH-01"
    verification:
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherVerificationTests.cs#LongOutputWithoutNewlinesIsBoundedInBytesAndBothStreamsDrain"
        status: pass
      - kind: unit
        ref: "tests/FloatingWatch.Tests/WatcherVerificationTests.cs#BoundedOutputTailKeepsOnlyByteLimit"
        status: pass
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherVerificationTests.cs#JournalAndFailureReportTruncateOutputTail"
        status: pass
    human_judgment: false
  - id: D3
    description: "WR-04: failure report is at most 65536 UTF-8 bytes, valid UTF-8 without BOM, keeps failedStep/header and truncation marker, and timeout/missing-step behavior is preserved"
    requirement: "BENCH-01"
    verification:
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherVerificationTests.cs#LongOutputWithoutNewlinesIsBoundedInBytesAndBothStreamsDrain"
        status: pass
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherVerificationTests.cs#VerificationTimeoutKillsProcessTree"
        status: pass
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherVerificationTests.cs#MissingStepExecutableStopsWithConfigurationError"
        status: pass
    human_judgment: false
  - id: D4
    description: "docs/WATCHER.md accurately describes lock-before-state, missing watch targets, incomplete-snapshot retries, byte limits and records actual post-WR-01–WR-04 verification results"
    requirement: "BENCH-01"
    verification:
      - kind: manual_procedural
        ref: "docs/WATCHER.md sections «Состояние state.json и lock», «Классификация проверки», «После исправлений WR-01–WR-04»; text was checked against the code and the recorded full-run output"
        status: pass
    human_judgment: true
    rationale: "Documentation accuracy and readability require a human judgment; the factual numbers were matched against the actual dotnet test output."
duration: 16min
completed: 2026-12-22
status: complete
---

# Phase 5 Plan 02: Late-created watch targets and byte-bounded process output Summary

**Watcher now sees files created in directories that were missing at startup and captures multi-megabyte unterminated output through fixed byte rings with strict UTF-8 limits for captured tails, journal fields and the repair report.**

## Performance

- **Duration:** 16 min
- **Started:** 2026-12-22T14:19:13Z (17:19:13+03:00, base commit time)
- **Completed:** 2026-12-22T14:35:26Z (17:35:26+03:00)
- **Tasks:** 3
- **Files modified:** 6
- **Measured commits:** 5 in `3c22fe4..6f80946`; the SUMMARY metadata commit is the sixth commit of the plan and is not included in the measured count above
- **Actual estimate-scale tokens:** 12 314 (49 255 diff chars / 4 over `3c22fe40a30a41c3276f02e06ea14924696d3d7c..6f8094649fc796ec9085ace572674fdded919135`, excluding `.planning`; plan estimate 45 000)

## Accomplishments

- **WR-03 fixed.** `WatcherLoop.ResolveSubscription` keeps existing directories recursive and existing file targets on their non-recursive parent, but a missing target now resolves to the nearest existing ancestor inside `root` with `IncludeSubdirectories=true` (`FindNearestExistingDirectory` walks upward from the target to the root). A directory created at runtime never needs a manual re-subscription: the recursive ancestor subscription delivers creation/change events for files inside it, and `WatchedPathFilter` still limits which paths count. Duplicate directories are merged case-insensitively with recursive winning.
- **Subscription recovery.** Every `FileSystemWatcher` now handles `Error`; an error (including buffer overflow) or an event for a subscribed directory/ancestor schedules a single-flight rebuild via `ThreadPool`. Rebuilds run under `_subscriptionGate`, replace all subscriptions from the current nearest existing ancestors, dispose the old watchers outside the lock, and request a snapshot so missed changes are noticed. Existing targets, the path filter, debounce and the single-episode rule were unchanged.
- **WR-04 fixed in process capture.** `ProcessCommand.RunAsync` no longer uses `OutputDataReceived`/`BeginOutputReadLine`. After `Start()` it starts two asynchronous reader tasks over `StandardOutput.BaseStream`/`StandardError.BaseStream`, each using a fixed 8192-byte buffer and a `BoundedOutputTail` byte ring of 28672 bytes per stream (about 56 KiB per step). No line-sized allocation exists, so a multi-megabyte line without `\n` is never buffered whole. Readers are awaited after normal exit, after the timeout tree kill and before rethrowing host cancellation, with a bounded 2 s drain so an inherited pipe handle cannot hang the watcher. Exit code, `timedOut`, `durationMs`, Win32Exception/IOException start handling and the existing timeout window are preserved.
- **Byte-bounded UTF-8 output.** `Utf8Text.TruncateTailUtf8` keeps the longest suffix whose UTF-8 representation fits a byte limit without splitting a scalar (it accounts for surrogate pairs and replacement-fallback surrogates). `BoundedOutputTail.ToString` drops leading continuation bytes of a split character, decodes UTF-8 with replacement fallback and re-clamps the decoded string. `WatcherLoop` now uses `MaximumOutputTailBytes = 8192` for the combined `outputTail` and both individual tails written to the journal. `RepairCoordinator.BuildFailureReport` caps the report at 65536 UTF-8 bytes and keeps the `steps:` header plus `...[output truncated]...` marker and tail when they fit; otherwise it returns a UTF-8-safe suffix. Reports stay UTF-8 without BOM.
- **New tests:** `DirectoryCreatedAfterStartIsWatchedRecursively` (real watcher, missing `src/NewFeature`, directory then file created after debounce), `LongOutputWithoutNewlinesIsBoundedInBytesAndBothStreamsDrain` (about 1 MiB ASCII + 30 000 euro/dzhe characters per stream on every step, raw UTF-8, both pipes drained), `BoundedOutputTailKeepsOnlyByteLimit` (unit proof that 3.6 MB appended leaves exactly 28672 bytes and starts on a valid character). Existing `JournalAndFailureReportTruncateOutputTail` now asserts byte counts, strict UTF-8 and absence of BOM.
- **Docs updated.** `docs/WATCHER.md` now states: directory → lock → `Exists`/`Load` order and released lock after corrupt-state exit; recursive nearest-ancestor watching and rebuilds; incomplete-snapshot retry without state writes/episodes; byte-based stream/journal/report limits; and a new «После исправлений WR-01–WR-04» section with the actual 157-test run, SDK version and full SHA. Historical phase-04 results remain as history.

### TDD evidence

- **Task 1 RED (`7de7ba2`):** `DirectoryCreatedAfterStartIsWatchedRecursively` failed on the old subscription with `episode.closed #1 did not appear in the journal` after the 30 s bounded wait; the journal contained only `watcher.started`. After GREEN (`2b7f4ae`) the test passes in about 2.6 s and the episode closes `succeeded` with restore/build/test markers.
- **Task 2 RED (`3ab1389`):** `LongOutputWithoutNewlinesIsBoundedInBytesAndBothStreamsDrain` failed on the old char-based truncation: `journal outputTail must be at most 8192 UTF-8 bytes, got 16373`. After GREEN (`f6c7ec9`) all 10 `WatcherVerificationTests` pass (39 s), including the long-line test, byte limits, timeout tree kill and missing-step configuration error.

## Task Commits

1. `7de7ba2` — test(05-02): add late-created watch directory regression
2. `2b7f4ae` — fix(05-02): resubscribe missing watch targets through nearest ancestors
3. `3ab1389` — test(05-02): add byte-bounded long-output regression
4. `f6c7ec9` — fix(05-02): bound captured output, journal tails and report in UTF-8 bytes
5. `6f80946` — docs(05-02): update watcher behavior and verification after WR-01-WR-04

**Plan metadata:** final `docs(05-02): complete WR-03/WR-04 watcher hardening plan` commit containing this SUMMARY (see `git log -1`).

## Commands and Verification

All commands were run from the repository root with the pinned `C:\Users\User\.dotnet-sdk-11.0.100\dotnet.exe` via `PATH`; `dotnet --version` = `11.0.100`.

| Command | Result |
|---|---|
| `dotnet restore FloatingWatch.slnx --locked-mode --source https://api.nuget.org/v3/index.json` | exit 0; all 4 projects restored; no package or lock changes |
| `dotnet build FloatingWatch.slnx --no-restore -warnaserror` (after Task 1) | exit 0; 0 warnings, 0 errors |
| `dotnet test --solution FloatingWatch.slnx --no-build --no-restore --output Detailed` (after Task 1) | exit 0; **total 155, failed 0, succeeded 155, skipped 0**, duration 2m 52s 595ms |
| `dotnet build FloatingWatch.slnx --no-restore -warnaserror` (after Task 2) | exit 0; 0 warnings, 0 errors |
| `dotnet test --solution FloatingWatch.slnx --no-build --no-restore --output Detailed` (after Task 2) | exit 0; **total 157, failed 0, succeeded 157, skipped 0**, duration 3m 27s 057ms |
| `dotnet restore FloatingWatch.slnx --locked-mode --source https://api.nuget.org/v3/index.json` (Task 3) | exit 0; all 4 projects restored |
| `dotnet build FloatingWatch.slnx --no-restore -warnaserror` (Task 3) | exit 0; 0 warnings, 0 errors |
| `dotnet test --solution FloatingWatch.slnx --no-build --no-restore --output Detailed` (Task 3, on code HEAD `f6c7ec9`) | exit 0; **total 157, failed 0, succeeded 157, skipped 0**, duration 3m 39s 364ms |

Targeted runs: WR-03 RED was 1 failed (30 s bounded wait timeout); after GREEN it passed. WR-04 RED was 1 failed (`outputTail` 16373 bytes); after GREEN `WatcherVerificationTests` were 10/10 passed. The full suite was run serially and no test was skipped or weakened. No test infrastructure, packages or Core/WPF code changed.

## Files Created/Modified

- `src/FloatingWatch.Watcher/WatcherLoop.cs` — nearest-existing-ancestor subscription resolution, case-insensitive directory dedup, `Error` handler, disappearance/overflow rebuild, byte-based journal tail helper usage and `MaximumOutputTailBytes`.
- `src/FloatingWatch.Watcher/ProcessCommand.cs` — fixed-buffer concurrent reader tasks, byte-ring `BoundedOutputTail`, `Utf8Text.TruncateTailUtf8`, bounded reader drain; removed `BeginOutputReadLine`/`OutputDataReceived`.
- `src/FloatingWatch.Watcher/RepairCoordinator.cs` — 65536-byte UTF-8 failure report with preserved header/marker when possible.
- `tests/FloatingWatch.Tests/WatcherProcessTests.cs` — `DirectoryCreatedAfterStartIsWatchedRecursively` plus optional `watchTargets` parameter on `WatcherScenario`.
- `tests/FloatingWatch.Tests/WatcherVerificationTests.cs` — long unterminated-output process test, byte-limit assertions for the existing truncation test, `BoundedOutputTailKeepsOnlyByteLimit` unit test, UTF-8 import.
- `docs/WATCHER.md` — updated WR-01–WR-04 behavior and new actual-results section.

## Decisions Made

- Missing target resolution walks upward inside `root`; a missing file target and a missing directory target both get a recursive nearest-existing-ancestor subscription, while existing file targets keep their previous non-recursive parent subscription.
- Subscription rebuild is single-flight (`_resubscribeScheduled`), keeps the path filter authoritative, disposes old watchers outside the lock to avoid callback deadlock, and requests a new snapshot after rebuild.
- The shared `Utf8Text.TruncateTailUtf8` helper lives in `ProcessCommand.cs` (alongside `BoundedOutputTail`) so `WatcherLoop`, `RepairCoordinator` and the decoder use one byte-safe implementation.
- `BoundedOutputTail` exposes `ByteCount` and `ToArray()` for the structural byte-ring test; decoding trims leading continuation bytes and uses replacement fallback only for genuinely invalid internal bytes.
- Reader exceptions are contained inside the reader tasks; `WaitForReadersAsync` waits at most 2 s so inherited pipe handles cannot hold the watcher forever.

## Deviations from Plan

### Process / test-design adjustments

- **WR-03 process test watch set.** The plan's suggested `watch` including existing `src` plus missing `src/NewFeature` would not reproduce WR-03 because the existing recursive `src` subscription already covers its descendants. The test therefore uses `watch = ["src/Sample.cs", "src/NewFeature"]` with an existing `src/Sample.cs`; the old code then subscribes non-recursively to `src` for both targets and misses the later-created `src/NewFeature/Sample.cs`. This is the actual condition described in `04-REVIEW.md` WR-03 and the RED run proved it.
- **Helper placement.** The plan suggested the shared `TruncateTailUtf8` helper in `WatcherLoop.cs`; it was placed in `Utf8Text` in `ProcessCommand.cs` so both `WatcherLoop` and `RepairCoordinator` can call it without depending on each other. Behavior matches the plan.
- **Docs verification SHA.** The Task 3 verification commands ran on code HEAD `f6c7ec9` with the documentation edits present in the working tree; the recorded results are from that actual run and the following `6f80946` commit changes only `docs/WATCHER.md`.
- **Test compile import.** `WatcherVerificationTests.cs` gained `using FloatingWatch.Watcher;` for the structural `BoundedOutputTail` unit test (test-only).

**Total deviations:** no production scope deviations; test-design, helper-location and documentation-run notes above.
**Impact on plan:** None on scope — WR-03/WR-04 only plus their tests and `docs/WATCHER.md`. WR-01/WR-02 are unchanged from 05-01; SAVE-04, RUN-01, README, Core and WPF were not touched.

## Issues Encountered

- An intermediate build of the WR-03 subscription code failed because the watcher-disposal helper had been marked `static` while the event handlers are instance methods; it was made an instance method and the build/tests passed before the GREEN commit. Final code has 0 warnings/errors.
- No unresolved blockers, skipped tests, auth gates or user setup items.

## User Setup Required

None.

## Next Phase Readiness

- WR-01–WR-04 are fixed, documented and covered by regressions; full suite is green at 157/157 on SDK 11.0.100.
- Watcher and docs are ready for the 05-03 baseline freeze; no SAVE-04/RUN-01/README work was started.

---

*Phase: 05-vosstanovlenie-razmera-i-sravnenie-zapuskov*
*Completed: 2026-12-22*

## Self-Check: PASSED

- All 6 modified files exist on disk; task commits `7de7ba2`, `2b7f4ae`, `3ab1389`, `f6c7ec9`, `6f80946` are ancestors of HEAD.
- Final full run on the documented code SHA: total 157, failed 0, succeeded 157, skipped 0; build `-warnaserror` 0 warnings; locked restore exit 0.
- New WR-03/WR-04 tests and all pre-existing watcher tests passed; no stubs, TODO/FIXME placeholders or skipped tests were added.
- `STATE.md`, `ROADMAP.md`, `CONTEXT.md`, other plans, Core and WPF were not modified; the working tree contained only this SUMMARY before its final commit.
