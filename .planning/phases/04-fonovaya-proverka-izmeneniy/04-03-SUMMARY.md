---
phase: 04-fonovaya-proverka-izmeneniy
plan: '03'
subsystem: watcher
tags: [dotnet, watcher, state-persistence, atomic-write, lock, recovery, mstest]
requires:
  - phase: 04-fonovaya-proverka-izmeneniy
    provides: "04-02 strict configuration, ProcessCommand, RepairCoordinator worktree/branch repair flow and verification loop"
provides:
  - "EpisodeStateStore v1: strict state.json loading with unknown-field/version/status/attempts/root rejection and atomic temp-file + flush + Move saving"
  - "WatcherProcessLock watcher.lock (FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None) holding a single watcher per stateDirectory"
  - "WatcherLoop state transitions saved before side effects, baseline on first run, terminal same-fingerprint suppression, verifying resume and repairing terminal recovery"
  - "WatcherEpisodeStateTests (9 tests) plus EpisodeAndAttemptSurviveRestart and InterruptedRepairReportsStableFailureOnce process scenarios"
affects: [04-04, AUTO-02]
actuals:
  tokens: 14060
  tasks: 3
  commits: 2
tech-stack:
  added: []
  patterns:
    - "state.json v1 JSON object with version/root/lastFingerprint/episode and nested id/fingerprint/status/attemptsUsed/repairBranch/repairCommit"
    - "Manual Utf8JsonWriter serialization without BOM; strict JsonDocument validation before any state mutation"
    - "Unique temporary state file written with FileShare.None, Flush(flushToDisk: true), then File.Move(overwrite: true); own temp removed in finally"
    - "Program startup order: load config -> create stateDirectory -> Load state -> acquire watcher.lock -> construct loop/journal -> subscribe"
    - "State saved before episode.opened/verification, before repair.started/command, and before succeeded/repair-exhausted/verification-failed journal closes"
key-files:
  created:
    - src/FloatingWatch.Watcher/EpisodeStateStore.cs
    - tests/FloatingWatch.Tests/WatcherEpisodeStateTests.cs
  modified:
    - src/FloatingWatch.Watcher/Program.cs
    - src/FloatingWatch.Watcher/WatcherLoop.cs
    - tests/FloatingWatch.Tests/WatcherProcessTests.cs
    - tests/FloatingWatch.Tests/WatcherRepairTests.cs
key-decisions:
  - "lastFingerprint is updated with the new episode fingerprint at episode open (and again when entering repairing) so a crash during verifying/repairing can be reconciled against the same snapshot on restart"
  - "A missing state.json creates a baseline (lastFingerprint = current snapshot, episode = null) saved before watcher.started; no verification runs for the existing content"
  - "A terminal state with the matching fingerprint writes no journal events and no stderr lines on restart; a changed fingerprint opens a new episode (closing an unfinished old episode with outcome superseded)"
  - "Recovery of verifying reruns the current snapshot verification without consuming an attempt; recovery of repairing never invokes git or the repair command and closes terminal repair-exhausted with attemptsUsed=1"
  - "A lock-busy watcher prints WATCHER ALREADY RUNNING and exits 2 without touching state.json or journal.jsonl; the lock file stays on disk and the OS handle releases on normal or abnormal exit"
  - "Corrupt/foreign state is rejected before lock/journal creation and never rewritten; state write failures raise EpisodeStateException (STATE ERROR, exit 2) and delete the temporary file"
  - "For a committed repair the episode keeps status repairing with repairCommit saved during the after-repair retest; a crash there recovers conservatively to repair-exhausted without a second command"
patterns-established:
  - "Process restart tests kill the watcher tree with Process.Kill(entireProcessTree: true), relaunch on the same temp stateDirectory and wait for a new watcher.started count"
  - "Seeded state tests compute the observed fingerprint with the production WatcherConfiguration/WatchedPathFilter/SnapshotFingerprint types and write state.json directly"
