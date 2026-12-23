---
phase: 04-fonovaya-proverka-izmeneniy
plan: '04'
subsystem: watcher
tags: [dotnet, watcher, mstest, mtp, failure-classification, documentation, smoke-test]
requires:
  - phase: 04-fonovaya-proverka-izmeneniy
    provides: "04-03 persistent state/lock/recovery, 04-02 worktree repair, 04-01 watcher loop/filter/journal"
provides:
  - "Multi-line Microsoft.Testing.Platform Test run summary parser; test step succeeds only with code 0, Passed! header and separate total/failed/succeeded/skipped counters (total>0, failed=0, succeeded>0, skipped=0)"
  - "verification.completed failureKind (exit-code, timeout, no-tests, missing-summary; null on success) + failedStep"
  - "configuration.error journal event and exit code 2 for unstartable verification steps without spending a repair attempt"
  - "Output limits: <=64 KiB captured per step, <=8 KiB journal tails, <=64 KiB failure report"
  - "docs/WATCHER.md orchestrator guide, docs/BUILD.md watcher section and recorded actual phase-04 clean-snapshot/smoke results"
  - "WatcherVerificationTests (8 tests) and updated real-MTP-summary stub fixtures"
affects: [phase-04-complete, phase-05]
actuals:
  tokens: 11512
  tasks: 3
  commits: 3
tech-stack:
  added: []
  patterns:
    - "TestRunSummaryParser finds the last 'Test run summary:' header, reads following key: value lines until a non-pair, accepts case/whitespace variance and separate counter lines"
    - "ClassifyFailure maps timeout, exit code, missing/failed summary and zero total to failureKind; non-test steps pass only on exit code 0"
    - "configuration.error is appended and WatcherConfigurationException propagates to Program, which prints CONFIGURATION ERROR and returns 2 before terminating the episode"
    - "Publish watcher to artifacts/watcher/host outside the rebuilt solution output and launch that copy with watch --config watcher.json"
    - "Clean-snapshot verification via git archive HEAD into %TEMP% plus manual smoke against a temporary git repo with .cmd stubs"
key-files:
  created:
    - tests/FloatingWatch.Tests/WatcherVerificationTests.cs
    - docs/WATCHER.md
  modified:
    - src/FloatingWatch.Watcher/ProcessCommand.cs
    - src/FloatingWatch.Watcher/WatcherLoop.cs
    - src/FloatingWatch.Watcher/RepairCoordinator.cs
    - docs/BUILD.md
    - tests/FloatingWatch.Tests/WatcherProcessTests.cs
    - tests/FloatingWatch.Tests/WatcherRepairTests.cs
key-decisions:
  - "A test step passes only when the process exits 0, the last 'Test run summary:' header is found, its status is Passed!, all four counters are present, total>0, failed==0, succeeded>0 and skipped==0"
  - "Zero discovered tests is failureKind no-tests; absent header/counters is missing-summary; non-zero exit or Failed!/other non-Passed header is exit-code; timeout is timeout"
  - "Non-test restore/build failures are exit-code or timeout; a failed step stops the sequence and feeds the existing single repair-attempt path"
  - "An unstartable verification executable writes configuration.error, prints CONFIGURATION ERROR and exits 2 without spending an attempt"
  - "Per-stream captured tails are 28 KiB each plus an 8 KiB combined journal tail (64 KiB per step budget); journal stdout/stderr tails are capped at 8 KiB and the failure report at 64 KiB with header and tail preserved"
  - "Existing test fixtures were updated to emit the real multi-line MTP summary block, never a one-line fragment"
patterns-established:
  - "WatcherVerificationTests use WatcherRepairScenario with ReplaceStub/WriteFile/OverrideStepExecutable and a per-step timeout"
  - "The published exe is smoke-tested only in a temporary git repo; no repository sources or main working tree are touched by the smoke"
