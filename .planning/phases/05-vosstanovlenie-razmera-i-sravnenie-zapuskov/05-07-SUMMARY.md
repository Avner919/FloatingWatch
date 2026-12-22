---
phase: 05-vosstanovlenie-razmera-i-sravnenie-zapuskov
plan: '07'
subsystem: single-instance
tags: [dotnet, wpf, run-01, single-instance, named-mutex, local-namespace, sid, session, tdd, process-tests, mstest]
requires:
  - phase: 05-vosstanovlenie-razmera-i-sravnenie-zapuskov
    provides: "05-06 sealed comparison + approved solo SAVE-04 winner f385c328… integrated in f3e7463; post-merge clean run 201/201"
provides:
  - "RUN-01 guard: Local\\FloatingWatch.Instance.<sessionId>.<SID> named mutex acquired in App.OnStartup before MainWindow/SettingsStore; second copy silently Shutdown(0); no window/message/settings access; OnExit releases; OS releases on kill"
  - "13 SingleInstance tests (8 unit + 5 real-process) proving repeat, simultaneous start, exclusively locked settings, unchanged first copy, relaunch after Exit/close/Kill, session/SID scoping and Debug-only test scope"
  - "docs/BUILD.md RUN-01 behavior, manual checklist and actual clean-snapshot verification + Release smoke facts"
affects: [phase-05, 05-08]
actuals:
  tokens: 11266
  tasks: 3
  commits: 5
plan_head_before: c6c1da01813626636941735d13ffd7ae6e66e023
plan_head_after: c843e75a4ed1a9c754c75fb81d5deab009f876ca

tech-stack:
  added: []
  patterns:
    - "SingleInstanceLock: new Mutex(initiallyOwned: true, name, out createdNew); createdNew == false means another copy exists, handle closed immediately, no WaitOne"
    - "Lock name = Local\\FloatingWatch.Instance.{Process.GetCurrentProcess().SessionId}.{WindowsIdentity.GetCurrent().User SID}; fallback user-<sanitized account>; never Global\\"
    - "App.xaml has no StartupUri; App.OnStartup acquires the lock before base.OnStartup/window creation and releases it when window creation throws; App.OnExit disposes it on the UI thread; Dispose releases the mutex and closes the handle and is idempotent"
    - "FLOATINGWATCH_TEST_INSTANCE_SCOPE is read only inside #if DEBUG; suffix limited to [A-Za-z0-9-] and 64 chars, invalid values ignored; BuildName(sessionId, userScope) is explicit and environment-independent"
    - "Process tests launch the real Debug FloatingWatch.exe with temp APPDATA + unique test scope and own user32 EnumWindows helpers (duplicated from SettingsProcessTests, whose file was not changed)"
key-files:
  created:
    - src/FloatingWatch/SingleInstanceLock.cs
    - src/FloatingWatch/App.xaml.cs
    - tests/FloatingWatch.Tests/SingleInstanceTests.cs
    - tests/FloatingWatch.Tests/SingleInstanceProcessTests.cs
  modified:
    - src/FloatingWatch/App.xaml
    - docs/BUILD.md
key-decisions:
  - "Guard is the existence of the named mutex (createdNew), not mutex ownership after WaitOne: the second copy only checks and exits at once, never waits for or activates the first"
  - "Scope is one Windows user session: Local namespace + process SessionId + current user SID; different session or user gets a different name, so their clocks are independent; there is no Global prefix"
  - "Normal release is App.OnExit -> ReleaseMutex + handle close; crash release relies on the OS closing the handle; no lock files or manual reset"
  - "Test override is Debug-only and validated; production name factory takes no command-line suffix; Release build does not read the environment variable (verified by Release smoke)"
  - "SAVE-04 behavior was not modified; MainWindow constructors and SettingsStore untouched; run full suite and benchmark evidence unchanged"
patterns-established:
  - "ui startup composition root: App.OnStartup is the single place where the single-instance decision precedes MainWindow/SettingsStore construction"
  - "Session-scoped process lock tests use a unique per-test scope and temp APPDATA; never touch the real profile or an already running user clock"
