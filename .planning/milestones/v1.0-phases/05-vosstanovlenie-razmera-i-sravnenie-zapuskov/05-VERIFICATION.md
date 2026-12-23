---
phase: 05-vosstanovlenie-razmera-i-sravnenie-zapuskov
verified: 2026-12-22T18:25:57Z
status: passed
score: 13/13 must-haves verified
covered_files: [".planning/phases/05-vosstanovlenie-razmera-i-sravnenie-zapuskov/05-01-PLAN.md",".planning/phases/05-vosstanovlenie-razmera-i-sravnenie-zapuskov/05-01-SUMMARY.md",".planning/phases/05-vosstanovlenie-razmera-i-sravnenie-zapuskov/05-02-PLAN.md",".planning/phases/05-vosstanovlenie-razmera-i-sravnenie-zapuskov/05-02-SUMMARY.md",".planning/phases/05-vosstanovlenie-razmera-i-sravnenie-zapuskov/05-03-PLAN.md",".planning/phases/05-vosstanovlenie-razmera-i-sravnenie-zapuskov/05-03-SUMMARY.md",".planning/phases/05-vosstanovlenie-razmera-i-sravnenie-zapuskov/05-04-PLAN.md",".planning/phases/05-vosstanovlenie-razmera-i-sravnenie-zapuskov/05-04-SUMMARY.md",".planning/phases/05-vosstanovlenie-razmera-i-sravnenie-zapuskov/05-05-PLAN.md",".planning/phases/05-vosstanovlenie-razmera-i-sravnenie-zapuskov/05-05-SUMMARY.md",".planning/phases/05-vosstanovlenie-razmera-i-sravnenie-zapuskov/05-06-PLAN.md",".planning/phases/05-vosstanovlenie-razmera-i-sravnenie-zapuskov/05-06-SUMMARY.md",".planning/phases/05-vosstanovlenie-razmera-i-sravnenie-zapuskov/05-07-PLAN.md",".planning/phases/05-vosstanovlenie-razmera-i-sravnenie-zapuskov/05-07-SUMMARY.md",".planning/phases/05-vosstanovlenie-razmera-i-sravnenie-zapuskov/05-08-PLAN.md",".planning/phases/05-vosstanovlenie-razmera-i-sravnenie-zapuskov/05-08-SUMMARY.md","README.md","docs/BUILD.md","docs/WATCHER.md","docs/benchmarks/05/comparison.json","docs/benchmarks/05/preflight.json","docs/benchmarks/05/protocol.md","docs/benchmarks/05/solo/handoff.md","docs/benchmarks/05/solo/run.json","docs/benchmarks/05/team/handoffs/logic.md","docs/benchmarks/05/team/handoffs/tests.md","docs/benchmarks/05/team/handoffs/wpf.md","docs/benchmarks/05/team/run.json","src/FloatingWatch.Core/SettingsStore.cs","src/FloatingWatch.Core/WatchSettings.cs","src/FloatingWatch.Watcher/ProcessCommand.cs","src/FloatingWatch.Watcher/Program.cs","src/FloatingWatch.Watcher/RepairCoordinator.cs","src/FloatingWatch.Watcher/WatchScope.cs","src/FloatingWatch.Watcher/WatcherLoop.cs","src/FloatingWatch/App.xaml","src/FloatingWatch/App.xaml.cs","src/FloatingWatch/MainWindow.xaml.cs","src/FloatingWatch/SingleInstanceLock.cs","tests/FloatingWatch.Tests/SettingsProcessTests.cs","tests/FloatingWatch.Tests/SettingsSizeTests.cs","tests/FloatingWatch.Tests/SettingsStoreTests.cs","tests/FloatingWatch.Tests/SettingsWindowTests.cs","tests/FloatingWatch.Tests/SingleInstanceProcessTests.cs","tests/FloatingWatch.Tests/SingleInstanceTests.cs","tests/FloatingWatch.Tests/WatcherChangeDetectionTests.cs","tests/FloatingWatch.Tests/WatcherEpisodeStateTests.cs","tests/FloatingWatch.Tests/WatcherProcessTests.cs","tests/FloatingWatch.Tests/WatcherRepairTests.cs","tests/FloatingWatch.Tests/WatcherVerificationTests.cs"]
covered_digest: "v3:sha256:70f4a306625e3a88fdbd4bb6afbe88e4e66492e61b22766777b663b0078fe93e"
behavior_unverified: 0
overrides_applied: 0
---

# Phase 5: Восстановление размера и сравнение запусков — Verification Report