requirements-completed: [AUTO-01, AUTO-02]
coverage:
  - id: D1
    description: "A test step with exit code 0 and a multi-line Test run summary: Passed! block (total/succeeded > baseline, failed/skipped zero) is successful"
    requirement: "AUTO-01"
    verification:
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherVerificationTests.cs#PositiveMSTestSummaryIsSuccess"
        status: pass
    human_judgment: false
  - id: D2
    description: "Zero discovered tests at exit code 0 fails with failureKind no-tests and uses the same single repair attempt"
    requirement: "AUTO-02"
    verification:
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherVerificationTests.cs#ZeroDiscoveredTestsFailAsNoTestsAndUseSingleAttempt"
        status: pass
    human_judgment: false
  - id: D3
    description: "A test step without a parseable summary fails with failureKind missing-summary"
    requirement: "AUTO-02"
    verification:
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherVerificationTests.cs#MissingTestSummaryIsFailure"
        status: pass
    human_judgment: false
  - id: D4
    description: "A build failure names failedStep=build, carries exit code/failureKind and skips the test step"
    requirement: "AUTO-02"
    verification:
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherVerificationTests.cs#BuildFailureIsNamedAndSkipsTest"
        status: pass
    human_judgment: false
  - id: D5
    description: "A failed test carries its exit code, failedStep=test and failureKind=exit-code"
    requirement: "AUTO-02"
    verification:
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherVerificationTests.cs#TestFailureCarriesExitCodeAndFailureKind"
        status: pass
    human_judgment: false
  - id: D6
    description: "A timed-out test step kills the process tree (ticker stops), sets timedOut=true and failureKind=timeout, and the watcher stays responsive"
    requirement: "AUTO-02"
    verification:
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherVerificationTests.cs#VerificationTimeoutKillsProcessTree"
        status: pass
    human_judgment: false
  - id: D7
    description: "Journal outputTail/stdoutTail/stderrTail are at most 8192 characters and the failure report is at most 65536 bytes while retaining the tail marker"
    requirement: "AUTO-02"
    verification:
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherVerificationTests.cs#JournalAndFailureReportTruncateOutputTail"
        status: pass
    human_judgment: false
  - id: D8
    description: "A missing step executable writes configuration.error, prints CONFIGURATION ERROR, exits 2 and spends no repair attempt"
    requirement: "AUTO-02"
    verification:
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherVerificationTests.cs#MissingStepExecutableStopsWithConfigurationError"
        status: pass
    human_judgment: false
  - id: D9
    description: "docs/WATCHER.md documents scope, published launch, SDK selection, all watcher.json fields/defaults, classification, repair contract, journal, state/lock/recovery; docs/BUILD.md links it and warns about artifacts/watcher/host"
    requirement: "AUTO-01"
    verification:
      - kind: manual_procedural
        ref: "docs/WATCHER.md + docs/BUILD.md (human readability/completeness review remains the plan's human-check)"
        status: pass
    human_judgment: true
    rationale: "Documentation readability and completeness are judgment calls; the plan explicitly lists a human-check for reviewing the guide, journal example and temp smoke repo."
  - id: D10
    description: "Clean git-archive snapshot passes SDK 11.0.100, locked restore, -warnaserror build, full tests (150/150, 0 skipped) and watcher publish to artifacts/watcher/host"
    requirement: "AUTO-01"
    verification:
      - kind: e2e
        ref: "Clean snapshot %TEMP%/FloatingWatch-CleanSnapshot-04-04-41567a0f7af94b07b855f670d519b57c: restore/build/test/publish exit 0; total 150, failed 0, succeeded 150, skipped 0"
        status: pass
    human_judgment: false
  - id: D11
    description: "Published watcher smoke on a temporary git repo runs verification, one non-fixing repair attempt, retest and episode.closed repair-exhausted while main stays unchanged"
    requirement: "AUTO-02"
    verification:
      - kind: manual_procedural
        ref: "Smoke repo %TEMP%/FloatingWatch-Smoke04-04-e7950c55ec104f91a4f91e29a139a0f3 journal.jsonl: one repair.finished committed, two verification.completed, one episode.closed repair-exhausted attemptsUsed=1"
        status: pass
    human_judgment: false
duration: 11 min
completed: 2026-12-22
status: complete
commits: 3
plan_head_before: 09e4392e1808b11b612998e146cdbf6447d8a70b
plan_head_after: 235f452929a94480d90da645d7e6872e912d5b78
---

# Phase 04 Plan 04: Честная классификация проверки, документация и итоговый чистый прогон Summary

**Watcher считает успехом шаг test только при коде 0 и разобранном многострочном `Test run summary` MSTest/MTP с положительными total/succeeded и нулевыми failed/skipped; ноль тестов, отсутствие итога, падение сборки/теста и таймаут дают `failureKind` и расходуют ту же единственную попытку, а запуск и контракт описаны в docs/WATCHER.md и проверены из чистого снимка и smoke-запуском опубликованного exe.**

## Performance

- **Duration:** 11 min
- **Started:** 2026-12-22T14:01:30+03:00
- **Completed:** 2026-12-22T14:13:00+03:00
- **Tasks:** 3
- **Files changed:** 8 (2 created, 6 modified)
- **Actual estimate-scale tokens:** 11 512 (46 046 added chars / 4 over `09e4392..235f452`; plan estimate 45 000)

## Accomplishments

