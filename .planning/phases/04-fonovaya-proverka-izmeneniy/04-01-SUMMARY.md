---
phase: 04-fonovaya-proverka-izmeneniy
plan: '01'
subsystem: watcher
tags: [dotnet, watcher, filesystemwatcher, sha256, jsonl, mstest, tdd]
requires:
  - phase: 03-vozvrat-k-nastroykam
    provides: "Existing Core/WPF/test solution, locked SDK 11.0.100 build-and-test workflow and the SettingsProcessTests real-process pattern"
provides:
  - "FloatingWatch.Watcher console exe: watch --config loads JSON, debounces FileSystemWatcher events, checks a SHA-256 snapshot fingerprint and runs restore, build, test sequentially"
  - "JSONL journal (watcher.started, episode.opened, verification.completed, episode.closed) plus stdout/stderr result lines"
  - "WatchScope.cs (WatchedPathFilter, SnapshotFingerprint, Debouncer) and WatcherLoop.cs used by Program.cs"
  - "WatcherChangeDetectionTests and three serial real-process WatcherProcessTests scenarios with command stubs"
affects: [04-02, 04-03, 04-04, AUTO-01, AUTO-02]
actuals:
  tokens: 19546
  tasks: 2
  commits: 4
tech-stack:
  added: []
  patterns:
    - "Injectable TimeProvider for timestamps, debounce decisions and step durations"
    - "Content-addressed snapshot fingerprint (ordinal-sorted relative path, length, SHA-256 content)"
    - "Process steps launched with ProcessStartInfo.ArgumentList, async stdout/stderr tail and process-tree kill on timeout"
    - "JSONL journal written with UTF-8 without BOM and Flush(flushToDisk: true) after every line"
key-files:
  created:
    - src/FloatingWatch.Watcher/FloatingWatch.Watcher.csproj
    - src/FloatingWatch.Watcher/Program.cs
    - src/FloatingWatch.Watcher/WatchScope.cs
    - src/FloatingWatch.Watcher/WatcherLoop.cs
    - tests/FloatingWatch.Tests/WatcherChangeDetectionTests.cs
    - tests/FloatingWatch.Tests/WatcherProcessTests.cs
  modified:
    - FloatingWatch.slnx
    - tests/FloatingWatch.Tests/FloatingWatch.Tests.csproj
    - tests/FloatingWatch.Tests/packages.lock.json
key-decisions:
  - "04-01 keeps a single watcher loop: verification is strictly sequential and an edit during verification only marks pending work, producing one follow-up pass when the recomputed fingerprint differs"
  - "The fingerprint is the last checked fingerprint for both success and terminal verification failure, so identical content is never re-verified in this plan"
  - "WatchedPathFilter always excludes bin, obj, .git, .artifacts, artifacts, .vs and reserved journal.jsonl, state.json and watcher.lock files, independent of configured excludes, plus the configured stateDirectory"
  - "repair.command only accepts null in 04-01; external repair is intentionally not implemented or invoked"
  - "Configuration model and loader stay in Program.cs for this plan; strict configuration and SDK probing are left to 04-02"
patterns-established:
  - "Process stubs: .cmd scripts in %TEMP% append to a marker file and block on a gate file to hold verification open"
  - "Journal assertions poll a shared-read journal with time-bounded waits and fail fast when the watcher exits"