**Phase Goal:** «Часы восстанавливают размер после выхода и не допускают запуска второй копии в том же сеансе Windows. По README можно сравнить затраты одного агента и команды на восстановление размера.»
**Verified:** 2026-12-22T18:25:57Z
**Status:** passed
**Re-verification:** No — initial verification
**Verified tree:** HEAD `d36d6361c29b9396e6290c2fdea02331c311d2a3`; only docs/planning/gate artifacts after product HEAD `e34a02f19f2b172c3b85fd3ac41806764ac204e4` (`git diff --name-only e34a02f..HEAD` = README.md + `.planning/**` only).

## Goal Achievement

### Observable Truths

| # | Truth | Status | Evidence |
| --- | ----- | ------ | -------- |
| 1 | Both measurements start from one frozen, comparable base with WR-01–WR-04 only, identical task/checks/review rules and identical watcher; solo and team do not overlap and team never sees sealed solo data. | ✓ VERIFIED | `git rev-parse bench-05-base^{commit}` = `7561498e4134009d13859b0580a8a2e5a143af20` (annotated tag ref `9ac28773`); base tree has no `widthDip`/`heightDip`, no `SingleInstanceLock`/`App.xaml.cs`, no `README.md`, no `docs/benchmarks/05`; `git diff --name-only 7561498..bench/05-solo` = 3 product SAVE-04 files + 4 test files + solo handoff; team diff = SAVE-04 files + 3 handoffs and no solo path. Solo `acceptedAt 16:20:52.268Z` precedes team `startedAt 16:23:21.882Z`; `fairness` booleans all true (`sameBaseline`, `sameProtocol`, `sameWatcherConfig`, `sameExe`, `checksSame`, `passed`, `environmentComparable`). Protocol SHA-256 recomputed `735405dce5da080e88cc419f1d88026f0793ed2771eaf0b54b5990c202772609` = `comparison.protocolSha256` = both run.json. Watcher config `cd529b31…8a9bb` and exe `74f4779e…79ef1` identical in both runs. |
| 2 | Preflight proved actual per-role token accounting, de-duplication, interval attribution and the headless repair probe before any measurement; a blocked attempt did not start runs. | ✓ VERIFIED | `preflight.json`: `status passed`, `probedAt 2026-12-22T15:17:19.944Z` (before solo `15:20:06.248Z`), `missingRoles []`, `previousAttempt.status blocked` (zero usage records / missing credentials) with recorded resolution; `roles` has 7 entries; `reconciliation`, `boundaryAttribution`, `watcherRepairProbe.performed` present; `usageSource` = real DSH session logs, langwatch unavailable and not used as source. |
| 3 | Solo run: fresh single agent on isolated `bench/05-solo` from the frozen base produced a reviewed, approved SAVE-04 candidate with complete factual record. | ✓ VERIFIED | `solo/run.json`: `status accepted`, `candidateSha f385c3282544594d20dc5b50043810c2355e05cb`, `branch bench/05-solo`, `missing []`, checks `version/restore/build/tests` exit 0, tests 201/201, `reviewDecisions` round 1 `CHANGES_REQUIRED` → round 2 `APPROVED`; explicit approval text with full SHA at `16:20:52.268Z`; `bundleSha256` and `handoffSha256` present; handoff published. |
| 4 | Team run: three fresh role agents with separate worktrees/handoffs produced a reviewed, approved SAVE-04 candidate; watcher ran identically with one-attempt rule; nothing from solo leaked. | ✓ VERIFIED | `team/run.json`: `status accepted`, `candidateSha bf32e955dc41f1d7a43bd33db03b6eb83c74cd6e`, `branch bench/05-team`, roles `logic,wpf,tests,orchestrator,reviewer`, `missing []`, checks exit 0, tests 249/249; handoff review approvals at `16:41:26.902Z`, then `CHANGES_REQUIRED` `a0e9e1a` → `APPROVED` `bf32e955`; explicit approval `17:21:41.824Z`; two watcher episodes recorded (242/242, 249/249), `repairs []`. Team diff from base contains no solo files and solo is not an ancestor of team. |
| 5 | For each run, models, single calendar interval from task issue to successful checks + approval, and total tokens of every participant (orchestrator, solver, reviewer, background repair) are factually recorded and counted once. | ✓ VERIFIED | Recomputed from `rawUsageRecords[].usage`: solo 297 records / 297 unique ids → **52,702,882** tokens; team 382 / 382 unique ids → **89,504,956** tokens; zero duplicates, values equal `accounting.*.uniqueRecordSum`, `reportedTotal`, `roleSum`, `eligibility.totalTokens` and `decisionSummary`. Per-role totals match `accounting.perRole` (solo: orchestrator 13,785,828; solo 26,536,724; reviewer 5,652,460; background-repair 6,727,870; team: logic 2,573,494; wpf 15,485,801; tests 37,214,951; orchestrator 25,540,707; reviewer 8,690,003). All records within `[startedAt, acceptedAt]` (solo min 15:20:07.973Z max 16:02:15.013Z; team min 16:23:24.083Z max 17:21:32.256Z); every record model `deepseek-account/deepseek-flash`; durations recomputed from UTC bounds exactly `3646.02 s` and `3499.942 s`; `missing []`. |
| 6 | Comparison is honest and the winner follows the frozen rule only after both approvals. | ✓ VERIFIED | `measurementComplete true`; both `eligibility` `accepted/checksPassed/reviewApproved true`; `accounting.*.reconciled true`; `fairness.passed true`; solo fewer tokens → `winner solo`, `reason fewer-tokens`, `tieBreakUsed false`; `tokenDifferenceSoloMinusTeam -36,802,074`; team's shorter interval (`146.078 s`) is only a tie-breaker. |
| 7 | Sealed measurements were published byte-identically, winning branches were restored, and the winner was merged only after separate explicit user approval, then re-verified from a clean snapshot. | ✓ VERIFIED | All 6 published `run.json`/handoff files exist, sizes and SHA-256 match `comparison.publishedEvidence` and the sealed originals in `…\Temp\fw05-benchmark\sealed\…`. `git rev-parse bench/05-solo`/`bench/05-team` = candidate SHAs. Separate approval text «Одобряю интеграцию — f385c328…» at `17:32:44.229Z`; `git rev-list --parents -n1 f3e74631…` = `baeac3c7… f385c328…`; `git merge-base --is-ancestor f385c328 HEAD` = 0; candidate→merge diff for src/tests empty; winner diff has no README/RUN-01/IN-01. `postIntegration` clean-archive checks exit 0, tests `total 201 / failed 0 / succeeded 201 / skipped 0`, `postIntegrationVerified true`. |
| 8 | SAVE-04 is implemented and wired: both width and height are persisted on change/Exit and restored at the same DPI after relaunch; missing/invalid size resets to 180×76; shrink-on-small-work-area is persisted and does not regrow. | ✓ VERIFIED | `SettingsStore.Parse` (lines 97–118) validates the complete finite pair in [1,4096] and resets both to `DefaultWidthDip/HeightDip` 180/76; `SaveAsync` writes `widthDip`/`heightDip`; `MainWindow.ApplyPreferences` → `ApplySessionSize` → `RequestedClockSize` → `WindowPlacement.RestorePlacement` / `WindowInputHost.FitClockSize` / `SetBounds`; `SetClockSize` and `RememberPlacement` set `Changes.Size` → `RequestSave` → `OnClosing` flush. Final clean-HEAD `tests.log`: `ExitAndRelaunchRestoreBothSavedDimensionsAtSameDpi` passed, `MissingOrInvalidHalfResetsBothDimensionsAndRepairsFile` passed for 20 invalid/missing DataRows, `TooLargeSavedSizeIsFittedPersistedAndDoesNotGrowOnLargerScreen` passed, `InvalidSavedSizeRepairsToStandardPresetThroughStartupSave` and `RestoredNonPresetSizeIsExactAndSizeControlHasNoFalseSelection` in the 214/214 run; both candidate runs list the SAVE-04 scenarios; post-integration 201/201. |
| 9 | RUN-01 is implemented and wired: in one Windows user session only one clock runs, including simultaneous launches; the second copy exits quietly with code 0 without windows/dialogs/activation/settings access or changes; Exit and crash/Kill release the lock; scope is Local + session id + user SID; test override is Debug-only. | ✓ VERIFIED | `SingleInstanceLock.cs`: `Local\\FloatingWatch.Instance.{sessionId}.{SID}`, `Mutex(initiallyOwned:true, …)`, `#if DEBUG` test scope only; `App.xaml` has no `StartupUri`; `App.OnStartup` acquires lock before `base.OnStartup`/`new MainWindow` and a losing copy calls `ShutdownMode.OnExplicitShutdown; Shutdown(0)`; `OnExit` disposes; OS closes handle on crash. Final clean-HEAD `tests.log`: all 13 `SingleInstance` tests passed in 214/214 (8 unit incl. scope-name/no-Global tests, 5 real-exe process tests: `SecondInstanceExitsQuietlyWithoutTouchingFirstOrSettings` 2s420ms, `SecondInstanceCannotSeeOrChangeFirstInstanceWindowState`, `SecondInstanceExitsQuietlyWhileFirstSettingsFileIsExclusivelyLocked`, `SimultaneousLaunchesLeaveExactlyOneInstance` 1s294ms, `CrashReleasesLockImmediately` 1s920ms). Release smoke in `docs/BUILD.md` passed. RUN-01 is not in the baseline or benchmark numbers. |
| 10 | README lets a reader compare both runs: team scheme, handoff/source links, methodology, actual time and tokens for both, winner/approval/post-integration facts, limits, explicit gaps and DPI errata; no estimates replace missing measurements. | ✓ VERIFIED | `README.md` sections 1–9 contain scheme, method, per-role records/totals, winner, approval, merge, `214/214` final run and limitations; 63 relative Markdown links checked: **0 broken**; spot strings/numbers match `comparison.json`/`run.json` (`52,702,882`, `89,504,956`, `3646.02`, `3499.942`, winner `f385c328…`, merge `f3e74631…`, 201/201 post-integration, 214/214 final); DPI errata (protocol 96/100% non-DPI-aware vs actual WPF 125% both runs) and six unresolved edge-probe assumptions documented. |
| 11 | Final clean snapshot of the verified product HEAD passes everything recorded in README. | ✓ VERIFIED | `final-head-check.json` + logs for `git archive` of `e34a02f…`: archive zip SHA-256 `a134cc3c…15bd68` (recomputed, 947,731 bytes, 170 files), steps version/restore/build `-warnaserror`/tests/publish all `exitCode 0`; test summary `total 214, failed 0, succeeded 214, skipped 0`; `tests.log` SHA-256 `be5d6ae1…d97a79` equals README; published exe 74,240 bytes `bdb14ae4…f344`. Only docs/planning changed after `e34a02f` to HEAD, so the product/test tree is unchanged. |
| 12 | The watcher hardening WR-01–WR-04 needed for equal background conditions is actually in the frozen base. | ✓ VERIFIED | `Program.cs` acquires `WatcherProcessLock` before `EpisodeStateStore.Exists/Load`; `WatchScope` returns an explicit incomplete snapshot on read failure; `WatcherLoop` retries incomplete snapshots without writing state/opening episodes; nearest existing ancestor subscribed recursively; `ProcessCommand`/`RepairCoordinator` use byte-bounded UTF-8 output. Final log: `LateSecondWatcherReadsTerminalStateOnlyAfterAcquiringLock` passed 5s321ms, `DirectoryCreatedAfterStartIsWatchedRecursively` passed 1s696ms, `LongOutputWithoutNewlinesIsBoundedInBytesAndBothStreamsDrain` passed 5s460ms; two open review warnings concern adjacent edge branches (see Anti-Patterns) and do not fail these asserted truths. |
| 13 | RUN-01, README, post-acceptance integration and IN-01 stay outside the comparison; costs of one task are not overgeneralized. | ✓ VERIFIED | RUN-01 commits (`f1bef64` onward) come after `f3e74631`; base and both candidate diffs contain no RUN-01/README/IN-01 files; `run.json` totals equal raw usage sums; README explicitly says RUN-01/README/integration/IN-01 are outside the comparison and the single-task result proves no general superiority. |