requirements-completed: [RUN-01]
coverage:
  - id: D1
    description: "Second copy in the same user session exits with code 0 before any window or settings access: no visible windows/messages, empty stdout/stderr, settings.json neither read nor written (verified also with the file held FileShare.None), first copy and its windows/bounds/settings bytes stay unchanged"
    requirement: "RUN-01"
    verification:
      - kind: integration
        ref: "tests/FloatingWatch.Tests/SingleInstanceProcessTests.cs#SecondInstanceExitsQuietlyWithoutTouchingFirstOrSettings"
        status: pass
      - kind: integration
        ref: "tests/FloatingWatch.Tests/SingleInstanceProcessTests.cs#SecondInstanceCannotSeeOrChangeFirstInstanceWindowState"
        status: pass
      - kind: integration
        ref: "tests/FloatingWatch.Tests/SingleInstanceProcessTests.cs#SecondInstanceExitsQuietlyWhileFirstSettingsFileIsExclusivelyLocked"
        status: pass
    human_judgment: false
  - id: D2
    description: "Lock name is a Local\\ mutex carrying session id and user SID: same scope gives the same name, different sessionId or SID gives different names, other scopes are independent, no Global\\ and no files are created; Debug-only scope suffix is validated and ignored when unsafe/oversized"
    requirement: "RUN-01"
    verification:
      - kind: unit
        ref: "tests/FloatingWatch.Tests/SingleInstanceTests.cs#BuildNameUsesLocalNamespaceAndExplicitSessionAndUserScope"
        status: pass
      - kind: unit
        ref: "tests/FloatingWatch.Tests/SingleInstanceTests.cs#BuildNameIsStableForSameScopeAndDiffersForSessionOrUser"
        status: pass
      - kind: unit
        ref: "tests/FloatingWatch.Tests/SingleInstanceTests.cs#BuildNameWithExplicitScopeDoesNotDependOnEnvironment"
        status: pass
      - kind: unit
        ref: "tests/FloatingWatch.Tests/SingleInstanceTests.cs#CurrentNameUsesCurrentSessionUserSidAndDebugTestScope"
        status: pass
      - kind: unit
        ref: "tests/FloatingWatch.Tests/SingleInstanceTests.cs#UnsafeOrOversizedDebugTestScopeIsIgnored"
        status: pass
      - kind: unit
        ref: "tests/FloatingWatch.Tests/SingleInstanceTests.cs#DistinctSessionOrUserNamesAreIndependent"
        status: pass
      - kind: unit
        ref: "tests/FloatingWatch.Tests/SingleInstanceTests.cs#LockPrimitiveDoesNotCreateFilesOrSettings"
        status: pass
    human_judgment: true
    rationale: "A real launch from another Windows session or under another user is not available in this environment (explicitly allowed by the plan); name difference by sessionId/SID and absence of Global\\ are proven by unit tests."
  - id: D3
    description: "Simultaneous start leaves exactly one live instance with the only clock window pair; the loser exits 0 without windows; launch after Exit/close and after Kill succeeds immediately with no delay or manual reset"
    requirement: "RUN-01"
    verification:
      - kind: integration
        ref: "tests/FloatingWatch.Tests/SingleInstanceProcessTests.cs#SimultaneousLaunchesLeaveExactlyOneInstance"
        status: pass
      - kind: integration
        ref: "tests/FloatingWatch.Tests/SingleInstanceProcessTests.cs#CrashReleasesLockImmediately"
        status: pass
      - kind: integration
        ref: "tests/FloatingWatch.Tests/SingleInstanceProcessTests.cs#SecondInstanceExitsQuietlyWithoutTouchingFirstOrSettings (CloseMainWindow then immediate relaunch)"
        status: pass
      - kind: unit
        ref: "tests/FloatingWatch.Tests/SingleInstanceTests.cs#TryAcquireRejectsSecondOwnerUntilDisposedAndAllowsReacquire"
        status: pass
    human_judgment: false
  - id: D4
    description: "Release build ignores FLOATINGWATCH_TEST_INSTANCE_SCOPE: two Release launches with different values in one session still give one instance, the second exits 0 without windows; published exe starts and relaunches after close"
    requirement: "RUN-01"
    verification:
      - kind: manual_procedural
        ref: "docs/BUILD.md#Фактические-результаты-RUN-01 (Release smoke on clean-snapshot .artifacts\\publish\\FloatingWatch.exe)"
        status: pass
    human_judgment: true
    rationale: "Release smoke is not part of the daily automated test run (per plan); commands and actual results are recorded in docs/BUILD.md."
  - id: D5
    description: "docs/BUILD.md documents RUN-01 behavior, session scope, Exit/Kill release, Debug-only test variable, manual checklist, D-17 outside-comparison status and actual clean-snapshot verification facts"
    requirement: "RUN-01"
    verification:
      - kind: manual_procedural
        ref: "docs/BUILD.md (sections 'Запуск одного экземпляра (RUN-01)' and 'Фактические результаты RUN-01')"
        status: pass
    human_judgment: true
    rationale: "Documentation accuracy is human-judged; the numbers were taken from the clean-snapshot logs listed below."