requirements-completed: [AUTO-01]
coverage:
  - id: D1
    description: "New FloatingWatch.Watcher net11.0 exe is wired into the solution and the test project"
    requirement: "AUTO-01"
    verification:
      - kind: integration
        ref: "dotnet build FloatingWatch.slnx --no-restore -warnaserror (0 warnings, 0 errors)"
        status: pass
    human_judgment: false
  - id: D2
    description: "One edit of a temporary root runs restore, build and test once in order and writes watcher.started, episode.opened, verification.completed and episode.closed with a VERIFICATION PASSED stdout line"
    requirement: "AUTO-01"
    verification:
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherProcessTests.cs#WatcherVerifiesSingleCodeEditOnceAndReportsResult"
        status: pass
    human_judgment: false
  - id: D3
    description: "A failing test step records passed=false, failedStep=test, outcome=verification-failed, prints VERIFICATION FAILED to stderr, keeps the process alive and accepts the next edit"
    requirement: "AUTO-01"
    verification:
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherProcessTests.cs#WatcherVerifiesSingleCodeEditOnceAndReportsResult"
        status: pass
    human_judgment: false
  - id: D4
    description: "Same-bytes rewrites, bin/obj build output, state-directory files and repeated events do not start another verification"
    requirement: "AUTO-01"
    verification:
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherProcessTests.cs#BuildOutputAndDuplicateWritesDoNotStartAnotherVerification"
        status: pass
    human_judgment: false
  - id: D5
    description: "An edit during a running verification produces exactly one follow-up verification with a different fingerprint after the current pass finishes"
    requirement: "AUTO-01"
    verification:
      - kind: integration
        ref: "tests/FloatingWatch.Tests/WatcherProcessTests.cs#EditDuringVerificationRunsOneFollowUpVerification"
        status: pass
    human_judgment: false
  - id: D6
    description: "WatchedPathFilter accepts only configured source paths and rejects build/git/artifacts/state/journal/lock noise even inside watched directories"
    requirement: "AUTO-01"
    verification:
      - kind: unit
        ref: "tests/FloatingWatch.Tests/WatcherChangeDetectionTests.cs#WatchFilterAcceptsOnlyConfiguredSourcePaths"
        status: pass
    human_judgment: false
  - id: D7
    description: "SnapshotFingerprint changes on watched content change or deletion and stays identical on same-byte rewrites and excluded-file writes"
    requirement: "AUTO-01"
    verification:
      - kind: unit
        ref: "tests/FloatingWatch.Tests/WatcherChangeDetectionTests.cs#SnapshotFingerprintTracksOnlyWatchedContent"
        status: pass
    human_judgment: false
  - id: D8
    description: "Debouncer restarts its quiet window on every burst event using supplied timestamps only and completes one window per burst"
    requirement: "AUTO-01"
    verification:
      - kind: unit
        ref: "tests/FloatingWatch.Tests/WatcherChangeDetectionTests.cs#DebouncerOpensOneWindowForABurst"
        status: pass
    human_judgment: false
duration: 9 min
completed: 2026-12-22
status: complete
commits: 4
plan_head_before: e99ec7e0b6ad6ac80c75d104144fb03cbbd7a1ad
plan_head_after: acd72918fbdff42b856fc66a45673e958b044e1d
---

# Phase 04 Plan 01: Сквозной watcher и границы правки Summary

**FloatingWatch.Watcher наблюдает настроенные исходники, объединяет серию правок, один раз последовательно выполняет restore → build → test и пишет JSONL-журнал и результат в stdout/stderr; шум сборки, повторы и собственные файлы проверку не запускают.**

## Performance

- **Duration:** 9 min
- **Started:** 2026-12-22T13:28:26+03:00
- **Completed:** 2026-12-22T13:38:00+03:00
- **Tasks:** 2 (both TDD: RED + GREEN commits)
- **Files changed:** 9 (6 created, 3 modified)
- **Actual estimate-scale tokens:** 19 546 (78 185 added chars / 4 over `e99ec7e..acd7291`; plan estimate was 60 000)

## Accomplishments