**Score:** 13/13 truths verified (0 present-but-behavior-unverified; 0 overrides)

### Deferred Items

None. No requirement or must-have was deferred to a later phase; Phase 5 is the last roadmap phase.

### Required Artifacts

GSD `verify.artifacts` over all 8 PLANs: **33/33 artifacts pass** (`05-01` 5/5, `05-02` 6/6, `05-03` 2/2, `05-04` 2/2, `05-05` 4/4, `05-06` 7/7, `05-07` 6/6, `05-08` 1/1), all existing and substantive.

| Artifact | Expected | Status | Details |
| -------- | -------- | ------ | ------- |
| `src/FloatingWatch.Core/SettingsStore.cs`, `WatchSettings.cs` | SAVE-04 pair validation/persistence and default 180×76 | ✓ VERIFIED | Real parsing/repair/save code (not stub); see truth 8 and `SettingsSizeTests`/`SettingsStoreTests`. |
| `src/FloatingWatch/MainWindow.xaml.cs`, `SettingsWindow.xaml.cs`, `WindowInputHost.cs` | Restore both dimensions on startup, fit/shrink and persist on Exit | ✓ VERIFIED | Wired load→apply→restore/fit→save; `WindowPlacement.restore` and `SetBounds` calls present; behavioral tests passed. |
| `src/FloatingWatch/SingleInstanceLock.cs`, `App.xaml`, `App.xaml.cs` | Session/user-scoped lock before window/settings; quiet exit; release | ✓ VERIFIED | Real mutex guard, no `StartupUri`, wired into startup/exit; 13 tests passed. |
| `src/FloatingWatch.Watcher/{Program,WatchScope,WatcherLoop,ProcessCommand,RepairCoordinator}.cs` | WR-01–WR-04 base hardening | ✓ VERIFIED | Changed in 05-01/05-02 before base tag; exercised by passing deterministic/process tests. |
| `docs/benchmarks/05/protocol.md`, `preflight.json` | Frozen same-task protocol and passed preflight | ✓ VERIFIED | Protocol hash matches both runs and comparison; preflight passed before solo start. |
| `docs/benchmarks/05/{solo,team}/run.json`, `solo/handoff.md`, `team/handoffs/{logic,wpf,tests}.md` | Raw measurement records and handoffs | ✓ VERIFIED | Present; SHA-256 match sealed originals and `publishedEvidence`; records are complete. |
| `docs/benchmarks/05/comparison.json` | Recomputed accounting/fairness/winner/approval/post-integration | ✓ VERIFIED | Values independently reproduced; fair, reconciled, winner solo; post-integration verified. |
| `README.md` | Comparison entry point per BENCH-03 | ✓ VERIFIED | 44 KB; 63 relative links all resolve; numbers checked. |
| `docs/BUILD.md`, `docs/WATCHER.md` | RUN-01 facts/manual procedure and watcher contract | ✓ VERIFIED | RUN-01 results and limits present; WATCHER reflects WR behavior. |
| `tests/FloatingWatch.Tests/*` (SAVE-04, RUN-01, Watcher, placement) | Behavioral evidence | ✓ VERIFIED | All 214 active tests pass in the final clean-HEAD log, 0 skipped; no disabled tests or circular assertions found. |