requirements-completed: [AUTO-02]
coverage:
  - id: D1
    description: "EpisodeStateStore round-trips all fields, writes UTF-8 without BOM, leaves only state.json (no temp files) and loads an initial state when missing"
    requirement: "AUTO-02"
    verification:
      - kind: unit
        ref: "tests/FloatingWatch.Tests/WatcherEpisodeStateTests.cs#StateStoreRoundTripsAndWritesAtomically"
        status: pass
    human_judgment: false
  - id: D2
    description: "Unknown fields, foreign root, wrong version/status/attempts, empty id, missing fields and bad types are rejected without overwriting state; corrupt JSON is rejected"
    requirement: "AUTO-02"
    verification:
      - kind: unit
        ref: "tests/FloatingWatch.Tests/WatcherEpisodeStateTests.cs#UnknownFieldOrWrongRootIsRejected"
        status: pass
    human_judgment: false
  - id: D3
    description: "A failed state Save removes its temporary file and leaves the old state bytes intact"
    requirement: "AUTO-02"
    verification:
      - kind: unit
        ref: "tests/FloatingWatch.Tests/WatcherEpisodeStateTests.cs#StateTempFileIsCleanedUpOnWriteFailure"
        status: pass
    human_judgment: false
  - id: D4
    description: "After repair-exhausted, stopping and restarting the watcher with the same stateDirectory runs no steps and no repair command for the same fingerprint; a new external edit opens a new episode with one new attempt"
    requirement: "AUTO-02"
    verification:
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherProcessTests.cs#EpisodeAndAttemptSurviveRestart"
        status: pass
    human_judgment: false
  - id: D5
    description: "A changed snapshot while the watcher was stopped closes an unfinished old episode as superseded and opens one new episode with verification and a new attempt"
    requirement: "AUTO-02"
    verification:
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherEpisodeStateTests.cs#ChangedSnapshotWhileWatcherWasDownOpensNewEpisode"
        status: pass
    human_judgment: false
  - id: D6
    description: "Seeded succeeded or repair-exhausted state with the matching fingerprint runs no verification steps or repair command on restart"
    requirement: "AUTO-02"
    verification:
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherEpisodeStateTests.cs#TerminalStateSuppressesVerificationOnRestart"
        status: pass
    human_judgment: false
  - id: D7
    description: "Corrupt state.json exits 2 with STATE ERROR, stays byte-identical, runs no steps/commands and creates no journal or lock"
    requirement: "AUTO-02"
    verification:
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherEpisodeStateTests.cs#CorruptStateFailsClosedWithoutRunningCommands"
        status: pass
    human_judgment: false
  - id: D8
    description: "A second watcher on the same stateDirectory exits 2 with WATCHER ALREADY RUNNING without changing state/journal; the first keeps verifying; the lock is released after exit"
    requirement: "AUTO-01"
    verification:
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherEpisodeStateTests.cs#SecondWatcherOnSameStateDirectoryExitsAndFirstKeepsRunning"
        status: pass
    human_judgment: false
  - id: D9
    description: "A seeded verifying episode resumes verification without opening a new episode or spending the attempt; its failure then uses the ordinary single repair attempt"
    requirement: "AUTO-02"
    verification:
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherEpisodeStateTests.cs#InterruptedVerificationResumesWithoutSpendingAttempt"
        status: pass
    human_judgment: false
  - id: D10
    description: "A seeded repairing episode becomes terminal repair-exhausted with attemptsUsed=1, preserved branch/commit, one stderr stable-failure line, no second command and no retest"
    requirement: "AUTO-02"
    verification:
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherEpisodeStateTests.cs#InterruptedRepairBecomesTerminalWithoutSecondInvocation"
        status: pass
    human_judgment: false
  - id: D11
    description: "A terminal startup does not replay episode.closed or print another stable-failure line on same-fingerprint events"
    requirement: "AUTO-02"
    verification:
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherEpisodeStateTests.cs#TerminalStartupDoesNotRepeatClosedEvent"
        status: pass
    human_judgment: false
  - id: D12
    description: "Process-level recovery of a seeded repairing state reports the stable failure once, invokes no command, then a new external edit runs verification and exactly one new attempt"
    requirement: "AUTO-02"
    verification:
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherProcessTests.cs#InterruptedRepairReportsStableFailureOnce"
        status: pass
    human_judgment: false
  - id: D13
    description: "State transitions are persisted before side effects (verifying before episode.opened/steps, repairing with attemptsUsed=1/branch before repair.started/command, terminal status before episode.closed)"
    requirement: "AUTO-02"
    verification:
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherProcessTests.cs#EpisodeAndAttemptSurviveRestart"
        status: pass
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherProcessTests.cs#InterruptedRepairReportsStableFailureOnce"
        status: pass
    human_judgment: false
