---
phase: 05-vosstanovlenie-razmera-i-sravnenie-zapuskov
plan: '01'
subsystem: watcher
tags: [dotnet, watcher, file-lock, fingerprint, race-condition, tdd, mstest]
requires:
  - phase: 04-fonovaya-proverka-izmeneniy
    provides: "watcher loop, EpisodeStateStore/WatcherProcessLock, SnapshotFingerprint, RepairCoordinator and process tests"
provides:
  - "WR-01: watcher reads Exists/Load only after acquiring the exclusive watcher.lock and keeps the lock for the whole loop; deterministic late-second-watcher regression"
  - "WR-02: SnapshotFingerprintResult(IsComplete, Fingerprint) with per-file staged hashing; incomplete snapshots are retried without state writes, false episodes or repair commands"
  - "RepairCoordinator returns an explicit Failed result for incomplete snapshots at every fingerprint point"
  - "Internal RunWatcherAsync(configuration, cancellationToken, beforeLock) seam; updated corrupt-state lock expectations"
affects: [phase-05, 05-02, 05-03]
actuals:
  tokens: 9353
  tasks: 2
  commits: 4
plan_head_before: 7d07ee48987940da9431ed58dd90aacb03266caf
plan_head_after: 65aea58893c0f27e19d73cfc0c83f8ca3d7192d1

tech-stack:
  added: []
  patterns:
    - "CreateDirectory -> optional test-only beforeLock seam -> WatcherProcessLock.Acquire -> stateStore.Exists/Load -> WatcherLoop; using disposes the lock after normal cancellation and on state-load failure"
    - "SnapshotFingerprint.Compute returns SnapshotFingerprintResult; each file is hashed in its own IncrementalHash and the shared hash receives the file digest only after a full successful read"
    - "Incomplete snapshot (IOException/UnauthorizedAccessException/NotSupportedException) waits and retries with cancellation at the debounce cadence; it never writes state or opens an episode"
    - "RepairCoordinator maps incomplete snapshots to RepairOutcome.Failed with a message instead of equality or SnapshotChanged, before command/commit"
key-files:
  created: []
  modified:
    - src/FloatingWatch.Watcher/Program.cs
    - src/FloatingWatch.Watcher/WatchScope.cs
    - src/FloatingWatch.Watcher/WatcherLoop.cs
    - src/FloatingWatch.Watcher/RepairCoordinator.cs
    - tests/FloatingWatch.Tests/WatcherEpisodeStateTests.cs
    - tests/FloatingWatch.Tests/WatcherChangeDetectionTests.cs
    - tests/FloatingWatch.Tests/WatcherProcessTests.cs
    - tests/FloatingWatch.Tests/WatcherRepairTests.cs
key-decisions:
  - "WR-01: state that grants the attempt budget is read only by the lock owner; the optional hook is an internal method parameter that is null in production, with no static or environment-variable seam"
  - "WR-02: a string fingerprint without a completeness flag is no longer the contract; incomplete snapshots have Fingerprint=null and cannot be compared with the last known value"
  - "Incomplete snapshot retry delay is max(1, debounceMilliseconds); retries are cancelled through the loop token. A missing watch target is still a valid empty contribution; a failed directory enumeration/attribute read is also treated as incomplete"
  - "If the snapshot is incomplete before the repair attempt, the episode becomes repair-exhausted with attemptsUsed=1 instead of resetting or bypassing the single-attempt budget; no command is executed"
  - "Incomplete snapshots inside RepairAsync (pre-attempt, copied worktree, after-command) return Failed with an explicit message, do not commit, and keep an already-created worktree path"
  - "The fingerprint is now SHA-256 over concatenated per-file SHA-256 digests (path, NUL, length bytes and content are inside each digest). Fingerprints persisted by the pre-fix watcher are not compatible, so a first start against such state may open one real startup episode"
patterns-established:
  - "TDD commits: test(05-01) RED commits 219cb60/560c775 precede fix(05-01) GREEN commits 355a091/65aea58"
  - "Deterministic lock race: pause the second in-process watcher at beforeLock, finish and cancel the first, release the second, then assert terminal state is not replayed"
  - "Process read-failure test holds Sample.cs with FileShare.None, touches a temporary watched file to wake FileSystemWatcher, releases without content changes, then makes exactly one real edit"