### Key Link Verification

The GSD `verify.key-links` verb returned `verified=false` for 18/27 links solely because the plans declare path-style `to:` targets without a `pattern:` while sources reference types by symbol (e.g. `App.xaml.cs` contains `SingleInstanceLock`, not `src/FloatingWatch/SingleInstanceLock.cs`); the verb's literal `source.includes(to)` heuristic is not evidence of missing wiring. Manual trace of every critical link:

| From | To | Via | Status | Details |
| ---- | -- | --- | ------ | ------- |
| `src/FloatingWatch/App.xaml` | `src/FloatingWatch/App.xaml.cs` | no `StartupUri`; `OnStartup` constructs window | WIRED | `App.xaml.cs:11-35`; verified by process tests that second copy shows no windows. |
| `src/FloatingWatch/App.xaml.cs` | `src/FloatingWatch/SingleInstanceLock.cs` | `SingleInstanceLock.TryAcquireCurrent` before `MainWindow`/settings | WIRED | `App.xaml.cs:9,14,22,43-47`; type referenced and executed. |
| `src/FloatingWatch/SingleInstanceLock.cs` | OS named mutex | `BuildName(sessionId, SID)` → `new Mutex(initiallyOwned:true, name, out createdNew)` | WIRED | `SingleInstanceLock.cs:30-80,140-162`; unit + real-exe tests pass. |
| `src/FloatingWatch.Core/SettingsStore.cs` | `src/FloatingWatch/MainWindow.xaml.cs` | `Load()` → `ApplyPreferences` → `ApplySessionSize` | WIRED | `MainWindow.xaml.cs:146-152,189-196`; restore tests pass. |
| `src/FloatingWatch/MainWindow.xaml.cs` | `src/FloatingWatch/WindowInputHost.cs` / `WindowPlacement.cs` | `RequestedClockSize` → `RestorePlacement` / `ApplyRequestedSize` / `FitClockSize` → `SetBounds` | WIRED | `MainWindow.xaml.cs:279-290,720-768`; `FitClockSize` and `SetBounds` invoked. |
| `src/FloatingWatch/MainWindow.xaml.cs` (size/placement changes) | `SettingsStore.SaveAsync` | `_unsaved |= Changes.Size` → `RequestSave` → `OnClosing` flush | WIRED | `MainWindow.xaml.cs:318-361,445-449,523-578`; Exit/relaunch tests pass. |
| `docs/benchmarks/05/solo/run.json`, `team/run.json` (raw records) | `comparison.json` / README numbers | independent recompute of `rawUsageRecords[].usage` | WIRED | Sums/roles/durations match exactly; see truth 5. |
| `docs/benchmarks/05/protocol.md` | `solo/run.json`, `team/run.json`, `comparison.json` | frozen protocol SHA-256 and same-task/checks rules | WIRED | Recomputed SHA `735405dc…` equal in both runs and comparison; fairness `sameProtocol true`. |
| `README.md` | `comparison.json`, both `run.json`, handoffs, `BUILD.md`, `WATCHER.md` | in-text Markdown links | WIRED | 63 relative links, 0 broken; numbers cross-checked. |

