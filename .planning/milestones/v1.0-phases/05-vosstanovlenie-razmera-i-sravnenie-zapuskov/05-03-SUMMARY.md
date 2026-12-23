---
phase: 05-vosstanovlenie-razmera-i-sravnenie-zapuskov
plan: '03'
subsystem: benchmarking
tags: [benchmark, base-tag, protocol, token-accounting, preflight-passed, dsh-session-log, headless-repair]
requires:
  - phase: 05-vosstanovlenie-razmera-i-sravnenie-zapuskov
    provides: "05-01/05-02 WR-01–WR-04 watcher fixes and tests"
provides:
  - "Annotated tag bench-05-base on 7561498e4134009d13859b0580a8a2e5a143af20; clean archive verified restore/build/157 tests/publish"
  - "docs/benchmarks/05/protocol.md — frozen common SAVE-04 task, checks, review, roles/models/environment, watcher, isolation, accounting, run.json schema, winner rule, six unresolved assumptions"
  - "docs/benchmarks/05/preflight.json — status passed with actual DSH usage records for all seven roles, reconciliation and two-interval boundary proof, and a verified headless watcher repair probe"
affects: [phase-05, 05-04, 05-05, 05-06]
actuals:
  tokens: 21464
  tasks: 3
  commits: 6
plan_head_before: 7561498e4134009d13859b0580a8a2e5a143af20
plan_head_after: e9e15a194b27b5eb77b019b0f50d2c2592d06a2b

tech-stack:
  added: []
  patterns:
    - "Annotated tag on main HEAD before any 05-03 edit; git archive zip unpacked to temp clean snapshot; verify with pinned SDK 11.0.100"
    - "DSH usage source: C:\\Users\\User\\.dsh\\sessions\\<project-slug>\\<session-id>\\session.v4.jsonl.zstd, zstd JSONL v4, read with Node 26 zlib.zstdDecompressSync"
    - "Usage records: assistant/message events with seq/time/data.turn/data.step/data.message.id/source.provider/model/data.usage.{inputTokens,outputTokens,cacheReadTokens,cacheWriteTokens,totalTokens}"
    - "Dedup key (sessionId, data.message.id) (equivalently (sessionId, seq)); only assistant/message carries usage in inspected logs"
    - "Headless verification: decode UTF-16LE stdout JSONL, compare status step_end usage with the matching DSH session log records"
    - "Preflight gate: status passed is required before 05-04; no measurement starts while blocked"
key-files:
  created:
    - docs/benchmarks/05/protocol.md
    - docs/benchmarks/05/preflight.json
  modified: []
key-decisions:
  - "bench-05-base is an annotated tag on 7561498e4134009d13859b0580a8a2e5a143af20, created before 05-03 edits; product changes in the tag are only WR-01–WR-04 plus their tests/docs"
  - "Frozen base includes .planning phase-05 planning artifacts (plans 05-01…05-08, CONTEXT/PATTERNS/DISCUSSION-LOG, 05-01/05-02 summaries, ROADMAP/STATE/state.json) but no product changes beyond WR-01–WR-04"
  - "Common SAVE-04 task text fixes widthDip/heightDip in %APPDATA%\\WinWatch\\settings.json, pair validation 1–4096 DIP inclusive, 180×76 fallback/repair, fit/save/not-regrow, presets and the same snapshot/merge/save queue; team adds only role boundaries/handoff"
  - "Protocol fixes identical checks/review, roles and model (deepseek-account/deepseek-flash, high), one host/environment, one watcher config with non-empty repair wrapper, strict solo→team isolation, boundaries D-10–D-13, run.json schema, winner rule D-08 + separate user merge approval, and six unresolved edge-probe assumptions"
  - "Initial preflight attempt was blocked; root orchestrator supplied a working headless auth overlay (authorization/credentials/deepseek-account disabled:false, agent-default-model deepseek-account/deepseek-flash/high, deepseek-account desktopPlatform win32) and role probes; each probe was then verified against the DSH session log"
  - "Final preflight status is passed: all seven roles have actual usage records, reconciliation passed, two completed orchestrator turns proved disjoint time/turn boundaries, and the watcher headless repair probe captured 16 real usage records"
  - "Protocol.md is unchanged after the preflight unblock; wrapper hash and auth overlay hash are recorded in preflight/runs, not in the frozen protocol"
  - "No 05-04/05-05 measurement was started; requirements-completed copies the plan's BENCH-01/BENCH-02 IDs, measurements themselves remain the next gated work"
