---
phase: 04-fonovaya-proverka-izmeneniy
plan: '02'
subsystem: watcher
tags: [dotnet, watcher, configuration, sdk-probe, git-worktree, repair, mstest]
requires:
  - phase: 04-fonovaya-proverka-izmeneniy
    provides: "04-01 watcher process, WatchScope filter/fingerprint/debouncer, WatcherLoop verification loop and journal"
provides:
  - "Strict WatcherConfiguration loader (unknown-field and escaping-path rejection) with injectable SDK 11.0.100 probe and tracked watcher.json"
  - "ProcessCommand runner with ArgumentList, environment overlay, timeout process-tree kill and bounded stdout/stderr tails"
  - "RepairCoordinator creating fix/auto-<UTC>-<episodeId> branch and stateDirectory/repair/<episodeId> worktree, copying the observed snapshot, writing the failure report, running the external command and committing only in that worktree"
  - "One-attempt repair flow in WatcherLoop: repair.started/repair.finished, after-repair verification, succeeded or repair-exhausted, terminal same-fingerprint suppression, new episode only for a new external edit"
  - "WatcherConfigurationTests, WatcherRepairTests (9 process scenarios) and the process-level repair retrigger scenario"
affects: [04-03, 04-04, AUTO-01, AUTO-02]
actuals:
  tokens: 30298
  tasks: 3
  commits: 5
tech-stack:
  added: []
  patterns:
    - "Strict JsonDocument validation of known fields/types with all paths resolved relative to the configuration file directory"
    - "Async SDK probe injected as a delegate so tests need no fake executable"
    - "ProcessCommand result record (Started, ExitCode, TimedOut, DurationMs, stdout, stderr) shared by verification, git and repair"
    - "Isolated git worktree under stateDirectory for repair; main working tree is never written by git"
    - "Repair no-change is decided by comparing the worktree fingerprint after the command with the failed snapshot"
key-files:
  created:
    - src/FloatingWatch.Watcher/WatcherConfiguration.cs
    - src/FloatingWatch.Watcher/ProcessCommand.cs
    - src/FloatingWatch.Watcher/RepairCoordinator.cs
    - watcher.json
    - tests/FloatingWatch.Tests/WatcherConfigurationTests.cs
    - tests/FloatingWatch.Tests/WatcherRepairTests.cs
  modified:
    - src/FloatingWatch.Watcher/Program.cs
    - src/FloatingWatch.Watcher/WatcherLoop.cs
    - tests/FloatingWatch.Tests/WatcherProcessTests.cs
key-decisions:
  - "WatcherConfiguration.LoadAsync rejects unknown fields recursively, absolute paths and any '..' segment in watch/stateDirectory, and requires the normalized paths to stay inside root"
  - "Only an empty verification.steps list triggers the injected SDK probe; explicit steps are used verbatim and never probe or run dotnet --version"
  - "WatcherLoop writes attemptsUsed=1 for every repair attempt (committed or failed) and attemptsUsed=0 for verification-failed/succeeded without repair; repair-exhausted is terminal for the fingerprint"
  - "No-change is detected by the observed-content fingerprint, not only by git diff against HEAD, because copied uncommitted external edits legitimately differ from the base commit"
  - "Repair success keeps the fix/auto branch and removes only the worktree after the retest; failed git setup leaves no worktree/branch and reports repair.finished=failed, then repair-exhausted"
  - "All git tests run only in temporary repositories under %TEMP% with local user.name/user.email, core.autocrlf=false and commit.gpgsign=false"
patterns-established:
  - "Repair scenario helper: temp git repo committed with stub scripts, marker/report paths embedded absolutely so retests in the worktree still find them"
  - "Assertions compare main HEAD, checked-out branch, git status --porcelain and src/Sample.cs bytes before/after every repair scenario"