### Data-Flow Trace (Level 4)

| Artifact | Data Variable | Source | Produces Real Data | Status |
| -------- | ------------- | ------ | ------------------ | ------ |
| Settings restore | `widthDip`/`heightDip` → `WatchSettings` → `_sessionSize` → window bounds | `%APPDATA%\WinWatch\settings.json` parsed by `SettingsStore.Parse` | Yes — values drive `RestorePlacement`/`FitClockSize`/`SetBounds` and are written back from real session size | ✓ FLOWING |
| Single-instance guard | lock name → named mutex | live `Process.SessionId` + `WindowsIdentity.GetCurrent().User` SID | Yes — actual OS mutex decides startup; process tests use real exe | ✓ FLOWING |
| Benchmark totals | `rawUsageRecords[].usage` → per-role sums → eligibility/comparison → README | DSH session usage records sealed from live runs | Yes — independently recomputed to 52,702,882 / 89,504,956 with zero duplicates | ✓ FLOWING |
| README comparison | `decisionSummary`, `winner`, `mergeCommit`, `postIntegration` | `comparison.json` derived from the two run.json files | Yes — every quoted figure matches stored data | ✓ FLOWING |

### Behavioral Spot-Checks

No test suite was re-run by the verifier; the clean-HEAD run on `e34a02f` (214/214) was evidence-inspected (`final-head-check.json`, `tests.log` with SHA-256 matching README), and only docs/planning changed afterward. Named tests below were confirmed **passed** in that log.