duration: 11 min
completed: 2026-12-22
status: complete
commits: 2
plan_head_before: 7e8e935a5d079d77038c71e0b08c4798d51c2080
plan_head_after: 542a506e4e577f05301aa7f31c991df3b8f1858b
---

# Phase 04 Plan 03: Устойчивое состояние эпизода и восстановление после перезапуска Summary

**Watcher атомарно хранит версию 1 состояния эпизода в state.json до каждого побочного действия, переживает перезапуск без сброса лимита, отклоняет повреждённое/чужое состояние и второй одновременный watcher, а прерванные verifying/repairing восстанавливает без второй попытки исправления.**

## Performance

- **Duration:** 11 min
- **Started:** 2026-12-22T13:49:50+03:00
- **Completed:** 2026-12-22T14:00:40+03:00
- **Tasks:** 3
- **Files changed:** 6 (2 created, 4 modified)
- **Actual estimate-scale tokens:** 14 060 (56 238 added chars / 4 over `7e8e935..542a506`; plan estimate 45 000)

## Accomplishments

- `EpisodeStateStore.cs`:
  - Version 1 state model: top-level `version`, `root`, `lastFingerprint`, `episode`; episode fields `id`, `fingerprint`, `status`, `attemptsUsed`, `repairBranch`, `repairCommit`.
  - Statuses: `verifying`, `repairing`, `succeeded`, `repair-exhausted`, `verification-failed`.
  - Missing file → initial state without an episode; existing file parsed strictly via `JsonDocument`: unknown fields at state/episode level, unsupported version, wrong root (normalized comparison), invalid status, attemptsUsed not 0/1, empty id/fingerprint, missing required fields and wrong types all raise `EpisodeStateException`.
  - `Save` writes a unique `.state-<guid>.tmp` next to `state.json` (UTF-8 without BOM, `Flush(flushToDisk: true)`, `FileShare.None`), closes it, then `File.Move(temp, statePath, overwrite: true)`; the `finally` deletes only its own temp file. Failures raise `EpisodeStateException` (STATE ERROR) and leave previous state bytes intact.
  - `WatcherProcessLock.Acquire` opens `<stateDirectory>/watcher.lock` with `FileMode.OpenOrCreate`, `FileAccess.ReadWrite`, `FileShare.None`; an IO failure throws `WatcherAlreadyRunningException`. The lock file remains on disk and the OS releases the handle on normal or abnormal exit.
- `Program.cs` startup order: parse CLI → load/validate configuration → ensure state directory exists → create `EpisodeStateStore` → load state strictly → acquire `watcher.lock` → construct `WatcherLoop` (which creates the journal) → subscribe on Run. On `EpisodeStateException` prints `STATE ERROR: <text>` and returns 2; on lock contention prints `WATCHER ALREADY RUNNING` and returns 2; corrupt state never reaches journal creation, lock creation, steps or repair.
- `WatcherLoop.cs`:
  - First run with no state file: computes the current fingerprint, saves the baseline (`lastFingerprint = baseline`, `episode = null`) before `watcher.started` and without verification.
  - New fingerprint: saves episode `verifying`, `attemptsUsed = 0` before `episode.opened` and before any verification step.
  - Initial verification failure with `repair.command`: saves `repairing`, `attemptsUsed = 1`, `repairBranch = branch`, `repairCommit = null` before `repair.started` and before the command; after a committed repair saves `repairCommit`; after success saves `succeeded`; retest failure or git failure saves `repair-exhausted`; failure without `repair.command` saves `verification-failed`.
  - Terminal statuses (`succeeded`, `repair-exhausted`, `verification-failed`) persisted before `episode.closed`.
  - Restart rules: same `lastFingerprint` + terminal status → no verification/command and no repeated `episode.closed`/stderr; same fingerprint + `verifying` → resume the existing episode verification without opening a new episode or spending an attempt (failure then gets the ordinary single repair attempt); same fingerprint + `repairing` → save `repair-exhausted` with `attemptsUsed = 1`, preserving `repairBranch`/`repairCommit`, write `episode.closed` with outcome `repair-exhausted` and one stderr `REPAIR EXHAUSTED …` line, never invoke the coordinator/command; changed fingerprint while stopped → close an unfinished old episode with outcome `superseded`, then open and verify a new episode with a fresh attempt.
  - `lastFingerprint` is updated at episode open (and when entering repairing) so crash reconciliation compares against the correct snapshot; terminal close leaves it at the episode fingerprint.