- Added `src/FloatingWatch.Watcher/FloatingWatch.Watcher.csproj` (`Microsoft.NET.Sdk`, `net11.0`, `Exe`, nullable, implicit usings, no WPF, no packages) and wired it into `FloatingWatch.slnx` (`/src/`) and the test project.
- `Program.cs`: `watch [--config <path>]` (default `watcher.json`), UTF-8 console output, exit code 0 on Ctrl+C cancellation, 2 for usage/configuration/state errors, 1 for unexpected errors, plus the permissive 04-01 configuration loader (root, watch, excludeDirectories, debounceMilliseconds, stateDirectory, verification, repair). Empty `verification.steps` synthesizes locked restore / build / test with the resolved dotnet path; `repair.command` accepts only null.
- `WatcherLoop.cs`: subscribes `FileSystemWatcher` to directories of `watch` entries (file entries use their parent directory), listens to Changed/Created/Deleted/Renamed, filters with `WatchedPathFilter`, debounces every event, computes `SnapshotFingerprint` after the quiet window, skips an unchanged fingerprint, runs steps sequentially with `ProcessStartInfo` (`UseShellExecute=false`, redirected stdout/stderr, `ArgumentList`, working directory = root), stops at the first non-zero exit, kills the process tree on timeout and keeps only an 8192-character output tail per step.
- `WatchScope.cs`: `WatchedPathFilter`, `SnapshotFingerprint`, `Debouncer` — pure timestamp logic, ordinal-sorted relative paths, SHA-256 of path+length+content, access errors skipped, reparse points not traversed, state directory/journal/state/lock/reserved noise directories rejected even inside a watched directory.
- Journal `artifacts/watcher/journal.jsonl` (UTF-8 without BOM, one JSON object per line, flushed to disk after each line) with the required fields and a unique 12-hex `episodeId`; named results go to stdout (`VERIFICATION PASSED episode=<id>`) or stderr (`VERIFICATION FAILED episode=<id> step=<kind>`). The process stays alive after a failure.
- Added `WatcherChangeDetectionTests` (3 unit tests) and `WatcherProcessTests` (3 serial `[DoNotParallelize]` real-process scenarios with `.cmd` stubs under `%TEMP%`; no real `dotnet build`/`dotnet test` is invoked by stubs).

## Task Commits

Each task was committed with explicit TDD RED and GREEN commits:

1. **Task 1 RED: add failing watcher process scenario** — `31e02e5` (test)
2. **Task 1 GREEN: add watcher process and verification loop** — `3564b38` (feat)
3. **Task 2 RED: add watcher change-detection coverage** — `3c78e8e` (test)
4. **Task 2 GREEN: extract watch scope and harden change detection** — `acd7291` (feat)

**Plan metadata:** final `docs(04-01): complete watcher verification plan` commit containing this SUMMARY (see `git log -1`).

### TDD evidence

- **Task 1 RED** (`31e02e5`): built successfully; full run `total: 110, failed: 1` — `WatcherVerifiesSingleCodeEditOnceAndReportsResult` failed on its assertion because the built watcher exe did not exist yet. **GREEN** (`3564b38`): `total: 110, succeeded: 110`.
- **Task 2 RED** (`3c78e8e`): built successfully; full run `total: 115, failed: 2, succeeded: 113` — `WatchFilterAcceptsOnlyConfiguredSourcePaths` failed on the state-file/journal exclusion assertions (line 58) and `SnapshotFingerprintTracksOnlyWatchedContent` failed on excluded writes changing the hash (line 97). `DebouncerOpensOneWindowForABurst`, `BuildOutputAndDuplicateWritesDoNotStartAnotherVerification` and `EditDuringVerificationRunsOneFollowUpVerification` were already green because Task 1's planned loop already requires debounce and follow-up behavior; they are retained as regression coverage. **GREEN** (`acd7291`): `total: 115, succeeded: 115, failed: 0, skipped: 0`.

## Files Created/Modified