| Behavior | Command / evidence | Result | Status |
| -------- | ------------------ | ------ | ------ |
| Clean-HEAD full suite | `dotnet test --solution FloatingWatch.slnx --no-build --no-restore --output Detailed` (recorded `tests.log`) | exit 0; total 214, failed 0, succeeded 214, skipped 0; log SHA matches README | ✓ PASS |
| SAVE-04 restore both dimensions after Exit at same DPI | `ExitAndRelaunchRestoreBothSavedDimensionsAtSameDpi` | passed (212 ms) | ✓ PASS |
| Missing/invalid size → 180×76 + repair | `MissingOrInvalidHalfResetsBothDimensionsAndRepairsFile` | all 20 DataRows passed | ✓ PASS |
| Shrink-on-small-work-area persisted/no regrow | `TooLargeSavedSizeIsFittedPersistedAndDoesNotGrowOnLargerScreen` | passed (227 ms) | ✓ PASS |
| Second instance quiet exit, first/settings untouched | `SecondInstanceExitsQuietlyWithoutTouchingFirstOrSettings` | passed (2s 420ms), incl. empty-profile no-write check | ✓ PASS |
| Simultaneous launch leaves one instance | `SimultaneousLaunchesLeaveExactlyOneInstance` | passed (1s 294ms) | ✓ PASS |
| Kill → immediate relaunch | `CrashReleasesLockImmediately` | passed (1s 920ms) | ✓ PASS |
| Watcher lock-before-state / late directory / bounded output | `LateSecondWatcherReadsTerminalStateOnlyAfterAcquiringLock` (5s321ms), `DirectoryCreatedAfterStartIsWatchedRecursively` (1s696ms), `LongOutputWithoutNewlinesIsBoundedInBytesAndBothStreamsDrain` (5s460ms) | passed | ✓ PASS |
| Token accounting recompute (verifier) | Node over `rawUsageRecords[].usage` + unique ids + UTC bounds | solo 52,702,882 / 297; team 89,504,956 / 382; 0 duplicates; bounds/durations exact | ✓ PASS |
| Protocol SHA (verifier) | SHA-256 of `docs/benchmarks/05/protocol.md` | `735405dce5da080e88cc419f1d88026f0793ed2771eaf0b54b5990c202772609` = comparison | ✓ PASS |
| README relative links (verifier) | regex extraction + path existence | 63 relative links, 0 broken | ✓ PASS |

### Probe Execution