duration: 25 min
completed: 2026-12-22
status: complete
---

# Phase 5 Plan 05-07: RUN-01 — one clock instance per Windows user session — Summary

**Session/SID-scoped `Local\` named mutex in `App.OnStartup` makes a second clock copy exit silently with code 0 before any window or settings access, while Exit/close/Kill release the name immediately.**

## Performance

- **Duration:** 25 min
- **Started:** 2026-12-22T17:39:06Z (plan ledger created 20:39:06+03)
- **Completed:** 2026-12-22T18:05Z
- **Tasks:** 3/3
- **Files changed:** 6 (2 new production files + App.xaml edit, 2 new test files, docs/BUILD.md)
- **Measured commits:** 5 in `c6c1da0..c843e75` (`git rev-list --count`); the SUMMARY metadata commit is the sixth and is not included in this count.

## Accomplishments

- **RUN-01 guard implemented as the tracer slice.** `App.xaml` no longer has `StartupUri`; `App.OnStartup` acquires `SingleInstanceLock` before `base.OnStartup`, `MainWindow` and any `SettingsStore`; a failed acquisition sets `ShutdownMode.OnExplicitShutdown` and calls `Shutdown(0)` with no window, message, dialog, logging or settings access. `App.OnExit` disposes the lock on the UI thread; an exception during window creation releases the lock and rethrows. Normal processes release via `ReleaseMutex` + handle close; the OS closes the handle on Kill/crash.
- **Scope is exactly one Windows user session.** Name format: `Local\FloatingWatch.Instance.<SessionId>.<SID>` from `Process.GetCurrentProcess().SessionId` and `WindowsIdentity.GetCurrent().User`; fallback is a sanitized domain-user name. No `Global\` prefix. `BuildName(sessionId, userScope)` is explicit and never reads the environment. `FLOATINGWATCH_TEST_INSTANCE_SCOPE` is read only in `#if DEBUG`, validated as 1–64 ASCII letters/digits/hyphen, and invalid values are ignored.
- **Proof on the real exe.** 13 SingleInstance tests: 8 unit tests (name/scope/primitive/Debug suffix) and 5 process tests (repeat, first window/settings untouched, settings file held `FileShare.None`, simultaneous launches, Kill then immediate relaunch). Traces: two RED→GREEN cycles and a docs/verification task. The full suite ended at **214 total, failed 0, succeeded 214, skipped 0** both in the main tree and in a clean snapshot of the code HEAD.
- **Release protection proven by smoke.** A Release publish (clean snapshot `.artifacts\publish\FloatingWatch.exe`) launched first with `release-scope-a`, then a second with a different `release-scope-b`: second exited 0 with empty stdout/stderr and zero visible windows; first stayed alive with identical window handles/bounds and identical settings bytes; after close, relaunch worked. `docs/BUILD.md` records behavior, scope, release semantics, manual checklist, D-17 outside-comparison note and actual facts.
- **No SAVE-04/comparison changes.** `git diff --stat c6c1da0..c843e75 -- docs/benchmarks/05 README.md` is empty; `src/FloatingWatch.Core`, `MainWindow.xaml.cs`, `SettingsStore`, SAVE-04 tests, protocol/preflight/comparison.json/run.json were not modified. RUN-01 is after both benchmarks and outside comparison (D-17).

## TDD Gate Compliance

`workflow.tdd_mode` is not set in `.planning/config.json`, so no `gsd_run check tdd-red-evidence` gate was available; the two TDD tasks were driven by actual RED→GREEN runs recorded below.

### Task 1 (`type="tracer" tdd="true"`)