requirements-completed: [BENCH-01]
coverage:
  - id: D1
    description: "WR-01: the watcher acquires watcher.lock before reading Exists/Load, holds it for the loop, releases it on exit/error, and a late second watcher reads the saved repair-exhausted state without repeating verification or repair"
    requirement: "BENCH-01"
    verification:
      - kind: unit
        ref: "tests/FloatingWatch.Tests/WatcherEpisodeStateTests.cs#LateSecondWatcherReadsTerminalStateOnlyAfterAcquiringLock"
        status: pass
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherEpisodeStateTests.cs#CorruptStateFailsClosedWithoutRunningCommands"
        status: pass
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherEpisodeStateTests.cs#SecondWatcherOnSameStateDirectoryExitsAndFirstKeepsRunning"
        status: pass
    human_judgment: false
  - id: D2
    description: "WR-02: a transient read failure marks the snapshot incomplete, does not change the fingerprint/state or open an episode; after recovery the same snapshot is equal and a real change opens exactly one episode"
    requirement: "BENCH-01"
    verification:
      - kind: unit
        ref: "tests/FloatingWatch.Tests/WatcherChangeDetectionTests.cs#SnapshotFingerprintIsIncompleteWhenWatchedFileCannotBeRead"
        status: pass
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherProcessTests.cs#ExclusiveWatchedFileReadFailureDoesNotOpenEpisodeUntilContentChanges"
        status: pass
    human_judgment: false
  - id: D3
    description: "WR-02: RepairCoordinator treats an incomplete snapshot as Failed, runs no repair command and creates no worktree/commit"
    requirement: "BENCH-01"
    verification:
      - kind: unit
        ref: "tests/FloatingWatch.Tests/WatcherChangeDetectionTests.cs#RepairCoordinatorRefusesIncompleteSnapshotWithoutRunningCommand"
        status: pass
    human_judgment: false
duration: 10min
completed: 2026-12-22
status: complete
---

# Phase 5 Plan 01: Watcher lock order and incomplete-snapshot hardening Summary

**Watcher reads the attempt-budget state only while holding the exclusive lock and treats unreadable watched files as an incomplete snapshot that is retried without state writes, false episodes, commands or commits.**

## Performance

- **Duration:** 10 min
- **Started:** 2026-12-22T14:07:56Z (17:07:56+03:00)
- **Completed:** 2026-12-22T14:18:05Z (17:18:05+03:00)
- **Tasks:** 2
- **Files modified:** 8
- **Actual estimate-scale tokens:** 9 353 (37 411 diff chars / 4 over `7d07ee4..65aea58`, excluding `.planning`; plan estimate 45 000)
- **Measured commits:** 4 task commits in `7d07ee4..65aea58`; the SUMMARY metadata commit is the fifth commit of the plan and is not included in the measured count above

## Accomplishments

- **WR-01 fixed.** `Program.RunWatcherAsync` now creates the state directory, acquires `WatcherProcessLock.Acquire` (`FileShare.None`), and only then computes `stateExisted` and `initialState` through `Exists`/`Load`. The `using` keeps the lock through the whole loop and releases it when `Load` throws (the corrupt-state run still exits 2 and leaves `state.json` and the journal untouched). The optional `beforeLock` hook is an internal method parameter; production passes null.
- **Deterministic WR-01 regression.** `LateSecondWatcherReadsTerminalStateOnlyAfterAcquiringLock` starts the second in-process watcher through the `beforeLock` seam, pauses it before `Acquire`, lets the first watcher exhaust its one repair attempt (`repair-exhausted`, `attemptsUsed=1`), cancels the first to release the lock, then releases the second. The second reads the saved terminal state, writes only its own `watcher.started`, opens no episode, runs no steps/repair, and leaves `state.json` byte-identical. `CorruptStateFailsClosedWithoutRunningCommands` now accepts the lock file created before the failing `Load` and proves the lock is released by acquiring it again. `SecondWatcherOnSameStateDirectoryExitsAndFirstKeepsRunning` still passes.
- **WR-02 fixed in the fingerprint.** `SnapshotFingerprint.Compute` returns `SnapshotFingerprintResult(IsComplete, Fingerprint)`. Every file hashes its relative path, NUL separator, length and bytes into its own `IncrementalHash`; the shared hash receives that per-file digest only after the whole file has been read. An `IOException`, `UnauthorizedAccessException` or `NotSupportedException` (also during watched-directory enumeration or attribute inspection) aborts with `Incomplete` and a null fingerprint; no partial bytes enter the digest. The string-without-completeness contract is gone from all callers.
- **Incomplete snapshots are retried, never acted on.** The loop retries at the debounce cadence (`max(1, debounceMilliseconds)`), cancellation-aware, in all snapshot points: initial baseline (baseline and `watcher.started` are written only after the first complete snapshot), `ProcessStartupAsync`, and the quiet-window snapshot in the loop. While incomplete it does not save state, change `lastFingerprint`, open an episode or run steps. After recovery the complete snapshot is compared with the last known one, so unchanged content is ignored and changed content opens exactly one episode.
- **RepairCoordinator refuses incomplete data.** `ComputeCurrentFingerprint` and the repair points (pre-attempt current snapshot, copied worktree snapshot, snapshot after the command) use the result type. Incomplete means neither equal nor `SnapshotChanged`: `RepairCoordinator` returns `RepairOutcome.Failed` with an explicit message, runs no command, makes no commit and keeps an existing worktree path; the loop's pre-attempt check exhausts the single attempt (`repair-exhausted`, `attemptsUsed=1`) without starting a repair.
- **New tests:** `SnapshotFingerprintIsIncompleteWhenWatchedFileCannotBeRead`, `RepairCoordinatorRefusesIncompleteSnapshotWithoutRunningCommand`, `ExclusiveWatchedFileReadFailureDoesNotOpenEpisodeUntilContentChanges`, `LateSecondWatcherReadsTerminalStateOnlyAfterAcquiringLock`. The existing change-detection suite was adapted to the result type; all process tests remain serial.