No standalone probe script (`scripts/*/tests/probe-*.sh` or phase-declared probe) exists. The protocol's headless watcher-repair probe is recorded in `preflight.json.watcherRepairProbe` (`performed: true`, wrapper/overlay hashes and reconciliation present) and was part of the passed preflight, not a shell probe re-run by the verifier.

### Requirements Coverage

`REQUIREMENTS.md` maps exactly five IDs to Phase 5; all five are claimed by plans and accounted for. No ORPHANED requirement.

| Requirement | Source Plans | Description | Status | Evidence |
| ----------- | ------------ | ----------- | ------ | -------- |
| SAVE-04 | 05-04, 05-05, 05-06, 05-08 | После Exit и повторного запуска восстанавливаются ширина и высота; при отсутствии/недопустимости размера — стандартный размер; реализуют два независимых запуска. | ✓ SATISFIED | Core/WPF code and tests in truth 8; both run.json scenario lists and post-integration 201/201; final 214/214. |
| BENCH-01 | 05-01, 05-02, 05-03, 05-04, 05-05, 05-06 | Один агент и команда независимо реализуют SAVE-04 с одного коммита при одинаковых задании, проверках, правилах ревью и фоне. | ✓ SATISFIED | Frozen base `7561498…` + tag; protocol hash; same watcher config/exe; fairness all true; isolation (sequential, non-overlapping, no solo paths in team); both candidates accepted with approval; truth 1, 3, 4, 12. |
| BENCH-02 | 05-03, 05-04, 05-05, 05-06, 05-08 | Для каждого запуска сохранены модели, время от выдачи до приёмки и суммарные токены всех участников без двойного учёта, включая оркестрацию, ревью и фоновые исправления. | ✓ SATISFIED | Independently recomputed sums/counts/durations in truth 5; roles include orchestrator, reviewer, background-repair (solo); `accounting.*.reconciled true`; `missing []`; README numbers match. |
| BENCH-03 | 05-06, 05-08 | README содержит схему команды, ссылки на handoff, методику, фактические время и токены обоих запусков, ссылки на данные и ограничения. | ✓ SATISFIED | Truth 10; README 44 KB, 63/0 links, numeric cross-check, limits/errata/assumptions present. |
| RUN-01 | 05-07, 05-08 | В одном сеансе пользователя Windows только один экземпляр, даже при одновременном запуске; вторая копия завершается, не прерывая первую и не меняя настройки; после Exit можно запустить снова. | ✓ SATISFIED | Truth 9 and 13; `SingleInstanceLock.cs`/`App.xaml(.cs)`; 13 passing tests in final 214/214; Release smoke; outside comparison. |

### Test Quality Audit

| Test File | Linked Req | Active | Skipped | Circular | Assertion Level | Verdict |
| --------- | ---------- | ------ | ------- | -------- | --------------- | ------- |
| `SettingsSizeTests.cs`, `SettingsStoreTests.cs`, `SettingsWindowTests.cs`, `SettingsProcessTests.cs`, `WindowPlacementTests.cs` | SAVE-04 | All active in 214/214 | 0 | No | Value + Behavioral (WPF window and real exe; DataRows for invalid pairs) | PASS |
| `SingleInstanceTests.cs`, `SingleInstanceProcessTests.cs` | RUN-01 | 8 unit + 5 process = 13 active | 0 | No | Value + Behavioral (real exe launches, window/settings checks, Kill) | PASS |
| `Watcher*Tests.cs` (ChangeDetection, EpisodeState, Process, Repair, Verification) | BENCH-01 support | All active in 214/214 | 0 | No | Value / Behavioral (lock ordering, incomplete snapshot, long output) | PASS |
| BENCH-01–BENCH-03 data/protocol/README assertions | BENCH-01, 02, 03 | n/a — no MSTest by design | — | — | Independent JSON sums/hash checks + documented human review | Manual-only, disclosed in `05-VALIDATION.md`; evidence verified by this audit |

**Disabled tests on requirements:** 0. **Circular patterns detected:** 0 (test expectations are independent literals/real-process observations). **Insufficient assertions:** 0 observed. Final log contains 214 `passed` entries with 0 failed/skipped. `05-VALIDATION.md` remains `nyquist_compliant: false` for the disclosed manual-only BENCH and skipped-research gaps; this is a coverage limitation, not a failing requirement test.

### Decision Coverage

GSD `check.decision-coverage-verify`: **17/17** trackable CONTEXT decisions honored; `not_honored: []`; message: "All trackable CONTEXT.md decisions are honored by shipped artifacts." (non-blocking gate, no status impact).