- `src/FloatingWatch.Watcher/FloatingWatch.Watcher.csproj` — net11.0 exe project, `InternalsVisibleTo("FloatingWatch.Tests")`.
- `src/FloatingWatch.Watcher/Program.cs` — CLI parsing, configuration model/loader, loop creation, Ctrl+C handling, exit codes.
- `src/FloatingWatch.Watcher/WatchScope.cs` — `WatchedPathFilter`, `SnapshotFingerprint`, `Debouncer`.
- `src/FloatingWatch.Watcher/WatcherLoop.cs` — sequential watch/verify loop, process step runner, `JournalWriter`, stdout/stderr reporting.
- `tests/FloatingWatch.Tests/WatcherChangeDetectionTests.cs` — filter, fingerprint and time-only debounce tests.
- `tests/FloatingWatch.Tests/WatcherProcessTests.cs` — three real-process scenarios with temp roots and command stubs.
- `FloatingWatch.slnx` — watcher project added under `/src/`.
- `tests/FloatingWatch.Tests/FloatingWatch.Tests.csproj` — `ProjectReference` to the watcher.
- `tests/FloatingWatch.Tests/packages.lock.json` — only the new `floatingwatch.watcher` Project entry (no package versions changed).

## Commands and Verification

Commands used from the repository root with the pinned SDK (`C:\Users\User\.dotnet-sdk-11.0.100\dotnet.exe`):

```text
dotnet --version
  -> 11.0.100
dotnet restore FloatingWatch.slnx --locked-mode --source https://api.nuget.org/v3/index.json
  -> restored 4 projects, success
dotnet build FloatingWatch.slnx --no-restore -warnaserror
  -> Build succeeded. 0 Warning(s), 0 Error(s)
dotnet test --solution FloatingWatch.slnx --no-build --no-restore --output Detailed
  -> total: 115, failed: 0, succeeded: 115, skipped: 0, duration: 29s 483ms
```

Final watcher test results (all passed):

| Test | Time |
|---|---|
| `WatcherChangeDetectionTests.WatchFilterAcceptsOnlyConfiguredSourcePaths` | 33 ms |
| `WatcherChangeDetectionTests.SnapshotFingerprintTracksOnlyWatchedContent` | 38 ms |
| `WatcherChangeDetectionTests.DebouncerOpensOneWindowForABurst` | 2 ms |
| `WatcherProcessTests.WatcherVerifiesSingleCodeEditOnceAndReportsResult` | 1 s 465 ms |
| `WatcherProcessTests.BuildOutputAndDuplicateWritesDoNotStartAnotherVerification` | 2 s 153 ms |
| `WatcherProcessTests.EditDuringVerificationRunsOneFollowUpVerification` | 2 s 876 ms |

Additional manual smoke in `%TEMP%` (not a repository test): no-args usage exit code `2`; missing config exit code `2`; success scenario wrote restore/build/test markers once, the journal below and `VERIFICATION PASSED episode=f57a6a87e0fb`; a timeout scenario (`test` stub looping, `timeoutSeconds=1`) produced `timedOut=true`, `exitCode=-1`, `passed=false`, `failedStep=test`, `outcome=verification-failed` in about 1.1 s and the watcher remained alive. Both smoke processes and temp roots were removed.

## Journal Example (actual smoke run)

```jsonl
{"event":"watcher.started","at":"2026-12-22T10:35:28.6071169Z","pid":7884,"root":"C:\\Users\\User\\AppData\\Local\\Temp\\FloatingWatch-Smoke-1f6a18eb4412443582eeb5ee88308db8"}
{"event":"episode.opened","at":"2026-12-22T10:35:28.9420830Z","episodeId":"f57a6a87e0fb","fingerprint":"546bd12e0db96d79c725d82995ed5fc69660d4be91b199de8b262f79d8a522d7"}
{"event":"verification.completed","at":"2026-12-22T10:35:29.1175712Z","episodeId":"f57a6a87e0fb","check":"initial","passed":true,"failedStep":null,"steps":[{"kind":"restore","exitCode":0,"timedOut":false,"durationMs":61,"outputTail":""},{"kind":"build","exitCode":0,"timedOut":false,"durationMs":53,"outputTail":""},{"kind":"test","exitCode":0,"timedOut":false,"durationMs":49,"outputTail":"test-output\n"}]}
{"event":"episode.closed","at":"2026-12-22T10:35:29.1408757Z","episodeId":"f57a6a87e0fb","outcome":"succeeded","attemptsUsed":0,"message":"Verification passed."}
```

Timeout smoke journal tail:

```jsonl
{"event":"verification.completed","at":"2026-12-22T10:35:36.0554543Z","episodeId":"0f3113ae5cc0","check":"initial","passed":false,"failedStep":"test","steps":[{"kind":"restore","exitCode":0,"timedOut":false,"durationMs":58,"outputTail":""},{"kind":"build","exitCode":0,"timedOut":false,"durationMs":56,"outputTail":""},{"kind":"test","exitCode":-1,"timedOut":true,"durationMs":1080,"outputTail":""}]}
{"event":"episode.closed","at":"2026-12-22T10:35:36.0730071Z","episodeId":"0f3113ae5cc0","outcome":"verification-failed","attemptsUsed":0,"message":"Verification failed at step test."}
```

## Decisions Made

- One loop owns the debounce window, pending state and verification; events arriving during verification only update the debouncer and semaphore, and the loop recomputes the fingerprint after the pass finishes.
- `_lastCheckedFingerprint` is updated after both success and terminal verification failure, proving that repeating the same content does not start a new pass.
- Built-in noise directories and reserved file names are always excluded by the filter in addition to configured excludes, so a nested `stateDirectory` or a `journal.jsonl` inside `src` cannot feed the fingerprint.
- Kept the 04-01 configuration model/loader in `Program.cs` as the plan allows; strict unknown-field validation, SDK version probing and `WatcherConfiguration.cs` are left to 04-02.
- Did not implement or call repair, state persistence, lock acquisition or test-summary classification; those belong to 04-02, 04-03 and 04-04.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 3 - Blocking] Added the watcher project entry to the test packages lock file**
- **Found during:** Task 1 GREEN (`dotnet restore --locked-mode` after adding the project reference)
- **Issue:** `NU1004`: a new project reference to `FloatingWatch.Watcher` makes the existing test `packages.lock.json` inconsistent in locked mode, so restore/build could not proceed.
- **Fix:** ran `dotnet restore FloatingWatch.slnx --force-evaluate --source https://api.nuget.org/v3/index.json`; the only diff in the lock file is `"floatingwatch.watcher": { "type": "Project" }`. No package is added, removed or version-changed.
- **Files modified:** `tests/FloatingWatch.Tests/packages.lock.json`
- **Verification:** subsequent `dotnet restore FloatingWatch.slnx --locked-mode --source https://api.nuget.org/v3/index.json` succeeds; `git diff` shows 3 added lines only.
- **Committed in:** `3564b38` (Task 1 GREEN commit)

---

**Total deviations:** 1 auto-fixed (1 blocking)
**Impact on plan:** Required for the explicit `ProjectReference` wiring in 04-01; no dependency versions changed and no package was added.

## Issues Encountered

- Task 2 RED was only partially red: the debounce and both follow-up process scenarios already passed because Task 1's required loop implements debounce and one-follow-up-pass behavior. The two change-detection tests still failed on the intended assertions, and Task 2 GREEN hardened the filter/fingerprint and extracted the files.
- No blocking issues, auth gates or user setup remained.

## User Setup Required

None — no external service configuration or manual secrets are required.

## Next Phase Readiness

- The watcher process, sequential verification loop, journal writer, filter, fingerprint and debouncer are in place for 04-02 (`WatcherConfiguration`, `ProcessCommand`, `RepairCoordinator`) to build on.
- `repair.command` is deliberately still null-only; `journal.jsonl`, `state.json` and `watcher.lock` are already reserved/excluded by the path filter.
- The only out-of-plan files touched are the lock-file project entry above; Core, WPF and existing settings behavior are unchanged.

## Self-Check: PASSED

- Created/modified files verified on disk (all 9 files plus this SUMMARY).
- Commits `31e02e5`, `3564b38`, `3c78e8e` and `acd7291` verified as ancestors of HEAD.
- No stub/TODO/FIXME markers found in the new watcher source or tests.
- `STATE.md`, `ROADMAP.md`, `CONTEXT.md` and other plans were not modified.