- Journal now includes state-independent events as before; state file, journal and lock are already excluded from the observation fingerprint by the existing `WatchedPathFilter`/`stateDirectory` exclusion.

## Task Commits

Because all three tasks share the same production files (`EpisodeStateStore.cs`, `WatcherLoop.cs`, `Program.cs`) and the same test files, the plan was delivered as one test commit and one implementation commit containing all three tasks:

1. `61b5c6c` — test(04-03): add episode state, lock and recovery tests
2. `542a506` — feat(04-03): persist episode state, recover interrupted work and enforce watcher lock

**Plan metadata:** final `docs(04-03): complete persistent state and recovery plan` commit containing this SUMMARY (see `git log -1`).

### TDD notes

- The task files overlap, so separate per-task test/feat pairs were not created; tests and implementation are split into one `test(04-03)` commit followed by one `feat(04-03)` commit.
- No separate failing RED run was recorded: the implementation was developed in the same pass and the first full run had 141/142 passing; the single failure was a test-side file-sharing read of the live journal (`File.ReadAllBytes` while the watcher holds `FileShare.ReadWrite`), fixed by reading with `FileShare.ReadWrite | FileShare.Delete`. The final run is fully green.

## Files Created/Modified

- `src/FloatingWatch.Watcher/EpisodeStateStore.cs` — state models, statuses, strict Load, atomic Save, `EpisodeStateException`, `WatcherProcessLock`, `WatcherAlreadyRunningException`.
- `src/FloatingWatch.Watcher/WatcherLoop.cs` — persisted state transitions, startup reconciliation (baseline/verifying/repairing/terminal), superseded handling, all existing repair behavior retained.
- `src/FloatingWatch.Watcher/Program.cs` — `STATE ERROR` / `WATCHER ALREADY RUNNING` handling, state load and lock acquisition before loop/journal/subscription.
- `tests/FloatingWatch.Tests/WatcherEpisodeStateTests.cs` — 9 tests: 3 state-store units + 6 process scenarios (including second watcher lock and interrupted states).
- `tests/FloatingWatch.Tests/WatcherProcessTests.cs` — `EpisodeAndAttemptSurviveRestart`, `InterruptedRepairReportsStableFailureOnce`, line-count helper.
- `tests/FloatingWatch.Tests/WatcherRepairTests.cs` — helper enhancements only: stop/restart, shared-byte reads, `SeedState`/`ComputeFingerprint`, secondary watcher process handle.

## Commands and Verification

All run from the repository root with `C:\Users\User\.dotnet-sdk-11.0.100\dotnet.exe`:

```text
dotnet --version
  -> 11.0.100
dotnet restore FloatingWatch.slnx --locked-mode --source https://api.nuget.org/v3/index.json
  -> All projects are up-to-date for restore. (success)
dotnet build FloatingWatch.slnx --no-restore -warnaserror
  -> Build succeeded. 0 Warning(s), 0 Error(s)
dotnet test --solution FloatingWatch.slnx --no-build --no-restore --output Detailed
  -> total: 142, failed: 0, succeeded: 142, skipped: 0, duration: 2m 00s 054ms
```

