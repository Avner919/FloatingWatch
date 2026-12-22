---
phase: 05-vosstanovlenie-razmera-i-sravnenie-zapuskov
plan: '03'
subsystem: benchmarking
tags: [benchmark, base-tag, protocol, token-accounting, dsh-session-log, preflight, blocked]
requires:
  - phase: 05-vosstanovlenie-razmera-i-sravnenie-zapuskov
    provides: "05-01/05-02 WR-01–WR-04 watcher fixes and tests"
provides:
  - "Annotated tag bench-05-base pointing to 7561498e4134009d13859b0580a8a2e5a143af20; clean archive verified 157/157 tests and watcher publish"
  - "docs/benchmarks/05/protocol.md — frozen common SAVE-04 task, checks, review, roles/models/environment, watcher, isolation, accounting, run.json schema, winner rule, six unresolved assumptions"
  - "docs/benchmarks/05/preflight.json — status blocked with actual DSH usage-source evidence, failed probe sessions, zero captured tokens and missingRoles"
affects: [phase-05, 05-04, 05-05, 05-06]
actuals:
  tokens: 9506
  tasks: 3
  commits: 3
plan_head_before: 7561498e4134009d13859b0580a8a2e5a143af20
plan_head_after: 9df48e93840836a804443e8f61ee2f20819c5842

tech-stack:
  added: []
  patterns:
    - "Annotated tag on the current main HEAD before any 05-03 edit; git archive zip unpacked to temp clean snapshot; verify with pinned SDK 11.0.100"
    - "DSH usage source: C:\\Users\\User\\.dsh\\sessions\\<project-slug>\\<session-id>\\session.v4.jsonl.zstd, zstd JSONL v4, decoded with Node 26 zlib.zstdDecompressSync"
    - "Usage records: assistant/message events with seq/time/data.turn/data.step/data.message.id/source.provider/model/data.usage.{inputTokens,outputTokens,cacheReadTokens,cacheWriteTokens,totalTokens}"
    - "Dedup key (sessionId, data.message.id) (equivalently (sessionId, seq)); only assistant/message carries usage in inspected logs"
    - "Preflight gate: status passed is required before 05-04; blocked lists missingRoles and stops measurements"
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
  - "Preflight status is blocked: subagent spawning is unavailable at delegationDepth=1 (remaining levels=0); bundled dsh headless CLI runs but model calls fail with MISSING_CREDENTIAL or ACCOUNT_SIGN_IN_REQUIRED and produce zero usage records"
  - "The protocol watcher repair wrapper started a fresh headless DSH session in a tiny temp git repo, but it failed before model output (zero usage), so watcherRepairProbe.passed=false and tokensCaptured=false"
  - "Observed DSH usage schema/dedup/turn-boundary mechanics on active sessions only as evidence; no role probe numbers are claimed, no measurements 05-04/05-05 were started"
  - "requirements-completed is intentionally empty: BENCH-01/BENCH-02 measurement requirements remain gated by the blocked preflight"
patterns-established:
  - "Usage evidence reader: Node zlib.zstdDecompressSync + JSONL parse; verify unique (sessionId, message.id), per-record arithmetic and timestamp/turn partition"
  - "Failed headless probes create real session logs with 0 assistant/message usage records; these are recorded as missing probes, never as zero-token measurements"
requirements-completed: []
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
    description: "docs/benchmarks/05/preflight.json is valid JSON with status blocked, seven role entries, missingRoles, actual usage-source schema evidence, failed headless probe sessions and the performed watcher repair probe"
    verification:
      - kind: other
        ref: "docs/benchmarks/05/preflight.json parsed and passed the plan's status/missingRoles check: status=blocked, roles=7, missingRoles=10, reconciliation.passed=false, boundaryAttribution.passed=false, watcherRepairProbe.performed=true/passed=false"
        status: pass
    human_judgment: true
    rationale: "Whether the blocker is acceptable and when to retry the preflight is an orchestrator/human decision; no measurement may start while blocked."
duration: 12min
completed: 2026-12-22
status: complete
---

# Phase 5 Plan 03: Base freeze, benchmark protocol and token-accounting preflight Summary

**Tag `bench-05-base` is frozen on 7561498e4134009d13859b0580a8a2e5a143af20 with a clean 157/157 verification, the common benchmark protocol is frozen, and the token-accounting preflight is explicitly blocked (no fresh role probes, headless model auth unavailable), so measurements did not start.**