### TDD evidence

- **Task 1 RED (`219cb60`):** `LateSecondWatcherReadsTerminalStateOnlyAfterAcquiringLock` failed on the old read-before-lock order at the post-release assertion: `episode.opened` count expected `1`, actual `2` (the late watcher opened a new episode from its stale initial state and repeated verification). After the fix (`355a091`) the same test passes.
- **Task 2 RED (`560c775`):** three failures for the intended assertions: (1) `SnapshotFingerprintIsIncompleteWhenWatchedFileCannotBeRead`: expected the baseline digest, actual `e3b0c442...` (empty-set digest caused by silently skipping the locked file); (2) `RepairCoordinatorRefusesIncompleteSnapshotWithoutRunningCommand`: expected `Failed`, actual `SnapshotChanged`; (3) `ExclusiveWatchedFileReadFailureDoesNotOpenEpisodeUntilContentChanges`: expected 0 `episode.opened` while the file was exclusively held, actual 1. After the fix (`65aea58`) all three pass.

## Task Commits

1. `219cb60` — test(05-01): add deterministic WR-01 lock-order race regression
2. `355a091` — fix(05-01): acquire watcher lock before reading episode state
3. `560c775` — test(05-01): add WR-02 incomplete snapshot regressions
4. `65aea58` — fix(05-01): treat unreadable watched snapshots as incomplete

**Plan metadata:** final `docs(05-01): complete WR-01/WR-02 watcher hardening plan` commit containing this SUMMARY (see `git log -1`).

## Commands and Verification

All commands were run from the repository root with pinned `C:\Users\User\.dotnet-sdk-11.0.100\dotnet.exe` (via `PATH`), `dotnet --version` = `11.0.100`:

| Command | Result |
|---|---|
| `dotnet restore FloatingWatch.slnx --locked-mode --source https://api.nuget.org/v3/index.json` | exit 0; all projects up to date; no package or lock changes |
| `dotnet build FloatingWatch.slnx --no-restore -warnaserror` (after Task 1) | exit 0; 0 warnings, 0 errors |
| `dotnet test --solution FloatingWatch.slnx --no-build --no-restore --output Detailed` (after Task 1) | exit 0; **total 151, failed 0, succeeded 151, skipped 0**, duration 2m 36s 606ms |
| `dotnet build FloatingWatch.slnx --no-restore -warnaserror` (after Task 2) | exit 0; 0 warnings, 0 errors |
| `dotnet test --solution FloatingWatch.slnx --no-build --no-restore --output Detailed` (after Task 2) | exit 0; **total 154, failed 0, succeeded 154, skipped 0**, duration 2m 39s 028ms |

Targeted runs during TDD: the WR-01 RED run was 1 failed; after the fix the race, corrupt-state and second-watcher tests were 3/3 passed. The WR-02 RED run had 2 failed and the process test was made to fail correctly after waking the watcher with a temporary watched-file touch (1 failed); after the fix `WatcherChangeDetectionTests` plus the new process test were 6/6 passed. No tests were skipped and no parallel execution was introduced.

## Files Created/Modified