Final watcher state test results (all passed):

| Test | Time |
|---|---|
| `WatcherEpisodeStateTests.StateStoreRoundTripsAndWritesAtomically` | 39 ms |
| `WatcherEpisodeStateTests.UnknownFieldOrWrongRootIsRejected` | 90 ms |
| `WatcherEpisodeStateTests.StateTempFileIsCleanedUpOnWriteFailure` | 16 ms |
| `WatcherEpisodeStateTests.ChangedSnapshotWhileWatcherWasDownOpensNewEpisode` | 3 s 634 ms |
| `WatcherEpisodeStateTests.TerminalStateSuppressesVerificationOnRestart` | 7 s 843 ms |
| `WatcherEpisodeStateTests.CorruptStateFailsClosedWithoutRunningCommands` | 2 s 723 ms |
| `WatcherEpisodeStateTests.SecondWatcherOnSameStateDirectoryExitsAndFirstKeepsRunning` | 4 s 131 ms |
| `WatcherEpisodeStateTests.InterruptedVerificationResumesWithoutSpendingAttempt` | 3 s 660 ms |
| `WatcherEpisodeStateTests.InterruptedRepairBecomesTerminalWithoutSecondInvocation` | 3 s 916 ms |
| `WatcherEpisodeStateTests.TerminalStartupDoesNotRepeatClosedEvent` | 4 s 069 ms |
| `WatcherProcessTests.EpisodeAndAttemptSurviveRestart` | 6 s 704 ms |
| `WatcherProcessTests.InterruptedRepairReportsStableFailureOnce` | 4 s 059 ms |

All 130 prior tests (04-01/04-02 configuration, repair, process, clock, settings and window/STA tests) also passed; 0 skipped. No package or lock-file changes.

## State Examples

`state.json` after a committed repair that succeeded (fields as written by the process scenarios):

```json
{
  "version": 1,
  "root": "C:\\Users\\User\\AppData\\Local\\Temp\\FloatingWatch-WatcherRepairTests\\<scenario>",
  "lastFingerprint": "<64-hex sha256 of watched content>",
  "episode": {
    "id": "<12-hex episodeId>",
    "fingerprint": "<64-hex sha256 of watched content>",
    "status": "succeeded",
    "attemptsUsed": 1,
    "repairBranch": "fix/auto-<UTC yyyyMMdd-HHmmss>-<episodeId>",
    "repairCommit": "<40-hex repair commit SHA>"
  }
}
```

Other written transitions:

- New fingerprint: `status: "verifying"`, `attemptsUsed: 0`, `repairBranch: null`, `repairCommit: null`, saved before `episode.opened`.
- Before repair command: `status: "repairing"`, `attemptsUsed: 1`, `repairBranch: "fix/auto-…-<id>"`, `repairCommit: null`, saved before `repair.started`.
- After committed repair: `repairCommit` filled while status stays `repairing` during the after-repair retest.
- No repair command + failed verification: `status: "verification-failed"`, `attemptsUsed: 0`.
- Retest failure/git setup failure: `status: "repair-exhausted"`, `attemptsUsed: 1`.
- Interrupted `repairing` recovery: `status: "repair-exhausted"`, `attemptsUsed: 1`, existing `repairBranch`/`repairCommit` preserved.
- Missing state file: baseline `lastFingerprint` saved with `episode: null` before `watcher.started`; no steps run.

## Restart and Lock Scenarios