- **RED — `c62e88e`** `test(05-07): add failing tracer scenario for second instance`.
  - Command: `dotnet test --project tests\FloatingWatch.Tests\FloatingWatch.Tests.csproj --no-build --no-restore --filter "FullyQualifiedName~SingleInstanceProcessTests.SecondInstanceExitsQuietlyWithoutTouchingFirstOrSettings" --output Detailed` → exit 2.
  - Target test executed and failed on its assertion, not on compile/setup: `second instance: the process did not exit within 10 s and had 2 visible window(s): 0x720636 class=HwndWrapper[FloatingWatch;…]; 0x79071C class=Static.`
  - Semantic assessment: the first instance had already reached stable visible windows + settings; the target assertion proves the second copy was a fully working second clock before the guard. Valid assertion-RED for the planned behavior. (An earlier helper bug — record equality over `byte[]` — was fixed before this log and is not counted as RED.)
  - Evidence log: `C:\Users\User\AppData\Local\Temp\fw05-run01\logs\task1-red-test.log`.
- **GREEN — `f1bef64`** `feat(05-07): guard clock startup with session-scoped single-instance mutex`. Both process tests pass (2/2), full suite 203/203, `build -warnaserror` 0 warnings/0 errors. Then the tracer feedback gate re-ran the automated verify end-to-end after the commit: build OK, full suite **203 total, 0 failed, 0 skipped, 3m 08s 519ms** → `⚡ Tracer verified end-to-end — expanding`.
- **REFACTOR:** not needed (no separate commit).

### Task 2 (`tdd="true"`)

- **RED — `c18aa08`** `test(05-07): add scope, race, crash and locked-settings regressions`.
  - The commit adds `SingleInstanceTests.cs` (8 unit tests) and three process tests (locked settings, simultaneous launches, Kill/relaunch).
  - Command: `dotnet build FloatingWatch.slnx --no-restore -warnaserror` → non-zero; errors CS0117: `'SingleInstanceLock' does not contain a definition for 'BuildName'` / `'CurrentName'`. **This is a test-first compile-RED, not an assertion-RED**, because the Task 1 tracer had already implemented the guard behavior; the task's new explicit name-factory/validation API did not exist yet. Disclosed as a process deviation below.
  - Evidence log: `C:\Users\User\AppData\Local\Temp\fw05-run01\logs\task2-red-build.log`.
- **GREEN — `ae8f928`** `feat(05-07): expose explicit lock scope and validate Debug test scope`. SingleInstance filter: **13/13 passed (5 process + 8 unit, 10s 023ms)**; full suite **214 total, 0 failed, 0 skipped, 3m 15s 669ms**; Release publish + smoke pass.
- **REFACTOR:** not needed (no separate commit).

## Task Commits

1. **Task 1 — RED:** `c62e88e` `test(05-07): add failing tracer scenario for second instance`
2. **Task 1 — GREEN:** `f1bef64` `feat(05-07): guard clock startup with session-scoped single-instance mutex`
3. **Task 2 — RED:** `c18aa08` `test(05-07): add scope, race, crash and locked-settings regressions`
4. **Task 2 — GREEN:** `ae8f928` `feat(05-07): expose explicit lock scope and validate Debug test scope`
5. **Task 3:** `c843e75` `docs(05-07): document RUN-01 single-instance behavior and verification`

**Plan metadata:** final `docs(05-07): complete RUN-01 single-instance plan` commit containing this SUMMARY (sixth commit; see `git log -1`).

## Files Created/Modified

- `src/FloatingWatch/SingleInstanceLock.cs` (new) — `TryAcquireCurrent`, explicit `BuildName(sessionId, userScope)`, `CurrentName()`, testable `TryAcquire(name)`, Debug-only validated suffix, idempotent `Dispose` that calls `ReleaseMutex` and closes the handle.
- `src/FloatingWatch/App.xaml.cs` (new) — composition root: acquire before `base.OnStartup`/`MainWindow`, silent `Shutdown(0)` when already running, release on exception and in `OnExit`.
- `src/FloatingWatch/App.xaml` (modified) — removed `StartupUri="MainWindow.xaml"`; kept `ShutdownMode="OnMainWindowClose"`.
- `tests/FloatingWatch.Tests/SingleInstanceTests.cs` (new) — 8 unit tests for Local/session/SID naming, environment independence, Debug suffix validation, acquire/reacquire/idempotent Dispose, independent scopes and no files.
- `tests/FloatingWatch.Tests/SingleInstanceProcessTests.cs` (new) — real-exe scenario helper and 5 tests: quiet second copy, first window/settings untouched, exclusively locked settings, simultaneous launches, Kill release. All classes `[DoNotParallelize]`; temp APPDATA and unique Debug scope per scenario; only own PIDs killed and own temp dirs deleted.
- `docs/BUILD.md` (modified) — RUN-01 section (behavior, scope, release, Release publish command, manual checklist, D-17 outside comparison) and `## Фактические результаты RUN-01` (clean-snapshot facts).