requirements-completed: [AUTO-02, AUTO-01]
coverage:
  - id: D1
    description: "Tracked watcher.json with a fake 11.0.100 probe synthesizes exactly restore, build, test with the locked arguments"
    requirement: "AUTO-01"
    verification:
      - kind: unit
        ref: "tests/FloatingWatch.Tests/WatcherConfigurationTests.cs#DefaultConfigSynthesizesLockedRestoreBuildAndTest"
        status: pass
    human_judgment: false
  - id: D2
    description: "Explicit verification steps are used verbatim without probing the SDK"
    requirement: "AUTO-01"
    verification:
      - kind: unit
        ref: "tests/FloatingWatch.Tests/WatcherConfigurationTests.cs#ExplicitStepsAreUsedWithoutSdkProbe"
        status: pass
    human_judgment: false
  - id: D3
    description: "Absolute paths, '..', escaping watch/stateDirectory and unknown fields are rejected"
    requirement: "AUTO-01"
    verification:
      - kind: unit
        ref: "tests/FloatingWatch.Tests/WatcherConfigurationTests.cs#ConfigurationRejectsEscapingPathsAndUnknownFields"
        status: pass
    human_judgment: false
  - id: D4
    description: "SDK other than 11.0.100 prints CONFIGURATION ERROR, exits 2 and creates no state or steps"
    requirement: "AUTO-01"
    verification:
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherConfigurationTests.cs#SdkOtherThan1100100BlocksStartupWithoutRunningSteps"
        status: pass
    human_judgment: false
  - id: D5
    description: "Debounce and verification/step/repair timeout ranges are validated"
    requirement: "AUTO-01"
    verification:
      - kind: unit
        ref: "tests/FloatingWatch.Tests/WatcherConfigurationTests.cs#DebounceRangeAndTimeoutRangeAreValidated"
        status: pass
    human_judgment: false
  - id: D6
    description: "A failed initial verification runs one external repair command in a separate worktree, commits to fix/auto-... only, retests in the worktree and succeeds while main/HEAD/status/bytes stay unchanged"
    requirement: "AUTO-02"
    verification:
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherRepairTests.cs#FailedVerificationRepairsInSeparateBranchAndRetestSucceeds"
        status: pass
    human_judgment: false
  - id: D7
    description: "Persistent retest failure stops with repair-exhausted and same-bytes repeats do not verify or call repair again"
    requirement: "AUTO-02"
    verification:
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherRepairTests.cs#PersistentFailureStopsAfterSingleRepairAttempt"
        status: pass
    human_judgment: false
  - id: D8
    description: "Only a new external edit opens a new episode with a fresh one-attempt budget"
    requirement: "AUTO-02"
    verification:
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherRepairTests.cs#NewExternalEditOpensNewEpisodeWithOneAttempt"
        status: pass
    human_judgment: false
  - id: D9
    description: "Edits made by the repair command inside the worktree do not open an episode or reset the budget"
    requirement: "AUTO-02"
    verification:
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherRepairTests.cs#OwnRepairEditsDoNotOpenEpisodeOrResetBudget"
        status: pass
    human_judgment: false
  - id: D10
    description: "Without repair.command a failed verification closes as verification-failed with attemptsUsed=0 and repeats are suppressed"
    requirement: "AUTO-02"
    verification:
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherRepairTests.cs#VerificationFailureWithoutRepairClosesWithZeroAttempts"
        status: pass
    human_judgment: false
  - id: D11
    description: "A non-zero repair command exit still commits its changes and proceeds to the successful retest"
    requirement: "AUTO-02"
    verification:
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherRepairTests.cs#RepairCommandNonZeroExitWithFixStillCommitsAndRetests"
        status: pass
    human_judgment: false
  - id: D12
    description: "A repair command without changes leaves no branch or commit, removes the worktree and still retests, ending repair-exhausted"
    requirement: "AUTO-02"
    verification:
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherRepairTests.cs#RepairCommandWithoutChangesLeavesNoBranchOrCommitButRetests"
        status: pass
    human_judgment: false
  - id: D13
    description: "Repair timeout kills the process tree (ticker stops), commits partial fix, retests and marks timedOut=true"
    requirement: "AUTO-02"
    verification:
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherRepairTests.cs#RepairCommandTimeoutKillsProcessTreeAndConsumesAttempt"
        status: pass
    human_judgment: false
  - id: D14
    description: "Git setup failure reports repair.finished=failed, spends the attempt, runs no repair command or retest and does not touch the main tree"
    requirement: "AUTO-02"
    verification:
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherRepairTests.cs#GitSetupFailureIsReportedWithoutTouchingMainTree"
        status: pass
    human_judgment: false
  - id: D15
    description: "Process-level repair exhaustion does not retrigger and one new external edit opens exactly one new episode/attempt"
    requirement: "AUTO-02"
    verification:
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherProcessTests.cs#RepairWorktreeDoesNotRetriggerAndNewExternalEditOpensNewEpisode"
        status: pass
    human_judgment: false