patterns-established:
  - "Usage evidence reader: Node zlib.zstdDecompressSync + JSONL parse; verify unique (sessionId, message.id), per-record arithmetic and timestamp/turn partition"
  - "Headless probe verification: CLI JSON status step_end usage equals DSH session-log assistant/message usage by count and value; all six headless probe sessions checked this way"
  - "Orchestrator boundary proof uses only completed turns; in-progress turns are excluded at snapshot time"
requirements-completed: [BENCH-01, BENCH-02]
coverage:
  - id: D1
    description: "bench-05-base annotated tag exists on the full SHA after WR-01–WR-04; clean archive passes locked restore, warnaserror build, 157/157 tests without skipped/failed and watcher publish; base has no SAVE-04 fields, RUN-01 StartupUri intact, no README/docs/benchmarks"
    verification:
      - kind: other
        ref: "git rev-parse 'bench-05-base^{commit}' = 7561498e4134009d13859b0580a8a2e5a143af20; clean snapshot C:\\Users\\User\\AppData\\Local\\Temp\\fw05-benchmark\\baseline\\clean-05-base"
        status: pass
      - kind: integration
        ref: "clean snapshot: dotnet test --solution FloatingWatch.slnx --no-build --no-restore --output Detailed -> total 157, failed 0, succeeded 157, skipped 0, duration 3m 14s 094ms"
        status: pass
    human_judgment: false
  - id: D2
    description: "docs/benchmarks/05/protocol.md freezes the common SAVE-04 task (widthDip/heightDip, D-01–D-04 and scenarios), identical checks/review, roles/models/environment, watcher config with non-empty repair.command, solo→team isolation, D-10–D-13 accounting including boundaries and dedup, run.json schema, D-08 winner rule and six unresolved assumptions"
    verification:
      - kind: other
        ref: "powershell needle check over docs/benchmarks/05/protocol.md passed; sha256 735405dce5da080e88cc419f1d88026f0793ed2771eaf0b54b5990c202772609"
        status: pass
    human_judgment: true
    rationale: "Completeness and fairness of the frozen benchmark protocol require human judgment; automated checks only confirm required literals."
  - id: D3
    description: "docs/benchmarks/05/preflight.json passed: seven roles with actual DSH runtime usage, reconciliation of unique records against headless CLI JSON and arithmetic, disjoint two-turn orchestrator boundary proof, and watcher repair probe capturing real headless usage"
    verification:
      - kind: other
        ref: "docs/benchmarks/05/preflight.json parsed and passed the plan's status check: status=passed, roles=7, reconciliation.passed=true, boundaryAttribution.passed=true, watcherRepairProbe.passed=true, tokensCaptured=true"
        status: pass
      - kind: integration
        ref: "headless probes solo/logic/wpf/tests/reviewer + watcher repair probe: 21 CLI step_end usage records equal the DSH session-log records; watcher episode 63e5bc2488c7 closed repair-exhausted attemptsUsed=1 after one repair.commit"
        status: pass
      - kind: other
        ref: "root session turns 8 and 9: turn-grouped and time-window-filtered usage select identical disjoint record sets (26 + 66 records, 60,172,889 totalTokens); in-progress turn 10 excluded"
        status: pass
    human_judgment: false
duration: 41min
completed: 2026-12-22
status: complete
---

# Phase 5 Plan 03: Base freeze, benchmark protocol and verified token-accounting preflight Summary

**Tag `bench-05-base` is frozen on 7561498e4134009d13859b0580a8a2e5a143af20 with a clean 157/157 verification, the common benchmark protocol is frozen, and the previously blocked token-accounting preflight is now passed with verified DSH usage records for all seven roles, a disjoint two-interval orchestrator boundary proof and a successful headless watcher repair probe.**

## Performance