## Verification Evidence

| Check | Result |
|---|---|
| Working tree: `dotnet build FloatingWatch.slnx --no-restore -warnaserror` | exit 0; 0 warnings, 0 errors |
| Working tree Task 1 full test | `total: 203`, `failed: 0`, `succeeded: 203`, `skipped: 0`, `duration: 3m 49s 363ms` |
| Working tree Task 2 full test | `total: 214`, `failed: 0`, `succeeded: 214`, `skipped: 0`, `duration: 3m 15s 669ms` |
| Clean snapshot (`git archive HEAD` at `ae8f928`, zip sha256 `E96B7136…0746`) in `C:\Users\User\AppData\Local\Temp\fw05-benchmark\baseline\run-01-final`: SDK | `dotnet --version` → `11.0.100` |
| Clean snapshot locked restore | `dotnet restore FloatingWatch.slnx --locked-mode --source https://api.nuget.org/v3/index.json` exit 0; 4 projects restored |
| Clean snapshot strict build | exit 0; 0 warnings, 0 errors |
| Clean snapshot full test | `total: 214`, `failed: 0`, `succeeded: 214`, `skipped: 0`, `duration: 3m 17s 789ms` |
| Clean snapshot Release publish | exit 0; `.artifacts\publish\FloatingWatch.exe` exists (74 240 bytes, sha256 `BDB14AE4…F344`) |
| Release smoke (clean snapshot publish, temp APPDATA) | first PID 6828 showed clock pair `0x13D070C`/`0x1A5070E`, rect `1844,24,2024,100`; second PID 21452 with different `FLOATINGWATCH_TEST_INSTANCE_SCOPE` (`release-scope-a` vs `release-scope-b`) exited 0, stdout len 0, stderr len 0, visible windows 0; first alive with unchanged windows and identical settings bytes; `CloseMainWindow` → first exit 0; relaunch after close opened windows |
| Release smoke (working-tree Release publish, source `ae8f928`) | same result: second PID 23900 exit 0, empty stdout/stderr, 0 windows; first PID 8608 alive and unchanged; relaunch OK |
| SAVE-04 regressions in the clean run | passed, e.g. `ExitAndRelaunchRestoreBothSavedDimensionsAtSameDpi`, `TooLargeSavedSizeIsFittedPersistedAndDoesNotGrowOnLargerScreen`, `ExtremeAspectSizeFitsToPersistableDipAndSurvivesRelaunch`, `ClosingClockWithOpenSettingsPersistsSelectedSize`, `RestoredNonPresetSizeIsExactAndSizeControlHasNoFalseSelection` |
| Benchmark evidence untouched | `git diff --stat c6c1da0..c843e75 -- docs/benchmarks/05 README.md` empty |

All 13 passed SingleInstance tests are listed in `docs/BUILD.md` (`## Фактические результаты RUN-01`). Logs: `C:\Users\User\AppData\Local\Temp\fw05-run01\logs\` (`task1-*`, `task2-*`, `final-*`). No failed or skipped tests in any counted run.

## Decisions Made

- Guard on mutex **existence** (`createdNew`), not on ownership: the second copy never waits, never signals, never activates the first; it closes its handle and calls `Shutdown(0)`.
- Name includes **both** process SessionId and user SID in the `Local\` namespace; no machine-global lock; fallback scope is `user-<sanitized domain-user>` if the SID is unavailable.
- Test suffix is defense-in-depth for test isolation only: `#if DEBUG`, `[A-Za-z0-9-]{1,64}`, invalid ignored; Release never reads the variable; the production factory takes no suffix argument.
- `App.OnStartup` owns ordering/lifetime; a window-construction failure releases the lock before rethrow; `OnExit` releases on the UI thread; idempotent `Dispose`.
- Existing `MainWindow` constructors, `SettingsStore`, SAVE-04 snapshot logic and benchmark artifacts were left untouched.