- `ProcessCommand.cs`: added `TestRunSummaryParser` / `MstestSummary` for the real SDK 11.0.100 Microsoft.Testing.Platform/MSTest block: last `Test run summary:` header, separate following `total:`, `failed:`, `succeeded:`, `skipped:` (and `duration:`) lines, case/whitespace tolerance, stop at the first non `key: value` line. Capture limits raised to 28 KiB per stream (64 KiB per-step budget together with the 8 KiB combined tail).
- `WatcherLoop.cs`:
  - `ClassifyFailure` for each step: `timeout` first; non-zero exit → `exit-code`; restore/build success only on exit 0; test success only on exit 0 + `Passed!` header + all four counters + `total>0`, `failed==0`, `succeeded>0`, `skipped==0`; missing header/counters → `missing-summary`; `total==0` → `no-tests`; `Failed!` header or other non-passed/failed count/skipped count → `exit-code`.
  - `verification.completed` now includes top-level `failureKind` (null on success) alongside `failedStep`, `check`, `passed` and `steps`. A failed step still stops the sequence and flows into the existing single repair attempt (or `verification-failed` when no `repair.command`).
  - Journal `stdoutTail`/`stderrTail` truncated to 8192 characters; `outputTail` was already ≤8192.
  - Unstartable step (`ProcessCommand` `Started=false`): writes journal `configuration.error` with `at`, `episodeId`, `step`, `executable`, `message`, then throws `WatcherConfigurationException`; Program prints `CONFIGURATION ERROR: <text>` to stderr and exits 2. No `verification.completed`/repair start; state stays `verifying` with `attemptsUsed=0`.
- `RepairCoordinator.cs`: `BuildFailureReport` now caps the report at 65 536 characters, preserving the header (episode/fingerprint/failedStep/steps) and the end of the report tail with a truncation marker.
- Existing process-test fixtures now emit real multi-line MTP summaries: passing block `Test run summary: Passed!` + separate `total: 1`, `failed: 0`, `succeeded: 1`, `skipped: 0`, `duration: 1ms`; failing block `Test run summary: Failed!` + failed counters and exit 1; gated stub emits the passing block after release.
- `tests/FloatingWatch.Tests/WatcherVerificationTests.cs`: 8 process tests covering positive summary, zero tests + single attempt, missing summary, build failure/step skip, test exit code, timeout tree kill, journal/report truncation and configuration.error.
- Documentation: `docs/WATCHER.md` in Russian covers scope/boundaries, pinned SDK and published-copy launch (`artifacts/watcher/host`, reason for avoiding `src/.../bin` and manual re-publish), Ctrl+C and exit codes 0/2/1, SDK selection order and the exact `--version = 11.0.100` requirement, every `watcher.json` field/default/range, strict JSON/path rules, failure classification, the external repair command contract (no shell, worktree cwd, four env vars, timeout, non-zero exit continues commit/retest, `fix/auto-<UTC>-<episodeId>`, review-only branch, no merge/push, main untouched, one attempt per episode), journal events/fields/stdout/stderr lines and how to read the journal tail, state.json fields/statuses/atomic write/lock/recovery, and actual phase-04 results. `docs/BUILD.md` has a short «Фоновая проверка изменений» section linking to it with publish/run commands and the running-exe warning; no README, metrics or phase 5 instructions were added.

## Task Commits

1. `c87b20e` — feat(04-04): classify MSTest verification outcomes and guard step timeouts (production + `WatcherVerificationTests` + updated stub fixtures)
2. `d1d8a92` — docs(04-04): document watcher launch, configuration, journal and repair contract
3. `235f452` — docs(04-04): record clean snapshot verification and smoke results

**Plan metadata:** final `docs(04-04): complete verification classification and documentation plan` commit containing this SUMMARY (see `git log -1`).

## Files Created/Modified

- `src/FloatingWatch.Watcher/ProcessCommand.cs` — MTP summary parser, 28 KiB per-stream capture limit.
- `src/FloatingWatch.Watcher/WatcherLoop.cs` — failureKind classification, journal fields/truncation, configuration.error + exception.
- `src/FloatingWatch.Watcher/RepairCoordinator.cs` — 64 KiB failure report cap with header+tail preservation.
- `tests/FloatingWatch.Tests/WatcherVerificationTests.cs` — 8 new verification tests.
- `tests/FloatingWatch.Tests/WatcherProcessTests.cs` — gated/default test stub emits multi-line MTP summaries.
- `tests/FloatingWatch.Tests/WatcherRepairTests.cs` — test stub emits multi-line MTP summaries; helper supports step timeout, ReplaceStub/WriteFile/OverrideStepExecutable.
- `docs/WATCHER.md` — new orchestrator guide plus actual results section.
- `docs/BUILD.md` — watcher section.