## Performance

- **Duration:** 12 min
- **Started:** 2026-12-22T14:36:14Z (17:36:14+03:00, base commit time)
- **Completed:** 2026-12-22T14:47:56Z (17:47:56+03:00)
- **Tasks:** 3
- **Files created:** 2 (protocol.md, preflight.json); no product code changed
- **Measured commits:** 3 task commits in `7561498..9df48e9`; the SUMMARY metadata commit is the fourth commit of the plan and is not included in the measured count above
- **Actual estimate-scale tokens:** 9 506 (38 026 diff chars / 4 over `7561498e4134009d13859b0580a8a2e5a143af20..9df48e93840836a804443e8f61ee2f20819c5842`, excluding `.planning`; plan estimate 60 000)

## Base freeze

- **Tag:** `bench-05-base` (annotated; tag object exists) on full SHA **`7561498e4134009d13859b0580a8a2e5a143af20`**. The tag was created before any 05-03 edit; HEAD equaled the tag commit when created.
- **Composition checks:** `WatchSettings.cs` at the tag has no `widthDip`/`heightDip`/`Width`/`Height` fields; `App.xaml` still has `StartupUri="MainWindow.xaml"`; `git ls-tree bench-05-base README.md` and `docs/benchmarks` are empty; WR-01–WR-04 markers are present in `Program.cs` (`RunWatcherAsync`, `beforeLock`, `Acquire`, `Exists` after lock), `WatcherLoop.cs` (`FindNearestExistingDirectory`, `RequestResubscribe`, `MaximumOutputTailBytes`, `ComputeCompleteSnapshotAsync`) and `ProcessCommand.cs` (`ReadBufferSize`, `ReadTailAsync`, `BoundedOutputTail`, `OutputTailLimit`, `TruncateTailUtf8`).
- **What entered the tag:** product/test/docs changes since phase-04 close (`59839fe`) are only `docs/WATCHER.md`, the watcher sources `ProcessCommand.cs`, `Program.cs`, `RepairCoordinator.cs`, `WatchScope.cs`, `WatcherLoop.cs`, and watcher tests (`WatcherChangeDetectionTests`, `WatcherEpisodeStateTests`, `WatcherProcessTests`, `WatcherRepairTests`, `WatcherVerificationTests`). Under `.planning` (non-product): modified `ROADMAP.md`, `STATE.md`, `state.json`; added phase-05 `05-CONTEXT.md`, `05-DISCUSSION-LOG.md`, `05-PATTERNS.md`, plans `05-01`…`05-08`, `05-01-SUMMARY.md`, `05-02-SUMMARY.md`. No other product changes, no IN-01, no SAVE-04, no RUN-01, no README, no `docs/benchmarks` at the tag.
- **Clean archive:** `git archive bench-05-base --format=zip` unpacked without `.git` to `C:\Users\User\AppData\Local\Temp\fw05-benchmark\baseline\clean-05-base` (150 files, `snapshot-has-git=False`).
- **Clean verification (pinned SDK 11.0.100):**
  - `dotnet --version` → `11.0.100`.
  - `dotnet restore FloatingWatch.slnx --locked-mode --source https://api.nuget.org/v3/index.json` → exit 0; all 4 projects restored.
  - `dotnet build FloatingWatch.slnx --no-restore -warnaserror` → exit 0; 0 warnings, 0 errors.
  - `dotnet test --solution FloatingWatch.slnx --no-build --no-restore --output Detailed` → exit 0; **total 157, failed 0, succeeded 157, skipped 0, duration 3m 14s 094ms**.
  - `dotnet publish src/FloatingWatch.Watcher/FloatingWatch.Watcher.csproj -c Debug --no-restore -o artifacts/watcher/host` → exit 0; `artifacts\watcher\host\FloatingWatch.Watcher.exe` exists.

## Protocol

`docs/benchmarks/05/protocol.md` (UTF-8, sha256 **`735405dce5da080e88cc419f1d88026f0793ed2771eaf0b54b5990c202772609`**) was frozen in two commits before any assignment:

- **Common SAVE-04 task text** is one literal fenced block for solo and team: `%APPDATA%\WinWatch\settings.json` root fields `widthDip` and `heightDip` (DIP numbers only; no preset index/physical pixels), pair validation with finite numbers 1–4096 DIP inclusive (fractional allowed), fallback to 180×76 and repair via the existing full-schema startup save when either field is missing/invalid while valid siblings survive, proportional fit saving the reduced session size without self-growth and the 180×76 default preset, preserved presets 180×76/270×114/360×152 and immediate-apply/save-at-Settings-close/move/Exit shared snapshot+merge+queue with theme/opacity/format/Topmost/placement and no new reset control, non-preset values restored without preset rounding, correct `SizeControl` initialization, and all required observable scenarios (Exit/restart same DPI, invalid pair → 180×76 + file repair, small work area shrink persists on larger screen, saves at Settings close/move/Exit, clean Exit does not rewrite unchanged file, `Unavailable` does not write defaults over inaccessible file and merges after reload, working presets and non-preset display without false choice). Scope is only SAVE-04; no RUN-01/README/IN-01/new packages/other files; base is the frozen tag, not updated main.
- **Team-only additions:** only Logic (Core), WPF (WPF), Tests (tests) boundaries, separate worktrees/branches `bench/05-team-logic`, `bench/05-team-wpf`, `bench/05-team-tests`, `bench/05-solo`, and the handoff format; requirements/checks are unchanged.
- **Roles/models/environment:** orchestrator, solo, Logic, WPF, Tests, reviewer, background repair; all `deepseek-account/deepseek-flash` reasoning effort `high` as observed in DSH session headers, with actual provider/model recorded per session. Host `DESKTOP-HA81KAH`, Windows 11 Pro 10.0.26300 build 26300, SDK 11.0.100, displays DISPLAY1 2048×1152 / work 2048×1104 and DISPLAY2 1536×960 / work 1536×912, system DPI 96 (100%). `langwatch` is absent; every agent records its attempt to run `langwatch ingest context`; token source is DSH runtime metadata, not langwatch.
- **Checks/review:** identical for both modes — dotnet version, locked restore, `-warnaserror` build, full Detailed test without skips/failed, all SAVE-04 functional scenarios in a clean candidate copy at its full SHA; fresh reviewer, diff limited to SAVE-04, D-01–D-04 and handoff accuracy checks, findings returned to owner, re-review after fixes, all decisions/approvals with SHA and time; team additionally records per-role handoff decisions.
- **Watcher D-09:** one watcher per run, identical `.bench-watcher.json` bytes excluded via `.git/info/exclude`, canonical config with `watch` src/tests/FloatingWatch.slnx/global.json, excludes, `debounceMilliseconds` 1500, `stateDirectory` `artifacts/watcher`, `verification.steps: []` synthesized restore/build/test with pinned dotnetPath, `repair.timeoutSeconds` 900, non-empty `repair.command` = absolute `cmd.exe` wrapper `C:\Users\User\AppData\Local\Temp\fw05-benchmark\bin\repair-wrapper.cmd` starting a fresh headless DSH agent with the failure report; its model/session/tokens count in the run. Watcher watches solo worktree or team integration tree, runs from assignment to acceptance, repairs only on `fix/auto-...` with the same review/merge rule and one attempt; stopped watcher is recorded/restarted with same config or run becomes incomplete.
- **Isolation/order/idempotency/concurrency:** strictly solo then team; independent bare clone/object DB/worktree per run from the same tag; solo clone sealed into a bundle and deleted before team; sealed data at `C:\Users\User\AppData\Local\Temp\fw05-benchmark\sealed` not in worktrees/branches/prompts/published files until both approvals; first-run results not shared with second; one active run per directory via exclusive lock/marker, repeat/concurrent invocation refuses, replay after assignment impossible, sealed files immutable.
- **Accounting D-10–D-13:** `startedAt` is actual assignment time (solo agent, or all three team roles within seconds), `acceptedAt` is explicit user approval after checks and review; `durationSeconds = acceptedAt − startedAt` with three decimals including waits/review/background repairs (parallel counted once), separate merge approval excluded. Tokens sum actual DSH/LLM runtime records for orchestrator (all sessions/turns), executors, reviewers, background repairs and any other LLM roles between boundaries; raw records preserved; dedup by immutable `(sessionId, data.message.id)`/`(sessionId, seq)`; no parent aggregate + child usage double count; orchestrator must prove per-run boundary separation (separate sessions or exact per-turn/time deltas); any missing role or undetermined boundary stops the run as `incomplete`, no winner, explicit gap.
- **run.json schema** fixes status, baselineSha, tag, runId, mode, startedAt, acceptedAt, durationSeconds, candidateSha, branch, bundleSha256, worktree, roles (role, session/model, usage record ids, tokens), rawUsageRecords, checks, reviewDecisions, approval {text, at, sha}, watcher {configSha256, pid/started/stopped, journal, repairs}, deviations, missing; sealing hashes all files and publication occurs only after both approvals without edits.
- **Winner rule:** only both completed, passed identical checks and approved runs compare; lower total actual tokens wins, tie → lower calendar interval; if none passed nothing integrates; automatic winner rule but merge to main only after separate explicit user approval (D-14 этапа 1); RUN-01/README and their cost excluded by D-17.
- **Edge probe:** all six rows remain explicitly `unresolved` — SAVE-04 unclassified; BENCH-01 idempotency; BENCH-01 concurrency; BENCH-02 unclassified; BENCH-03 unclassified; RUN-01 unclassified — with the exact assumptions from the plan.
- Protocol needle check from the plan passed for every required literal (`bench-05-base`, `widthDip`, `heightDip`, D-01…D-13, D-17, `startedAt`, `acceptedAt`, `repair.command`, `bench/05-solo`, `incomplete`).