## Deviations from Plan

No product-scope deviation: all required artifacts and behaviors were implemented and verified. Process notes:

1. **Task 2 RED was a compile-first test commit, not an assertion-RED** (`c18aa08`): the Task 1 tracer already implemented the guard, so the new unit tests first needed the planned explicit `BuildName` / `CurrentName` / `TryAcquire(name)` API and Debug-scope validation; the build failed with CS0117 until GREEN `ae8f928`. Recorded in the TDD section above; no `tdd_mode` machine gate was enabled.
2. **Main-tree Release smoke published to `C:\Users\User\AppData\Local\Temp\fw05-run01\release-publish`** instead of `.artifacts/publish` (same Release source); the clean-snapshot smoke used the plan's `.artifacts/publish`. Both results were recorded.
3. **Per the lead's explicit instruction, `.planning/STATE.md`, `ROADMAP.md`, `REQUIREMENTS.md` (and comparison.json/README/other plans) were not edited**; only `docs/BUILD.md` and this SUMMARY were added outside source/tests. State/progress updates are left to the lead / 05-08.
4. **Environment-only workarounds:** Windows PowerShell 5.1 had script execution disabled (smoke run with `-ExecutionPolicy Bypass`) and lacks `Process.Kill(bool)`. The first smoke script left its relaunch process alive; it was killed by its verified PID, the script was fixed, and the clean-snapshot smoke completed with no leftover processes. No repository files were affected.

**Total deviations:** 0 product auto-fixes; 4 process notes.

## Issues Encountered

- Before the valid Task 1 RED, a test-helper record compared `byte[]` settings by reference, so stability never converged; fixed to `SequenceEqual` before capturing RED. Not counted as RED/GREEN.
- `gsd_run` is not on PATH in this environment and `langwatch` is absent; per the plan's own note this is expected for the main worktree, so no attribution command was run.
- The Release smoke script needs `powershell.exe -NoProfile -ExecutionPolicy Bypass -File` because script execution is restricted; recorded above.

## User Setup Required

None — no external services or configuration needed.

## Limitations

- A real launch from **another Windows session or another user** was not executed (not available in this environment, as the plan anticipates). The name difference by sessionId/SID and the absence of `Global\` are proven by unit tests; the production name uses the real `Process.SessionId` and SID from `WindowsIdentity.GetCurrent().User`.
- The guard covers same-session/same-user copies; it is not a security boundary against a hostile process that opens the same mutex name with different handle rights. That is outside RUN-01's threat model (ASVS L1; no new surface).
- `docs/BUILD.md` facts refer to code HEAD `ae8f9281f791214a42ce93531a71731543dbbc88`; the docs commit `c843e75` adds only `docs/BUILD.md`, so the verified code is unchanged.

## Next Phase Readiness

- RUN-01 is complete; 05-08 (README/final verification) remains the only open plan in phase 05.
- Clean-snapshot evidence and commands are in `docs/BUILD.md` and the temp logs; benchmark evidence (`docs/benchmarks/05/**`, `comparison.json`, `run.json`) is unchanged by this plan.
- State/roadmap/requirements progress updates and any wave integration are for the lead/orchestrator.

---

*Phase: 05-vosstanovlenie-razmera-i-sravnenie-zapuskov*
*Completed: 2026-12-22*

## Self-Check: PASSED

- [x] All created files exist: `src/FloatingWatch/SingleInstanceLock.cs`, `src/FloatingWatch/App.xaml.cs`, `tests/FloatingWatch.Tests/SingleInstanceTests.cs`, `tests/FloatingWatch.Tests/SingleInstanceProcessTests.cs`; modified `src/FloatingWatch/App.xaml`, `docs/BUILD.md`.
- [x] All task commits are ancestors of HEAD: `c62e88e`, `f1bef64`, `c18aa08`, `ae8f928`, `c843e75`.
- [x] `App.xaml` has no `StartupUri`; `App.OnStartup` takes the lock before `MainWindow`; `OnExit` releases it; only `Local\` name prefix exists.
- [x] Full clean-snapshot run: 214 total, failed 0, skipped 0; Release publish exists; Release smoke passed with two different test-scope values.
- [x] Benchmark/comparison files untouched; SAVE-04 tests pass in the same clean run.
- [x] SUMMARY frontmatter `requirements-completed: [RUN-01]` matches the plan's `requirements`.