duration: 9 min
completed: 2026-12-22
status: complete
commits: 5
plan_head_before: b3064086993ea394b3c3d5f78ddd6d5f68d290d5
plan_head_after: 65cdf2ab1c3e90a6e0f25fc5c64ae8caf55de1fb
---

# Phase 04 Plan 02: Изолированное автоисправление в отдельной ветке Summary

**Watcher строго проверяет конфигурацию и SDK 11.0.100, а после сбоя проверки один раз запускает внешнюю команду в отдельном git worktree, коммитит результат только в ветку fix/auto-… и повторяет проверку там же, не меняя main и основное рабочее дерево.**

## Performance

- **Duration:** 9 min
- **Started:** 2026-12-22T13:40:24+03:00
- **Completed:** 2026-12-22T13:49:30+03:00
- **Tasks:** 3
- **Files changed:** 9 (6 created, 3 modified)
- **Actual estimate-scale tokens:** 30 298 (121 194 added chars / 4 over `b306408..65cdf2a`; plan estimate 60 000)

## Accomplishments

- `WatcherConfiguration.cs`: strict `JsonDocument` loader with recursive unknown-field rejection, type/range validation, paths resolved relative to the configuration directory, `..`/absolute/escaping rejection for `watch` and `stateDirectory`, canonical `root`, default excludes, and `repair` validation (`command` null or non-empty, string arguments, 1..3600 timeout). Empty `verification.steps` resolves `dotnet` (`verification.dotnetPath` → `FLOATINGWATCH_DOTNET` → `%USERPROFILE%\.dotnet-sdk-11.0.100\dotnet.exe` → PATH), runs `--version` in the root with a 60 s timeout through an injectable probe, requires exit 0 and trimmed output `11.0.100`, then synthesizes exactly:
  - restore: `restore FloatingWatch.slnx --locked-mode --source https://api.nuget.org/v3/index.json`
  - build: `build FloatingWatch.slnx --no-restore -warnaserror`
  - test: `test --solution FloatingWatch.slnx --no-build --no-restore --output Detailed`
  Non-empty explicit steps are used verbatim with no probe.
- Tracked [`watcher.json`](watcher.json) at the repo root carries the default v1 configuration (`root .`, watch src/tests/FloatingWatch.slnx/global.json, default excludes, debounce 1500, stateDirectory artifacts/watcher, empty steps, repair.command null).
- `Program.cs` now only parses `watch [--config <path>]`, loads configuration before subscribing to events, creates the loop and waits for cancellation. Configuration failures print `CONFIGURATION ERROR: <text>` to stderr and return exit code 2.
- `ProcessCommand.cs`: single async runner for verification steps, git and repair. Uses `UseShellExecute=false`, `ArgumentList`, redirected stdout/stderr, environment overlay, timeout with `Kill(entireProcessTree: true)`, cancellation tree kill, bounded 8192-char stdout/stderr tails and `Started=false` for a missing executable.
- `RepairCoordinator.cs`: recomputes the observed fingerprint before an attempt (SnapshotChanged without spending an attempt), resolves `fix/auto-<UTC yyyyMMdd-HHmmss>-<episodeId>` via `git check-ref-format --branch` with collision suffix, bases on `git rev-parse HEAD`, creates `stateDirectory/repair/<episodeId>` with `git worktree add --no-track -b <branch> <path> <baseSha>`, copies the observed snapshot (untracked included, excluded dirs/state omitted, missing observed files removed), verifies the copied fingerprint equals the failed one, writes `stateDirectory/reports/<episodeId>.txt` (id, fingerprint, failed step, codes/timeouts, bounded stdout/stderr tails), invokes the external command with cwd=worktree and the four `FLOATINGWATCH_*` variables, stages with `git add -A`, commits `fix(auto): <episodeId> <failedStep>` only inside the worktree, and returns Committed/NoChange/Failed/SnapshotChanged.
- `WatcherLoop.cs`: after a failed initial verification with `repair.command` writes `repair.started`, calls the coordinator, writes `repair.finished` (outcome committed/no-change/failed, branch, commit, exitCode, timedOut, message), retests the same steps with cwd = worktree (or root for no-change) and writes `verification.completed` with `check=after-repair`. Success → `episode.closed` `succeeded` attemptsUsed=1; retest failure or git failure → `episode.closed` `repair-exhausted` attemptsUsed=1 plus one stderr line `REPAIR EXHAUSTED episode=<id> branch=<branch> step=<kind>`. The worktree is removed after the retest; the branch stays for review. Failed git setup leaves no worktree/branch and no retest. Same-fingerprint repeats never reopen a terminal episode; a new external edit opens a new episode with a fresh one-attempt budget. No repair command → previous `verification-failed` attemptsUsed=0 behavior.