## Preflight status: BLOCKED

`docs/benchmarks/05/preflight.json` (sha256 **`afe54411ec7ef51bff6f2dcdd5e4491361eaf3cc508356564e1a4e15db7aeaf8`**) parsed successfully and passed the plan's blocked/schema check: `status=blocked`, `roles=7`, `missingRoles=10`, `reconciliation.passed=false`, `boundaryAttribution.passed=false`, `watcherRepairProbe.performed=true/passed=false`.

**What was actually verified about the usage source:**

- DSH session logs are readable at `C:\Users\User\.dsh\sessions\--C-Projects-GitHub-FloatingWatch--\<session-id>\session.v4.jsonl.zstd`; Node.js v26.13.1 `zlib.zstdDecompressSync` decompresses them to JSONL (session format v4).
- `assistant/message` events carry `seq`, `time` (Unix ms), `data.turn`, `data.step`, `data.message.id`, `data.message.source.provider/model` and `data.usage.{inputTokens,outputTokens,cacheReadTokens,cacheWriteTokens,totalTokens}`. In the observed sessions usage occurs only on `assistant/message`.
- Completed sessions `421d1de2-f99d-4b01-ab0f-3b032904f215` (41 usage records, unique message ids 41) and `48127722-a422-456a-a010-06c4f060bb89` (86 usage records) confirm the schema; `totalTokens = inputTokens + outputTokens + cacheReadTokens + cacheWriteTokens` on every record checked (active parent 451 + active child 123 records at the snapshot: arithmeticBad=0).
- Parent session `session-1d5c6b27-8198-44b8-98f1-1a1a4f6a0224` (451 records at snapshot) and child subagent session `5fb10df4-fa34-42a6-b53a-f2c71b725343` (123 records) have disjoint message ids (overlap 0, combined unique 574); the parent references the child in catalog/inbox/user/tool events without duplicating its usage. Dedup key is `(sessionId, data.message.id)` (equivalently `(sessionId, seq)`).
- Boundary mechanics observed on the active executor session: grouping by `data.turn` equals time-window filtering between `turn/start` and `turn/end` for turns 1 and 2 (49 records / 7,848,067 totalTokens and 37 records / 10,418,821 totalTokens at snapshot). This is evidence of method only, not a passed two-segment orchestrator probe.

**Why blocked (nothing fabricated):**