- **Duration:** 41 min
- **Started:** 2026-12-22T14:36:14Z (17:36:14+03:00, base commit time)
- **Completed:** 2026-12-22T15:17:30Z (18:17:30+03:00)
- **Tasks:** 3
- **Files created:** 2 (protocol.md, preflight.json); no product code changed
- **Measured commits:** 6 in `7561498..e9e15a1`; the rewritten SUMMARY metadata commit is the seventh and is not included in the measured count above (`2f0ec5e` is the orchestrator's STATE/ROADMAP tracking commit; `.planning` was not edited by this executor)
- **Actual estimate-scale tokens:** 21 464 (85 855 diff chars / 4 over `7561498e4134009d13859b0580a8a2e5a143af20..e9e15a194b27b5eb77b019b0f50d2c2592d06a2b`, excluding `.planning`; plan estimate 60 000)

## Base freeze

- **Tag:** `bench-05-base` (annotated; tag object exists) on full SHA **`7561498e4134009d13859b0580a8a2e5a143af20`**. The tag was created before any 05-03 edit; HEAD equaled the tag commit when created.
- **Composition checks:** `WatchSettings.cs` at the tag has no `widthDip`/`heightDip`/`Width`/`Height` fields; `App.xaml` still has `StartupUri="MainWindow.xaml"`; `git ls-tree bench-05-base README.md` and `docs/benchmarks` are empty; WR-01–WR-04 markers are present in `Program.cs` (`RunWatcherAsync`, `beforeLock`, `Acquire`, `Exists` after lock), `WatcherLoop.cs` (`FindNearestExistingDirectory`, `RequestResubscribe`, `MaximumOutputTailBytes`, `ComputeCompleteSnapshotAsync`) and `ProcessCommand.cs` (`ReadBufferSize`, `ReadTailAsync`, `BoundedOutputTail`, `OutputTailLimit`, `TruncateTailUtf8`).
- **What entered the tag:** product/test/docs changes since phase-04 close (`59839fe`) are only `docs/WATCHER.md`, watcher sources `ProcessCommand.cs`, `Program.cs`, `RepairCoordinator.cs`, `WatchScope.cs`, `WatcherLoop.cs`, and watcher tests (`WatcherChangeDetectionTests`, `WatcherEpisodeStateTests`, `WatcherProcessTests`, `WatcherRepairTests`, `WatcherVerificationTests`). Under `.planning` (non-product): modified `ROADMAP.md`, `STATE.md`, `state.json`; added phase-05 `05-CONTEXT.md`, `05-DISCUSSION-LOG.md`, `05-PATTERNS.md`, plans `05-01`…`05-08`, `05-01-SUMMARY.md`, `05-02-SUMMARY.md`. No other product changes, no IN-01, no SAVE-04, no RUN-01, no README, no `docs/benchmarks` at the tag.
- **Clean archive:** `git archive bench-05-base --format=zip` unpacked without `.git` to `C:\Users\User\AppData\Local\Temp\fw05-benchmark\baseline\clean-05-base` (150 files, `snapshot-has-git=False`).
- **Clean verification (pinned SDK 11.0.100):**
  - `dotnet --version` → `11.0.100`.
  - `dotnet restore FloatingWatch.slnx --locked-mode --source https://api.nuget.org/v3/index.json` → exit 0; all 4 projects restored.
  - `dotnet build FloatingWatch.slnx --no-restore -warnaserror` → exit 0; 0 warnings, 0 errors.
  - `dotnet test --solution FloatingWatch.slnx --no-build --no-restore --output Detailed` → exit 0; **total 157, failed 0, succeeded 157, skipped 0, duration 3m 14s 094ms**.
  - `dotnet publish src/FloatingWatch.Watcher/FloatingWatch.Watcher.csproj -c Debug --no-restore -o artifacts/watcher/host` → exit 0; `artifacts\watcher\host\FloatingWatch.Watcher.exe` exists.

## Protocol

`docs/benchmarks/05/protocol.md` (UTF-8, sha256 **`735405dce5da080e88cc419f1d88026f0793ed2771eaf0b54b5990c202772609`**) was frozen before any assignment and is unchanged by the preflight unblock:

- **Common SAVE-04 task text** is one literal fenced block for solo and team: `%APPDATA%\WinWatch\settings.json` root fields `widthDip` and `heightDip` (DIP numbers only; no preset index/physical pixels), pair validation with finite numbers 1–4096 DIP inclusive (fractional allowed), fallback to 180×76 and repair via the existing full-schema startup save when either field is missing/invalid while valid siblings survive, proportional fit saving the reduced session size without self-growth and the 180×76 default preset, preserved presets 180×76/270×114/360×152 and immediate-apply/save-at-Settings-close/move/Exit shared snapshot+merge+queue with theme/opacity/format/Topmost/placement and no new reset control, non-preset values restored without preset rounding, correct `SizeControl` initialization, and all required observable scenarios (Exit/restart same DPI, invalid pair → 180×76 + file repair, small work area shrink persists on larger screen, saves at Settings close/move/Exit, clean Exit does not rewrite unchanged file, `Unavailable` does not write defaults over inaccessible file and merges after reload, working presets and non-preset display without false choice). Scope is only SAVE-04; no RUN-01/README/IN-01/new packages/other files; base is the frozen tag, not updated main.
- **Team-only additions:** only Logic (Core), WPF (WPF), Tests (tests) boundaries, separate worktrees/branches `bench/05-team-logic`, `bench/05-team-wpf`, `bench/05-team-tests`, `bench/05-solo`, and the handoff format; requirements/checks are unchanged.
- **Roles/models/environment:** orchestrator, solo, Logic, WPF, Tests, reviewer, background repair; all `deepseek-account/deepseek-flash` reasoning effort `high`, with actual provider/model recorded per session. Host `DESKTOP-HA81KAH`, Windows 11 Pro 10.0.26300 build 26300, SDK 11.0.100, displays DISPLAY1 2048×1152 / work 2048×1104 and DISPLAY2 1536×960 / work 1536×912, system DPI 96 (100%). `langwatch` is absent; every agent records its attempt to run `langwatch ingest context`; token source is DSH runtime metadata, not langwatch.
- **Checks/review:** identical for both modes — dotnet version, locked restore, `-warnaserror` build, full Detailed test without skips/failed, all SAVE-04 functional scenarios in a clean candidate copy at its full SHA; fresh reviewer, diff limited to SAVE-04, D-01–D-04 and handoff accuracy checks, findings returned to owner, re-review after fixes, all decisions/approvals with SHA and time; team additionally records per-role handoff decisions.
- **Watcher D-09:** one watcher per run, identical `.bench-watcher.json` bytes excluded via `.git/info/exclude`, canonical config with `watch` src/tests/FloatingWatch.slnx/global.json, excludes, `debounceMilliseconds` 1500, `stateDirectory` `artifacts/watcher`, `verification.steps: []` synthesized restore/build/test with pinned dotnetPath, `repair.timeoutSeconds` 900, non-empty `repair.command` = absolute `cmd.exe` wrapper `C:\Users\User\AppData\Local\Temp\fw05-benchmark\bin\repair-wrapper.cmd` starting a fresh headless DSH agent with the failure report; its model/session/tokens count in the run. Watcher watches solo worktree or team integration tree, runs from assignment to acceptance, repairs only on `fix/auto-...` with the same review/merge rule and one attempt; stopped watcher is recorded/restarted with same config or run becomes incomplete.
- **Isolation/order/idempotency/concurrency:** strictly solo then team; independent bare clone/object DB/worktree per run from the same tag; solo clone sealed into a bundle and deleted before team; sealed data at `C:\Users\User\AppData\Local\Temp\fw05-benchmark\sealed` not in worktrees/branches/prompts/published files until both approvals; first-run results not shared with second; one active run per directory via exclusive lock/marker, repeat/concurrent invocation refuses, replay after assignment impossible, sealed files immutable.
- **Accounting D-10–D-13:** `startedAt` is actual assignment time (solo agent, or all three team roles within seconds), `acceptedAt` is explicit user approval after checks and review; `durationSeconds = acceptedAt − startedAt` with three decimals including waits/review/background repairs (parallel counted once), separate merge approval excluded. Tokens sum actual DSH/LLM runtime records for orchestrator (all sessions/turns), executors, reviewers, background repairs and any other LLM roles between boundaries; raw records preserved; dedup by immutable `(sessionId, data.message.id)`/`(sessionId, seq)`; no parent aggregate + child usage double count; orchestrator must prove per-run boundary separation (separate sessions or exact per-turn/time deltas); any missing role or undetermined boundary stops the run as `incomplete`, no winner, explicit gap.
- **run.json schema** fixes status, baselineSha, tag, runId, mode, startedAt, acceptedAt, durationSeconds, candidateSha, branch, bundleSha256, worktree, roles (role, session/model, usage record ids, tokens), rawUsageRecords, checks, reviewDecisions, approval {text, at, sha}, watcher {configSha256, pid/started/stopped, journal, repairs}, deviations, missing; sealing hashes all files and publication occurs only after both approvals without edits.
- **Winner rule:** only both completed, passed identical checks and approved runs compare; lower total actual tokens wins, tie → lower calendar interval; if none passed nothing integrates; automatic winner rule but merge to main only after separate explicit user approval (D-14 этапа 1); RUN-01/README and their cost excluded by D-17.
- **Edge probe:** all six rows remain explicitly `unresolved` — SAVE-04 unclassified; BENCH-01 idempotency; BENCH-01 concurrency; BENCH-02 unclassified; BENCH-03 unclassified; RUN-01 unclassified — with the exact assumptions from the plan.
- Protocol needle check from the plan passed for every required literal (`bench-05-base`, `widthDip`, `heightDip`, D-01…D-13, D-17, `startedAt`, `acceptedAt`, `repair.command`, `bench/05-solo`, `incomplete`).

## Preflight status: PASSED

`docs/benchmarks/05/preflight.json` (sha256 **`6ba304b5d8d6e76d966b24590a0e4fe24c9ccb0fad3e29f30528b6bcf871b676`**) parsed successfully and passed the plan's passed-status check: `status=passed`, `roles=7`, `missingRoles=[]`, `reconciliation.passed=true`, `boundaryAttribution.passed=true`, `watcherRepairProbe.passed=true`, `tokensCaptured=true`.

**History:** the first preflight attempt was `blocked` (commit `9df48e9`): subagent spawning was unavailable at delegation depth and headless model auth failed with `MISSING_CREDENTIAL`/`ACCOUNT_SIGN_IN_REQUIRED` with zero usage records. Root orchestrator supplied the working headless auth overlay (`disabled: false` for authorization/credentials/deepseek-account, `agent-default-model` deepseek-account/deepseek-flash/high, deepseek-account `desktopPlatform: win32`). Every probe below was re-verified from its stdout JSON and DSH session log before this status was set to passed.

### Verified role usage

All roles used provider `deepseek-account`, model `deepseek-flash`.

| Role | Session | Usage records | Input | Output | Cache read | Total tokens |
|---|---|---|---:|---:|---:|---:|
| orchestrator (completed turns 8+9) | `session-1d5c6b27-8198-44b8-98f1-1a1a4f6a0224` | 92 | 70 674 | 47 047 | 60 055 168 | 60 172 889 |
| solo | `session-7d9e9966-cd99-419b-8485-a26a5e7081cd` | 1 | 192 | 7 | 8 192 | 8 391 |
| logic | `session-7d4ff5bc-6967-4cfc-a157-157daace1cb3` | 1 | 2 238 | 5 | 6 144 | 8 387 |
| wpf | `session-c943cb18-0706-4f68-93bf-b797cc7694f0` | 1 | 2 240 | 25 | 6 144 | 8 409 |
| tests | `session-24778d0f-25e4-4f96-85ce-95dc6ff8c2a7` | 1 | 2 240 | 25 | 6 144 | 8 409 |
| reviewer | `session-4da05028-0b91-44d1-8cf6-a36c676ca23f` | 1 | 2 240 | 7 | 6 144 | 8 391 |
| background-repair | `session-df287d6e-70a2-40ea-ac81-68208fd15acb` | 16 | 21 436 | 8 842 | 278 016 | 308 294 |
| **Total** | | **113** | **101 260** | **55 958** | **60 365 952** | **60 523 170** |

Solo/logic/wpf/tests/reviewer each returned the expected `PROBE_*_OK` final text with reason `completed`; each probe's single `assistant/message` message id (e.g. solo `da8631e8-63b6-47b8-9921-82a78f14cc70`, logic `0997a2dc-c039-4ccb-be6c-9cdf536bcfdc`, wpf `06a30253-05f1-4e77-8fca-55bc1e75e5fe`, tests `9afc7d14-f437-4f23-ab83-42d35ee4ee82`, reviewer `609564ca-ac65-4936-8089-bb57f5cd7916`) was checked in its session log. Repair-probe message ids and per-record values are listed in `preflight.json` / `unblocked-evidence/repair-probe3-verified.json`.

### Orchestrator boundary proof

Root orchestrator session `session-1d5c6b27-8198-44b8-98f1-1a1a4f6a0224` was read from its live DSH log at `observedAtUtc=2026-12-22T15:16:09.425Z`. At that snapshot turns 1–9 were completed and turn 10 was in progress. The two most recent completed turns were used:

- **Turn 8:** turn/start seq 3101 time 1797944051878, turn/end seq 3299 time 1797945811207; 26 usage records, 16 042 041 totalTokens.
- **Turn 9:** turn/start seq 3301 time 1797948462649, turn/end seq 3802 time 1797951069873; 66 usage records, 44 130 848 totalTokens.
- Grouping by `data.turn` and filtering by the turn's time bounds select the **identical record sets and usage** in both intervals; the intervals are disjoint by time and seq; the combined 92 usage record ids are unique.
- **In-progress turn 10 excluded** (35 usage records at the snapshot were not counted). Evidence: `C:\Users\User\AppData\Local\Temp\fw05-benchmark\preflight\unblocked-evidence\orchestrator-boundary.json`.

### Reconciliation and dedup

- All seven roles: **113 selected records, 113 unique `(sessionId, message.id)` ids, 0 duplicates**, and all 113 satisfy `totalTokens = inputTokens + outputTokens + cacheReadTokens + cacheWriteTokens`.
- Headless CLI JSON (`status/step_end.usage`) was compared with session-log records for six headless probe sessions (solo, logic, wpf, tests, reviewer, background-repair): **21 compared, 21 matched by count and value, 0 mismatches**. Orchestrator has no CLI JSON channel; its 92 records were checked by the per-record arithmetic identity and turn/time partition equality.
- Parent/child dedup was checked on live active sessions: a parent session and its child subagent session had disjoint message ids (overlap 0) and the parent references the child without duplicating its usage in `assistant/message`; usage exists only on `assistant/message` events. No separate runtime aggregate counter exists in the session log; the CLI JSON is the independent runtime presentation for the six headless probes.
- Evidence: `C:\Users\User\AppData\Local\Temp\fw05-benchmark\preflight\unblocked-evidence\reconciliation.json` and `dedup-evidence.json`.

### Watcher repair probe (verified, final wrapper)

- Wrapper at fixed path `C:\Users\User\AppData\Local\Temp\fw05-benchmark\bin\repair-wrapper.cmd`, sha256 **`3f9f996e68ff1377cc52584dc197ce1b01412c26998e0b25d4dce06fbf595e94`**; uses the overlay stored at `...\bin\headless-auth.patch.yml` (sha256 `9ad6ac5b7d197c6aa5fb23c0137ae76a12f95fe279ddd55ad31fdb5e553a5e07`) with `--permission-mode workspace-write --approval-policy never` (verified by probe session `session-8bc99075-0b5e-4693-af88-d1166038834f`), uses `call` for `dsh.cmd`, records stdout/stderr and writes the real exit code to `<episodeId>.dsh.exit.txt`.
- Probe repo3 `...\preflight\repair-repo3` (base git commit `dc47e53369bf0d1887343091b6b25a3d351db736`), base watcher exe from the clean snapshot. Journal: `watcher.started`; `episode.opened` episode **`63e5bc2488c7`**; initial verification failed at test (exit-code); `repair.started` branch `fix/auto-20261222-151437-63e5bc2488c7`; agent edited `src/Sample.cs`, `repair.finished` outcome `committed` commit **`943271d79c2fb9026fc5013896f051d31d7c0070`**, command exitCode **0**, timedOut false; retest still failed because the probe test stub always fails; `episode.closed` **`repair-exhausted attemptsUsed=1`**. The watcher was then stopped. Total repair-probe elapsed from edit to close: 63.9 s.
- Wrapper log: `repair-logs\63e5bc2488c7.dsh.jsonl` (91 836 bytes), `.dsh.stderr.txt` (110 bytes), `.dsh.exit.txt` content `0`. Fresh headless session **`session-df287d6e-70a2-40ea-ac81-68208fd15acb`** returned final reason `completed`, step_end usage count 16 = session-log usage records 16; totals match exactly: input 21 436, output 8 842, cacheRead 278 016, total 308 294. Evidence: `...\unblocked-evidence\repair-probe3-verified.json`.
- A preceding wrapper probe (`1e751f89a18c`) used the same overlay but the wrapper lacked `call`, so the post-dsh exit capture did not run; the wrapper was corrected and the final probe above was re-run from scratch. Only the final wrapper/probe is reported in `preflight.json`.

## Task Commits

1. `2421e0e` — docs(05-03): freeze bench-05-base and record clean baseline verification
2. `6a7fe14` — docs(05-03): freeze common SAVE-04 task, checks, roles, watcher and accounting
3. `9df48e9` — docs(05-03): record blocked token-accounting preflight
4. `f76192d` — docs(05-03): complete base freeze and blocked token preflight plan (earlier SUMMARY)
5. `2f0ec5e` — docs(05-03): record blocked token-accounting preflight (orchestrator STATE/ROADMAP tracking commit; `.planning` not edited by this executor)
6. `e9e15a1` — docs(05-03): unblock token preflight with verified role probes

**Plan metadata:** final `docs(05-03): complete verified token-accounting preflight plan` commit containing this rewritten SUMMARY (see `git log -1`).

## Files Created/Modified

- `docs/benchmarks/05/protocol.md` — created; frozen base section plus common SAVE-04 task, team boundaries/handoff, roles/models/environment, identical checks/review, watcher config, isolation/order/idempotency/concurrency, D-10–D-13 accounting and run.json schema, winner rule, six unresolved assumptions, preflight gate. Unchanged during the unblock.
- `docs/benchmarks/05/preflight.json` — created blocked then rewritten passed; contains all seven role usage records/ids, orchestrator interval evidence, reconciliation/dedup results, watcher repair probe details, empty missingRoles and unblock notes.
- No product, test, package, Core or WPF files were changed. Repository commits after the tag are documentation only; `.planning/STATE.md`/`ROADMAP.md` changes in `2f0ec5e` are the orchestrator's tracking commit, not this executor's edits.

## Commands and Verification

| Command | Result |
|---|---|
| `git tag -a bench-05-base 7561498e4134009d13859b0580a8a2e5a143af20 -m "Frozen benchmark base after WR-01-WR-04 (05-01/05-02)"` | annotated tag created before any 05-03 edit; `git rev-parse 'bench-05-base^{commit}'` = `7561498e4134009d13859b0580a8a2e5a143af20` |
| clean archive `git archive bench-05-base --format=zip` + unpack to `...\baseline\clean-05-base` | 150 files, no `.git` |
| clean snapshot `dotnet --version` | `11.0.100` |
| clean snapshot `dotnet restore FloatingWatch.slnx --locked-mode --source https://api.nuget.org/v3/index.json` | exit 0; 4 projects restored |
| clean snapshot `dotnet build FloatingWatch.slnx --no-restore -warnaserror` | exit 0; 0 warnings, 0 errors |
| clean snapshot `dotnet test --solution FloatingWatch.slnx --no-build --no-restore --output Detailed` | exit 0; **total 157, failed 0, succeeded 157, skipped 0, duration 3m 14s 094ms** |
| clean snapshot `dotnet publish src/FloatingWatch.Watcher/FloatingWatch.Watcher.csproj -c Debug --no-restore -o artifacts/watcher/host` | exit 0; published exe exists |
| protocol needle check from plan | passed (no missing literals) |
| preflight ConvertFrom-Json + plan verification expression | passed: status passed, roles 7, missingRoles 0, reconciliation/boundary/watcher passed true |
| role probe + repair probe verification scripts | 5 role probes + repair probe: CLI/log totals match (21 records); 113 selected records unique and arithmetic-valid; orchestrator turn/time partitions identical and disjoint |
| watcher headless repair probe | episode `63e5bc2488c7` closed `repair-exhausted attemptsUsed=1` after one committed repair; 16 usage records, 308 294 tokens captured; wrapper exit code 0 |

## Decisions Made

- Froze the base on current main HEAD `7561498` before any 05-03 edit; listed all non-WR `.planning` contents in the protocol so base composition is auditable.
- Kept `protocol.md` frozen after unblock: wrapper hash/overlay hash belong in `preflight.json`/run data, not in the protocol.
- Used the root orchestrator's working headless overlay at a stable bin path and retained workspace-write/approval-never flags after verifying them with a separate probe.
- Verified every role probe from both stdout JSON and the DSH session log; chose two recent completed orchestrator turns (8, 9) and explicitly excluded the in-progress turn 10.
- Marked reconciliation passed via cross-channel headless CLI JSON + unique-record arithmetic after confirming no separate runtime aggregate counter exists; recorded this method honestly instead of claiming an independent counter.
- `requirements-completed: [BENCH-01, BENCH-02]` copied from the plan; actual benchmark runs remain gated and were not started.

## Deviations from Plan

- **Preflight was blocked then unblocked.** The allowed blocked branch was recorded in `9df48e9`/`f76192d`; root orchestrator supplied working headless auth overlay and role probe artifacts, then this continuation re-verified everything and rewrote `preflight.json` to `status: passed` in `e9e15a1`. Prior commits were not amended; the blocked attempt and resolution are recorded in preflight `previousAttempt` and this SUMMARY.
- **Wrapper evolution:** an intermediate wrapper probe (`1e751f89a18c`) lacked `call` before `dsh.cmd`; the final wrapper (`3f9f996e…`) uses `call`, captures exit code, and was re-probed as episode `63e5bc2488c7`. Only final verified data is reported as passing.
- **Probe side effects outside repo:** `.dsh\profiles\headless`, temp role probe sessions, repair logs and evidence remain under `C:\Users\User\.dsh` / `C:\Users\User\AppData\Local\Temp\fw05-benchmark\`. No repo source changes were made.
- No other deviations; `docs/WATCHER.md`, protocol, STATE, ROADMAP, plans other than this SUMMARY and preflight were not edited by this executor.

**Total deviations:** preflight blocked→unblocked resolution and wrapper call fix; no scope creep.

## Issues Encountered

- Initial blocked preflight: subagent spawning unavailable at delegation depth 0 remaining; headless `deepseek-official` lacked API key, `deepseek-account` lacked sign-in context. Resolved by root-supplied overlay; all seven roles now verified.
- Intermediate wrapper omitted `call`, so post-dsh exit capture was skipped; fixed and re-verified with a fresh watcher probe. Final exit file content is `0` and watcher recorded exitCode 0.
- No unresolved blockers; no failed tests; no fabricated counts. 05-04–05-08 were not started.

## User Setup Required

None. The working headless auth overlay is stored under the benchmark temp `bin` path; it is not repository content.

## Next Phase Readiness

- **Ready:** annotated base tag and clean verification, frozen protocol, passed preflight with actual usage records for all seven roles, verified reconciliation and orchestrator boundary proof, and a verified headless watcher repair wrapper.
- **Gate is open:** orchestrator may proceed to 05-04 and later plans under the frozen protocol; do not modify the protocol or base after assignment. No benchmark assignment had been issued at the time of this SUMMARY; no 05-04/05-05 measurement was started.

---

*Phase: 05-vosstanovlenie-razmera-i-sravnenie-zapuskov*
*Completed: 2026-12-22*

## Self-Check: PASSED

- Tag `bench-05-base` exists as annotated tag on `7561498e4134009d13859b0580a8a2e5a143af20`; clean archive passed restore/build/157 tests/publish on SDK 11.0.100.
- `docs/benchmarks/05/protocol.md` sha256 `735405dce5da080e88cc419f1d88026f0793ed2771eaf0b54b5990c202772609` (unchanged); `docs/benchmarks/05/preflight.json` sha256 `6ba304b5d8d6e76d966b24590a0e4fe24c9ccb0fad3e29f30528b6bcf871b676`.
- Preflight parsed with status passed, 7 roles, missingRoles empty, reconciliation/boundary/watcher passed; role probe and final repair probe evidence matched CLI JSON and session logs.
- Commits `2421e0e`, `6a7fe14`, `9df48e9`, `f76192d`, `2f0ec5e`, `e9e15a1` are ancestors of HEAD; only docs and this SUMMARY were changed by this executor.
- No skipped tests, fabricated tokens, estimated measurements, unreadable probe results or 05-04/05-05 runs; working tree contained only this SUMMARY before its final commit.