## Task Commits

1. **Task 1 tests:** `c77857c` — test(04-02): add watcher configuration and SDK tests
2. **Task 1 implementation:** `ba86c9b` — feat(04-02): add strict watcher configuration and SDK 11.0.100 probe
3. **Task 2 test:** `5ddee76` — test(04-02): add failing repair worktree process scenario
4. **Task 2 implementation:** `27f5c82` — feat(04-02): repair failed verification in isolated git worktree
5. **Task 3 tests:** `65cdf2a` — test(04-02): cover repair limits and command edge outcomes

**Plan metadata:** final `docs(04-02): complete isolated repair plan` commit containing this SUMMARY (see `git log -1`).

### TDD notes

- Test and implementation changes are split into separate `test(...)` and `feat(...)` commits per task.
- No separate failing RED run was captured for Tasks 1–2: the implementation was developed in the same working pass, so the first executed run of the new configuration and repair tests was green (after the repair test helper's `.gitignore` was corrected to ignore its marker files). Task 3 added tests only and needed no additional production changes because the Task 2 loop/coordinator already enforced the one-attempt, terminal-fingerprint and edge-outcome behavior; all eight new tests passed immediately.
- Final executed evidence: locked restore, `-warnaserror` build and full `dotnet test` with 130/130 passing.

## Files Created/Modified

- `src/FloatingWatch.Watcher/WatcherConfiguration.cs` — strict loader, models, injectable SDK probe and synthesized steps.
- `src/FloatingWatch.Watcher/ProcessCommand.cs` — process runner result/record and bounded tails.
- `src/FloatingWatch.Watcher/RepairCoordinator.cs` — worktree/branch/snapshot/report/command/commit/cleanup coordinator.
- `src/FloatingWatch.Watcher/Program.cs` — slim CLI, config loading and error prefix/exit codes.
- `src/FloatingWatch.Watcher/WatcherLoop.cs` — repair flow, after-repair retest, attemptsUsed/outcomes, ProcessCommand-based step execution, journal fields `started`, `stdoutTail`, `stderrTail` added to step entries.
- `watcher.json` — tracked default configuration.
- `tests/FloatingWatch.Tests/WatcherConfigurationTests.cs` — 5 configuration/SDK tests.
- `tests/FloatingWatch.Tests/WatcherRepairTests.cs` — repaired process scenario plus `WatcherRepairScenario` helper shared with the new process test; 9 test methods total.
- `tests/FloatingWatch.Tests/WatcherProcessTests.cs` — added `RepairWorktreeDoesNotRetriggerAndNewExternalEditOpensNewEpisode`.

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
  -> total: 130, failed: 0, succeeded: 130, skipped: 0, duration: 1m 19s 060ms
```

Final watcher test results (all passed):

| Test | Time |
|---|---|
| `WatcherConfigurationTests.DefaultConfigSynthesizesLockedRestoreBuildAndTest` | 5 ms |
| `WatcherConfigurationTests.ExplicitStepsAreUsedWithoutSdkProbe` | 13 ms |
| `WatcherConfigurationTests.ConfigurationRejectsEscapingPathsAndUnknownFields` | 64 ms |
| `WatcherConfigurationTests.SdkOtherThan1100100BlocksStartupWithoutRunningSteps` | 161 ms |
| `WatcherConfigurationTests.DebounceRangeAndTimeoutRangeAreValidated` | 13 ms |
| `WatcherRepairTests.FailedVerificationRepairsInSeparateBranchAndRetestSucceeds` | 4 s 404 ms |
| `WatcherRepairTests.PersistentFailureStopsAfterSingleRepairAttempt` | 5 s 294 ms |
| `WatcherRepairTests.NewExternalEditOpensNewEpisodeWithOneAttempt` | 5 s 947 ms |
| `WatcherRepairTests.OwnRepairEditsDoNotOpenEpisodeOrResetBudget` | 5 s 595 ms |
| `WatcherRepairTests.VerificationFailureWithoutRepairClosesWithZeroAttempts` | 4 s 628 ms |
| `WatcherRepairTests.RepairCommandNonZeroExitWithFixStillCommitsAndRetests` | 4 s 037 ms |
| `WatcherRepairTests.RepairCommandWithoutChangesLeavesNoBranchOrCommitButRetests` | 5 s 118 ms |
| `WatcherRepairTests.RepairCommandTimeoutKillsProcessTreeAndConsumesAttempt` | 9 s 075 ms |
| `WatcherRepairTests.GitSetupFailureIsReportedWithoutTouchingMainTree` | 1 s 885 ms |
| `WatcherProcessTests.RepairWorktreeDoesNotRetriggerAndNewExternalEditOpensNewEpisode` | 6 s 402 ms |

All 115 prior tests (04-01 watcher tests, clock, settings, window/STA tests) also passed; 0 skipped. No `packages.lock.json` change was needed.

## Journal / Branch Examples (from process scenarios)

Branch name shape verified by the scenarios:

```text
fix/auto-20261222-104250-<12-hex-episodeId>
fix(auto): <episodeId> test      # commit subject on the repair branch only
```

Representative journal field shapes (values from the scenarios' assertions):

```jsonl
{"event":"repair.started","at":"<UTC ISO>","episodeId":"<id>","branch":"fix/auto-<UTC>-<id>","worktree":"<root>/artifacts/watcher/repair/<id>","timeoutSeconds":30}
{"event":"repair.finished","at":"<UTC ISO>","episodeId":"<id>","outcome":"committed","branch":"fix/auto-<UTC>-<id>","commit":"<40-hex sha>","exitCode":0,"timedOut":false,"message":"Committed repair to branch fix/auto-<UTC>-<id>."}
{"event":"verification.completed","at":"<UTC ISO>","episodeId":"<id>","check":"after-repair","passed":true,"failedStep":null,"steps":[{"kind":"restore","started":true,"exitCode":0,"timedOut":false,"durationMs":41,"outputTail":"","stdoutTail":"","stderrTail":""}]}
{"event":"episode.closed","at":"<UTC ISO>","episodeId":"<id>","outcome":"succeeded","attemptsUsed":1,"message":"Verification passed after repair."}
```

For persistent failure: `repair.finished.outcome=committed` (or `no-change`/`failed`), `verification.completed` `check=after-repair` `passed=false` `failedStep=test`, `episode.closed` `outcome=repair-exhausted` `attemptsUsed=1`, stderr line `REPAIR EXHAUSTED episode=<id> branch=<branch> step=test`. No-change: `repair.finished.outcome=no-change`, `commit:null`, no branch/worktree remains, retest still runs. Timeout: `repair.finished.outcome=committed`, `timedOut:true`, partial fix committed, retest succeeds. Git setup failure: `repair.finished.outcome=failed`, attempt used, no command/retest, `episode.closed` `repair-exhausted`.

## Main Tree Invariance Evidence

Every repair scenario asserted before/after equality on the temporary repository for: `git rev-parse main`/`HEAD`, `git branch --show-current` (`main`), `git status --porcelain`, and the bytes/text of `src/Sample.cs` in the main working tree. The repair commit exists only on the `fix/auto-…` branch (`git rev-list --count main..<branch>` = 1, `git merge-base --is-ancestor <branch> main` exit 1) and `git worktree list` contains only the main worktree after cleanup. No test uses the FloatingWatch worktree as the watcher root or runs real `dotnet build`/`dotnet test` from stubs.

## Decisions Made

- Strict config and SDK probing happen during `WatcherConfiguration.LoadAsync` before `WatcherLoop` is even constructed, so invalid config never creates a journal/state directory or subscribes to events.
- Explicit `verification.steps` bypass the SDK probe entirely; only synthesized default steps require exactly `11.0.100`.
- Repair command non-zero exit and timeout are recorded (exitCode/timedOut) but do not abort commit + retest, per D-01.
- `attemptsUsed` is 1 for all repair outcomes and 0 for verification-failed/succeeded without repair; `repair-exhausted` is terminal for the fingerprint.
- The failure report and journal are written under `stateDirectory`; worktree and repair reports are excluded from observation by the existing stateDirectory exclusion in `WatchedPathFilter`.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 1 - Bug] No-change detected by observed fingerprint instead of only `git diff --cached --quiet`**
- **Found during:** Task 2 implementation/design
- **Issue:** the main working tree may hold uncommitted external edits at trigger time. Copying them into the worktree makes them differ from the base commit even when the repair command changes nothing, so a literal `git add -A` + `git diff --cached --quiet` check would report a change and commit the untouched snapshot as a repair.
- **Fix:** after `git add -A`, compare the worktree observed-content fingerprint with the failed snapshot; equality → `no-change`, remove worktree and empty branch, retest in the main root (same snapshot). When content changed, still run `git add -A` and `git diff --cached --quiet` before committing; a quiet diff also falls back to no-change cleanup. `repair.finished.outcome` vocabulary is unchanged.
- **Files modified:** `src/FloatingWatch.Watcher/RepairCoordinator.cs`
- **Verification:** `RepairCommandWithoutChangesLeavesNoBranchOrCommitButRetests` passes (no branch/commit, retest still ran, repair-exhausted); the success scenario still commits only its fix branch.
- **Committed in:** `27f5c82` (Task 2 GREEN)

**2. [Rule 3 - Blocking] Test-only async exception assertion helper**
- **Found during:** Task 1 tests
- **Issue:** MSTest 4.5 in this repository does not expose `Assert.ThrowsExceptionAsync`.
- **Fix:** added a local `AssertThrowsAsync<T>` helper in `WatcherConfigurationTests.cs`.
- **Files modified:** `tests/FloatingWatch.Tests/WatcherConfigurationTests.cs`
- **Verification:** tests build and pass.
- **Committed in:** `c77857c` (Task 1 tests)

---

**Total deviations:** 2 auto-fixed (1 bug/correctness, 1 blocking test helper)
**Impact on plan:** No scope creep; no production behavior outside the plan's intent changed. No package or existing test lock-file changes.

## Issues Encountered

- Task 3 required no additional production code: the Task 2 implementation already enforced the one-attempt/terminal fingerprint/new-episode rules and all edge outcomes, so its eight new tests passed immediately (no RED run recorded for Task 3).
- No unresolved blockers, auth gates or user setup.

## User Setup Required

None — git and the pinned SDK 11.0.100 are already available in the environment.

## Next Phase Readiness

- Repair branch/worktree coordination, report and journal events are ready for 04-03 persistent `state.json`/lock/restart recovery and 04-04 test-summary classification/documentation.
- `state.json`, lock acquisition and restart recovery are intentionally not implemented in 04-02.
- Existing Core/WPF behavior and tests are untouched; all 130 tests pass with 0 skipped.

## Self-Check: PASSED

- Created/modified files verified on disk, including this SUMMARY.
- Commits `c77857c`, `ba86c9b`, `5ddee76`, `27f5c82` and `65cdf2a` verified as ancestors of HEAD.
- No stub/TODO/FIXME markers found in the new watcher source.
- `STATE.md`, `ROADMAP.md`, `CONTEXT.md`, `04-01-SUMMARY.md` and other plans were not modified; no lingering watcher processes or extra git worktrees remain.