- The execution session is a subagent at `delegationDepth=1` with remaining delegation levels 0; `subagent` spawning is unavailable, so fresh solo/Logic/WPF/Tests/reviewer probe sessions could not be started.
- The bundled DSH CLI (`...\resources\runtime\cli\bin\dsh.cmd`, version 0.3.0-rc.4) exists and its `headless` profile runs. With the default `deepseek-official` route it failed with `MISSING_CREDENTIAL: no API key for provider route "deepseek-official"`. With an overlay setting `agent-default-model` to `deepseek-account/deepseek-flash` it failed with `ACCOUNT_SIGN_IN_REQUIRED: Sign in to DeepSeek to use the account provider. The request destination must allow account authentication.` Both attempts created fresh session logs (`session-5f0b5989-fee2-4eca-b73c-df0a985c95d2`, `session-4dbae2c3-4ed8-4680-8df9-f5976d76f086`) with **0** `assistant/message` usage records. No token values are reported for missing probes.
- `langwatch` is absent (`Get-Command langwatch` not found; `langwatch ingest context` unrecognized), so it is not a token source.
- **Watcher repair probe performed:** the base watcher published from the clean snapshot ran in temp git repo `...\preflight\repair-repo` with passing restore/build and failing test stubs; the protocol wrapper `...\bin\repair-wrapper.cmd` (sha256 `7dd6f84c84ef584ebfb846e0ee08ff5b73e9e66f3903a12b0e0038f12b8e7522`) was invoked once. It started fresh headless session `session-940d1b88-2f65-4e9b-8470-ed529d763fcd`, which failed with `ACCOUNT_SIGN_IN_REQUIRED` and has 0 usage records. Watcher journal: `repair.started`, `repair.finished` outcome `no-change` exitCode 1, `episode.closed` `repair-exhausted attemptsUsed=1`; watcher was then stopped. `tokensCaptured=false`, `passed=false`.

**`missingRoles`:** orchestrator, solo, logic, wpf, tests, reviewer, background-repair, dedup-independent-runtime-counter, orchestrator-boundary-two-segment-proof, headless-model-credentials. No 05-04/05-05 benchmark was started, no assignment was issued, no `run.json` measurement exists.

## Task Commits

1. `2421e0e` — docs(05-03): freeze bench-05-base and record clean baseline verification
2. `6a7fe14` — docs(05-03): freeze common SAVE-04 task, checks, roles, watcher and accounting
3. `9df48e9` — docs(05-03): record blocked token-accounting preflight

**Plan metadata:** final `docs(05-03): complete base freeze and blocked token preflight plan` commit containing this SUMMARY (see `git log -1`).

## Files Created/Modified

- `docs/benchmarks/05/protocol.md` — created; frozen base section plus common SAVE-04 task, team boundaries/handoff, roles/models/environment, identical checks/review, watcher config, isolation/order/idempotency/concurrency, D-10–D-13 accounting and run.json schema, winner rule, six unresolved assumptions, preflight gate.
- `docs/benchmarks/05/preflight.json` — created; status blocked with usage-source schema evidence, seven role entries (missing-probe), dedup rule, reconciliation/boundary results, watcher repair probe details and missingRoles.
- No product, test, package, Core or WPF files were changed. Repository commits after the tag are documentation only (`protocol.md`, `preflight.json`, this SUMMARY).

## Commands and Verification

| Command | Result |
|---|---|
| `git tag -a bench-05-base 7561498e4134009d13859b0580a8a2e5a143af20 -m "Frozen benchmark base after WR-01-WR-04 (05-01/05-02)"` | annotated tag created before any 05-03 edit; `git rev-parse 'bench-05-base^{commit}'` = `7561498e4134009d13859b0580a8a2e5a143af20` |
| `git archive bench-05-base --format=zip -o ...\bench-05-base.zip` + `Expand-Archive` | 150 files, no `.git`, target `...\baseline\clean-05-base` |
| clean snapshot `dotnet --version` | `11.0.100` |
| clean snapshot `dotnet restore FloatingWatch.slnx --locked-mode --source https://api.nuget.org/v3/index.json` | exit 0; 4 projects restored |
| clean snapshot `dotnet build FloatingWatch.slnx --no-restore -warnaserror` | exit 0; 0 warnings, 0 errors |
| clean snapshot `dotnet test --solution FloatingWatch.slnx --no-build --no-restore --output Detailed` | exit 0; **total 157, failed 0, succeeded 157, skipped 0, duration 3m 14s 094ms** |
| clean snapshot `dotnet publish src/FloatingWatch.Watcher/FloatingWatch.Watcher.csproj -c Debug --no-restore -o artifacts/watcher/host` | exit 0; published exe exists |
| protocol needle check from plan | passed (no missing literals) |
| preflight ConvertFrom-Json and plan verification expression | passed: status blocked, roles 7, missingRoles 10, reconciliation/boundary false, watcher probe performed true/passed false |