## Commands and Verification

All in the clean snapshot (HEAD `d1d8a92`, before this plan's Task 3 doc update) at
`C:\Users\User\AppData\Local\Temp\FloatingWatch-CleanSnapshot-04-04-41567a0f7af94b07b855f670d519b57c`, using `C:\Users\User\.dotnet-sdk-11.0.100\dotnet.exe`:

| Command | Result |
|---|---|
| `dotnet --version` | `11.0.100` |
| `dotnet restore FloatingWatch.slnx --locked-mode --source https://api.nuget.org/v3/index.json` | exit 0 |
| `dotnet build FloatingWatch.slnx --no-restore -warnaserror` | exit 0; 0 warnings, 0 errors |
| `dotnet test --solution FloatingWatch.slnx --no-build --no-restore --output Detailed` | exit 0; **total 150, failed 0, succeeded 150, skipped 0**, duration 2m 33s 127ms |
| `dotnet publish src/FloatingWatch.Watcher/FloatingWatch.Watcher.csproj -c Debug --no-restore -o artifacts/watcher/host` | exit 0; exe exists |

All six watcher test groups were present and passed in the clean run (`WatcherProcessTests`, `WatcherRepairTests`, `WatcherEpisodeStateTests`, `WatcherChangeDetectionTests`, `WatcherConfigurationTests`, `WatcherVerificationTests`). New verification test timings from that run:

| Test | Time |
|---|---|
| `WatcherVerificationTests.PositiveMSTestSummaryIsSuccess` | 3 s 193 ms |
| `WatcherVerificationTests.ZeroDiscoveredTestsFailAsNoTestsAndUseSingleAttempt` | 3 s 940 ms |
| `WatcherVerificationTests.MissingTestSummaryIsFailure` | 3 s 169 ms |
| `WatcherVerificationTests.BuildFailureIsNamedAndSkipsTest` | 3 s 077 ms |
| `WatcherVerificationTests.TestFailureCarriesExitCodeAndFailureKind` | 3 s 236 ms |
| `WatcherVerificationTests.VerificationTimeoutKillsProcessTree` | 8 s 247 ms |
| `WatcherVerificationTests.JournalAndFailureReportTruncateOutputTail` | 4 s 302 ms |
| `WatcherVerificationTests.MissingStepExecutableStopsWithConfigurationError` | 3 s 136 ms |

Earlier main-worktree run after Task 1 also passed 150/150. No package or test `packages.lock.json` changes.

## Manual Smoke of the Published Watcher

Published exe: `<clean snapshot>\artifacts\watcher\host\FloatingWatch.Watcher.exe` (launched with `watch --config watcher.json`) in temporary git repo `C:\Users\User\AppData\Local\Temp\FloatingWatch-Smoke04-04-e7950c55ec104f91a4f91e29a139a0f3`. Step stubs are `.cmd` scripts (no real dotnet): restore/build exit 0; test prints the multi-line `Test run summary: Failed!` block (`total: 1`, `failed: 1`, `succeeded: 0`, `skipped: 0`) and exits 1; the repair command copies non-fixing content into `src/Sample.cs` in its worktree and exits 0.

- Initial `main` HEAD `366b115fd21f9c149784ebbe8a318b0a00e249de`; external edit `src/Sample.cs` → `Value = 42`. After smoke: main HEAD and branch `main` unchanged, `git status --porcelain` identical before/after (` M src/Sample.cs`), `src/Sample.cs` still `Value = 42`.
- One repair invocation; step markers `restore, build, test` twice. Journal: `watcher.started`, `episode.opened`, `verification.completed` (`initial`, `passed=false`, `failedStep=test`, `failureKind=exit-code`), `repair.started`, `repair.finished` (`outcome=committed`, `exitCode=0`, `timedOut=false`, branch `fix/auto-20261222-111232-43ef538d4715`, commit `c78076b4b7e579ee3aed0444da579cbeb4e05fe9`), `verification.completed` (`after-repair`, `passed=false`, `failedStep=test`, `failureKind=exit-code`), `episode.closed` (`outcome=repair-exhausted`, `attemptsUsed=1`, message below).
- Branch `fix/auto-20261222-111232-43ef538d4715` exists only in the temp repo: `git rev-list --count main..branch` = 1, `git merge-base --is-ancestor branch main` exit 1, `git worktree list` contains only main. The repair worktree was removed.
- stderr: `REPAIR EXHAUSTED episode=43ef538d4715 branch=fix/auto-20261222-111232-43ef538d4715 step=test`; stdout empty. The watcher was running when checked, then stopped by the harness; no `FloatingWatch.Watcher` processes remained. Both the clean snapshot and smoke repo are left under `%TEMP%` for inspection.

Example `journal.jsonl` line from the smoke:

```jsonl
{"event":"episode.closed","at":"2026-12-22T11:12:32.7747330Z","episodeId":"43ef538d4715","outcome":"repair-exhausted","attemptsUsed":1,"message":"REPAIR EXHAUSTED episode=43ef538d4715 branch=fix/auto-20261222-111232-43ef538d4715 step=test"}
```

The plan's human-check (read docs/WATCHER.md, journal example and temp repo; decide on reviewing the fix branch) was not performed by a human and remains open. The smoke's initial harness wrote redirect logs inside the temp repo; it was rerun with logs outside the repo so the before/after `git status` comparison is clean. Documented actual results are in [docs/WATCHER.md](docs/WATCHER.md).

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 2 - Missing Critical] 64 KiB report cap required a small `RepairCoordinator.cs` change**
- **Found during:** Task 1 implementation (plan's files_modified for task 1 lists ProcessCommand/WatcherLoop/WatcherVerificationTests, but the action requires the failure report ≤64 KiB).
- **Issue:** `BuildFailureReport` had no overall limit; with raised per-stream tails (28 KiB each, up to three steps) it could exceed 64 KiB.
- **Fix:** cap the report at 65 536 characters, keeping the header and the last part of the report with a truncation marker.
- **Files modified:** `src/FloatingWatch.Watcher/RepairCoordinator.cs`
- **Verification:** `JournalAndFailureReportTruncateOutputTail` asserts report ≤65536 bytes and retains `TAIL-MARKER-END`.
- **Committed in:** `c87b20e`

**2. [Rule 3 - Blocking] Updated existing stub fixtures to emit real MTP summaries**
- **Found during:** Task 1 implementation of strict test-step classification.
- **Issue:** existing 04-01..04-03 process stubs emitted `test` output without a `Test run summary` block; under the new required classification they would fail as `missing-summary`.
- **Fix:** updated `WatcherProcessTests.WatcherScenario` and `WatcherRepairScenario` test stubs to print the real multi-line `Passed!`/`Failed!` blocks with separate counters; added helper support (step timeout, ReplaceStub/WriteFile/OverrideStepExecutable).
- **Files modified:** `tests/FloatingWatch.Tests/WatcherProcessTests.cs`, `tests/FloatingWatch.Tests/WatcherRepairTests.cs`
- **Verification:** full 150/150 pass in clean snapshot.
- **Committed in:** `c87b20e`

### Process deviations

- Task 1 is a single `feat` commit containing production + tests + fixture updates (no separate RED/GREEN commits recorded). Task 2 and Task 3 are docs commits. No separate failing RED runs were captured; verification is the clean-snapshot 150/150 pass plus smoke.
- The clean snapshot was archived from HEAD `d1d8a92` (Task 2) before Task 3 edited `docs/WATCHER.md` with its results; Task 3 changed documentation only, so no re-run of code tests was needed for that doc-only delta.

---

**Total deviations:** 2 auto-fixed (1 missing critical report cap, 1 blocking test fixture update) + process notes
**Impact on plan:** No scope creep; documentation and test-only updates. SAVE-04, RUN-01, README, metrics and WR-02–WR-05 remain untouched.

## Issues Encountered

- First smoke harness attempt threw only at post-run summary formatting (empty redirected stdout `.Trim()` on null); smoke behavior had completed. It was rerun cleanly with logs redirected outside the repo and all assertions recorded; no production change.
- No unresolved blockers, auth gates or user setup.

## User Setup Required

None — pinned SDK 11.0.100 and git are available.

## Next Phase Readiness

- Phase 4 watcher functionality (AUTO-01/AUTO-02) is implemented, documented and verified from a clean snapshot; all watcher groups pass.
- Remaining: the plan's human-check review of documentation/journal/smoke repo and fix-branch review decision. SAVE-04, RUN-01, README, measurements and WR-02–WR-05 are out of scope for phase 4 and untouched.

## Self-Check: PASSED

- Created/modified files verified on disk, including this SUMMARY.
- Commits `c87b20e`, `d1d8a92` and `235f452` verified as ancestors of HEAD.
- No stub/TODO/FIXME markers found in the watcher source.
- `STATE.md`, `ROADMAP.md`, `CONTEXT.md`, other plans, Core and WPF were not modified by this plan; no lingering watcher processes or extra git worktrees remain.