- `src/FloatingWatch.Watcher/Program.cs` — internal `RunWatcherAsync(..., beforeLock)` seam; create directory → hook → lock → `Exists`/`Load` → loop; Ctrl+C wiring remains in `Main`.
- `src/FloatingWatch.Watcher/WatchScope.cs` — `SnapshotFingerprintResult`; staged per-file hashing; explicit `Incomplete` on file or enumeration read failures.
- `src/FloatingWatch.Watcher/WatcherLoop.cs` — retry with cancellation at baseline/startup/quiet snapshot points; incomplete pre-repair path becomes `repair-exhausted` attemptsUsed=1; uses result fingerprints.
- `src/FloatingWatch.Watcher/RepairCoordinator.cs` — result-aware current/comparison points; explicit `Failed` messages for incomplete snapshots; no command/commit on incomplete data.
- `tests/FloatingWatch.Tests/WatcherEpisodeStateTests.cs` — deterministic WR-01 race test; updated corrupt-state lock expectations.
- `tests/FloatingWatch.Tests/WatcherChangeDetectionTests.cs` — adapted existing fingerprint assertions; new incomplete-snapshot and repair-refusal tests.
- `tests/FloatingWatch.Tests/WatcherProcessTests.cs` — new real-watcher read-failure process test with bounded polling and a `WaitWithoutNewEpisode` helper.
- `tests/FloatingWatch.Tests/WatcherRepairTests.cs` — mechanical adaptation of the `ComputeFingerprint` helper to the new result type.

## Decisions Made

- WR-01 uses an optional per-call hook and a shared internal `RunWatcherAsync`, avoiding static test state and production environment variables.
- Incomplete snapshot results never carry a fingerprint, so equality checks cannot accidentally succeed on partial data.
- Retry cadence follows the configured debounce window; an incomplete bootstrap delays the baseline and `watcher.started` until the first complete snapshot.
- Incomplete data before a repair attempt consumes the single allowed attempt (terminal `repair-exhausted`) rather than resetting the budget or re-verifying later; incomplete data inside `RepairAsync` returns `Failed` without running the command or committing. This follows the plan's "no false new episode and no bypass of the attempt limit".
- Directory enumeration/attribute failures are also treated as an incomplete snapshot, closing the same false-change class beyond plain file opens.
- The fingerprint algorithm now hashes per-file digests; old persisted fingerprints are not migrated (one compatibility startup episode is possible, never a second attempt).

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 3 - Blocking] Adapted `WatcherRepairTests.ComputeFingerprint` to the new snapshot result contract**
- **Found during:** Task 2 GREEN implementation.
- **Issue:** The shared test helper returned `SnapshotFingerprint.Compute()` directly as a string; the plan explicitly removed that string contract, so the helper no longer compiled.
- **Fix:** Assert `IsComplete` for the seeded snapshot and return `Fingerprint!`.
- **Files modified:** `tests/FloatingWatch.Tests/WatcherRepairTests.cs`
- **Verification:** `dotnet build ... -warnaserror` exit 0; full 154/154 pass.
- **Committed in:** `65aea58`

**Total deviations:** 1 auto-fixed (blocking compile adaptation) + the test-detail note below.
**Impact on plan:** Mechanical test-helper update only; no production scope added. WR-03, WR-04, SAVE-04, RUN-01, README, Core and WPF were not touched.

## Issues Encountered

- The first version of the new process test wrote identical bytes through the exclusive `FileStream` handle, but that did not reliably wake the watcher's `FileSystemWatcher` in this environment (the test passed against the old buggy code). The test now creates and deletes a temporary watched file while `Sample.cs` is held with `FileShare.None`; the watcher then attempts a snapshot and the old code opens a false episode, while the fixed code reports it. This is a test-only adjustment; the final test still releases the file without content changes and then makes exactly one real content change.
- Fingerprint compatibility note: state written by the pre-fix watcher uses the old digest composition. A first launch on such state can treat the snapshot as changed and open one episode; the plan did not request migration, so none was added.

## User Setup Required

None.

## Next Phase Readiness

- WR-01 and WR-02 are fixed with deterministic regressions and a green full suite (154 tests), ready for the 05-02/05-03 baseline work.
- `STATE.md`, `ROADMAP.md`, `CONTEXT.md`, other plans, `docs/`, Core and WPF were not modified by this plan.
- No blockers, auth gates or user setup items.

---

*Phase: 05-vosstanovlenie-razmera-i-sravnenie-zapuskov*
*Completed: 2026-12-22*

## Self-Check: PASSED

- All 8 modified files exist on disk and the four task commits `219cb60`, `355a091`, `560c775`, `65aea58` are ancestors of HEAD.
- Full suite after Task 2: total 154, failed 0, succeeded 154, skipped 0; build `-warnaserror` 0 warnings.
- No stubs, TODO/FIXME placeholders or skipped tests were added.
- No changes to `STATE.md`, `ROADMAP.md`, `CONTEXT.md`, other plans, docs, Core or WPF; working tree contained only this SUMMARY before its final commit.