## Decisions Made

- Froze the base on the current main HEAD `7561498` before any 05-03 edit; listed all non-WR `.planning` contents in the protocol so the base composition is auditable.
- Kept the protocol's intended watcher repair wrapper as the absolute shared path `...\fw05-benchmark\bin\repair-wrapper.cmd` with non-empty `repair.command`, as required; its preflight attempt failed only at model authentication, recorded honestly.
- Recorded only actual DSH session-log facts (schema, arithmetic, disjoint parent/child ids, turn/time partitioning) as evidence; did not treat them as seven-role probes.
- Left `requirements-completed: []` in this SUMMARY because BENCH-01/BENCH-02 measurements remain blocked by the failed preflight; the orchestrator must not start 05-04–05-05 until preflight status passes.

## Deviations from Plan

- **Preflight outcome blocked (planned allowed branch).** Task 3's "done" permits either a passed probe or an explicit blocked stop. Status is blocked with `missingRoles` and specific probe evidence; no measurement was started. Root causes: subagent spawning unavailable at delegation depth 0 remaining, and bundled `dsh headless` model calls fail with `MISSING_CREDENTIAL`/`ACCOUNT_SIGN_IN_REQUIRED` (both attempts created zero-usage session logs).
- **Probe side effects outside repo:** running `dsh --help`/`headless` created `C:\Users\User\.dsh\profiles\headless` and temp probe sessions under `C:\Users\User\.dsh\sessions\--C-Users-User-AppData-Local-Temp-fw05-benchmark-...--`; all benchmark artifacts remain under `C:\Users\User\AppData\Local\Temp\fw05-benchmark\`. No repo product changes were made.
- No other deviations; docs task 2 text includes D-06/D-11 literals required by the plan needle check.

**Total deviations:** blocked preflight (explicitly allowed branch) + external temp/profile side effects; no scope creep.

## Issues Encountered

- `dsh` was not on PATH but exists in the installation at `...\resources\runtime\cli\bin\dsh.cmd`; invoking it created a default headless profile. Headless model authentication does not work from this environment (account provider requires desktop sign-in context or an API key that is not present). This is the concrete blocker to rerun the preflight later with a properly authenticated host/headless wrapper or with a parent agent able to spawn role probe sessions.
- No unresolved code/test failures; the clean base verification is green. No auth gates were bypassed and no tokens were estimated.

## User Setup Required

None for the completed base/protocol work. To unblock measurements, the orchestrator/environment owner must provide working model credentials for headless probe sessions (and the same repair wrapper) or delegate fresh probe sessions from a parent with delegation capacity; then rerun task 3 and replace `preflight.json` through a new commit before any 05-04 start.

## Next Phase Readiness

- **Ready:** annotated base tag and clean verification, frozen protocol, usage-source reading capability and recorded DSH schema/dedup/boundary mechanics.
- **Blocked for measurement:** `preflight.json.status == blocked`; do not start 05-04/05-05, do not fabricate token counts, do not modify the frozen base. Stop measurements until the preflight barrier is cleared in a new session.

---

*Phase: 05-vosstanovlenie-razmera-i-sravnenie-zapuskov*
*Completed: 2026-12-22*

## Self-Check: PASSED

- Tag `bench-05-base` exists as annotated tag on `7561498e4134009d13859b0580a8a2e5a143af20`; clean archive at `...\baseline\clean-05-base` passed restore/build/test 157/157/publish on SDK 11.0.100.
- `docs/benchmarks/05/protocol.md` and `docs/benchmarks/05/preflight.json` exist and hashes match this SUMMARY; protocol needle check passed; preflight JSON parsed with status blocked and non-empty missingRoles.
- Commits `2421e0e`, `6a7fe14`, `9df48e9` are ancestors of HEAD; no pack/product changes beyond the two docs files and this SUMMARY.
- No stubs, TODO/FIXME placeholders, skipped tests, estimated token values, fabricated measurements or unreadable probe results were reported; measurements 05-04/05-05 were not started.
- `STATE.md`, `ROADMAP.md`, `CONTEXT.md`, other plans, Core and WPF were not modified by this plan; working tree contained only this SUMMARY before its final commit.