- `EpisodeAndAttemptSurviveRestart`: first edit → `repair-exhausted`, one command call, 6 step markers; kill + relaunch on the same stateDirectory, same-bytes touch and 1.3 s pause → no new markers, no new command, no new verification/closed events; new edit → new episodeId, verification completed twice, exactly one new command call and 6 new markers; main HEAD/branch unchanged.
- `SecondWatcherOnSameStateDirectoryExitsAndFirstKeepsRunning`: second process exits 2 with `WATCHER ALREADY RUNNING`; state.json and journal.jsonl byte-identical before/after the attempt; first watcher verifies the next edit and appends to the journal; after stopping the first watcher a new watcher starts successfully.
- `CorruptStateFailsClosedWithoutRunningCommands`: exit code 2, stderr contains `STATE ERROR:`, corrupt bytes unchanged, no markers, no repair invocations, no journal created, no lock created.
- `InterruptedRepairReportsStableFailureOnce`: seeded `repairing`/`attemptsUsed=1` with branch+commit → no command invocation, no verification, exactly one `episode.closed` `repair-exhausted`, exactly one `REPAIR EXHAUSTED` stderr line, state keeps branch/commit; next external edit verifies and invokes exactly one new repair attempt (succeeds with the fix stub).
- `InterruptedVerificationResumesWithoutSpendingAttempt`: seeded `verifying`/`attemptsUsed=0` → resumption runs `initial` verification (fails), then one repair (branch contains seeded episode id), after-repair passes, `episode.closed` `succeeded` `attemptsUsed=1`; no new `episode.opened`.
- `TerminalStateSuppressesVerificationOnRestart` / `TerminalStartupDoesNotRepeatClosedEvent`: same-fingerprint touches produce no steps, no command, no episode events, no stderr and unchanged state bytes.

## Decisions Made

- Baseline state is persisted before `watcher.started` so tests/clients waiting for startup can edit the file without racing the first fingerprint.
- Startup recovery runs after `watcher.started` is journaled and after subscription; active verifying/repairing reconciliation happens before the normal debounced loop.
- Recovery of `repairing` never calls git or the repair command; it terminalizes conservatively with one notification. Recovery of `verifying` reruns only verification and keeps `attemptsUsed` unchanged (a subsequent failure can still spend the ordinary single attempt when attemptsUsed is 0).
- Lock acquisition happens after state load succeeds; corrupt state therefore creates neither journal nor lock. A missing state file is rebound to the configured root before saving.
- Lock file is not deleted on exit (deleting could race a new acquirer); releasing the exclusive FileStream handle makes the next start succeed.

## Deviations from Plan

### Process deviations

1. **Combined commits because tasks share files.** Tasks 1–3 modify the same production and test files, so separate per-task test/feat commits were not produced; `61b5c6c` holds all 04-03 tests and `542a506` holds all 04-03 implementation. No code content differs from the plan.
2. **No separate RED run recorded.** Tests and implementation were developed in one pass; the first full run was 141/142 with only a test-side live-journal read failure, fixed and re-run to 142/142. Final verification is fully green.
3. **State temp-file failure test mechanism.** `StateTempFileIsCleanedUpOnWriteFailure` forces the write failure by holding `state.json` with `FileShare.Read` so the final `File.Move(overwrite: true)` fails, then asserts only `state.json` remains and its bytes are unchanged (written to be deterministic on Windows rather than relying on directory ACLs).

### Auto-fixed Issues

- Test helper fix: replaced `File.ReadAllBytes(journal.jsonl)` with a shared read (`FileShare.ReadWrite | FileShare.Delete`) because the live watcher holds the journal open; no production change.

---

**Total deviations:** 3 process/test-only deviations
**Impact on plan:** None on production behavior, scope, dependencies or acceptance criteria.

## Issues Encountered

- One test-side sharing violation when reading the live journal (fixed as above).
- No unresolved blockers, auth gates or user setup.

## User Setup Required

None — pinned SDK 11.0.100 and git are available in the environment.

## Next Phase Readiness

- `state.json`, `journal.jsonl`, `watcher.lock`, restart/recovery behavior and the single-watcher lock are ready for 04-04 (test summary classification, docs, publish/smoke).
- All previous behavior (repair worktree/branch isolation, command edge cases, configuration strictness) remains covered: 142/142 tests pass.

## Self-Check: PASSED

- Created/modified files verified on disk, including this SUMMARY.
- Commits `61b5c6c` and `542a506` verified as ancestors of HEAD.
- No stub/TODO/FIXME markers found in the watcher source.
- `STATE.md`, `ROADMAP.md`, `CONTEXT.md`, prior SUMMARYs and other plans were not modified; no lingering watcher processes or extra git worktrees remain.