### Anti-Patterns Found

No `TBD`/`FIXME`/`XXX` debt markers in phase-5 changed source/docs (grep empty). No disabled tests. Open review findings, as adjudicated in `05-REVIEW-DISPOSITION.md` (all advisory; no product/test changes requested in this review):

| File | Line | Pattern | Severity | Impact |
| ---- | ---- | ------- | -------- | ------ |
| `src/FloatingWatch.Watcher/WatcherLoop.cs` | 202–243 | `ReplaceSubscriptionsCore` swaps state before new watchers are fully created; an exception can leak prior watchers (05-REVIEW WR-01) | ⚠️ Warning (open advisory) | Error-branch robustness only; no failing requirement test; SAVE-04/RUN-01 unaffected; intentionally left open by disposition. |
| `src/FloatingWatch.Watcher/WatcherLoop.cs` | 419–460 | Incomplete-snapshot retry returns a complete fingerprint without rechecking debounce window (05-REVIEW WR-02) | ⚠️ Warning (open advisory) | Edge timing path for watcher episodes only; no benchmark-accounting or goal failure evidence; open by disposition. |
| `src/FloatingWatch.Watcher/WatchScope.cs` | 256–294 | Fingerprint layout changed without version marker (05-REVIEW IN-01) | ℹ️ Info | One extra episode after upgrade; non-blocking; open by disposition. |

**Non-blocking observation (documentation metadata):** `comparison.json.publishedEvidence` records SHA-256/bytes under `docs/benchmarks/05/solo/solo.bundle` and `docs/benchmarks/05/team/team.bundle`, but those two bundle files are not committed in the repository; the bundles exist only in the sealed temp directory (`…\Temp\fw05-benchmark\sealed\{solo,team}\…bundle`), where their SHA-256 matches `publishedEvidence` and `bundleSha256` in both runs. The required published evidence (run.json + handoffs) is in-repo and hash-matched; both candidate branches are restored at the correct full SHAs, and README does not link the bundles. This is an informational metadata wording/path issue, not a requirement gap.

### Human Verification Required

None closure-blocking. Automated behavioral evidence covers every requirement-level behavior (real-exe process tests for RUN-01, real WPF/process tests for SAVE-04, stored-record recomputation for BENCH). The following are disclosed, non-blocking limitations — not human-verification gates for this verdict:

- **Not executed manually:** real launch from a different Windows session or under another user (environment unavailable); manual multi-monitor / different-DPI / monitor-disconnect UAT. `docs/BUILD.md` manual checklist boxes remain unchecked. Naming by `sessionId`/SID and absence of `Global\` are unit-tested; fit/shrink is tested with synthetic monitors and real primary screen at the actual 125% DPI.
- **Residual WPF edge case:** flush-to-edge residual for extreme valid sizes at 125% documented in `team/run.json` deviations and README (not tested beyond the recorded note).
- **Solo background-repair attempt not committed:** the one repair episode failed at `git commit` because repo-local author identity was missing; branch stayed at base, uncommitted worktree not integrated, its model usage is included as `background-repair` (64 records, 6,727,870 tokens). Documented in solo `deviations`.
- **Research/UI-SPEC skipped:** `05-RESEARCH.md` and `05-UI-SPEC.md` absent by explicit `--skip-research` / `--skip-ui`; `05-VALIDATION.md` is retrospective (`nyquist_compliant: false`). Six edge-probe assumptions remain `unresolved` in protocol/README/comparison; they are explicit assumptions, not treated as solved.
- **DPI errata:** frozen protocol recorded 96 DPI / 100% from a non-DPI-aware measurement; actual WPF was 125% for both runs (scale 1.25, `GetDpiForSystem`/AppliedDPI 120). Recorded in `comparison.dpiErrata`, both `deviations`, and README; protocol not rewritten. Same actual environment for both runs; no effect on token/time comparison.

### Gaps Summary

No gaps. All 13 observable truths are ✓ VERIFIED with code and behavioral/evidence backing, 33/33 plan artifacts pass, all 5 Phase-5 requirement IDs are SATISFIED and none is orphaned, no blocker anti-patterns or debt markers were found, and all Phase-5 artifacts have been accounted for. Open review warnings/IN-01 are advisory edge-branch findings, and the skipped research/UI-SPEC and unexecuted manual scenarios are documented limitations outside the requirement-level evidence; neither blocks the phase goal. **Status: passed — phase goal achieved, ready to proceed.**

---
_Verified: 2026-12-22T18:25:57Z_
_Verifier: gsd-verifier_
