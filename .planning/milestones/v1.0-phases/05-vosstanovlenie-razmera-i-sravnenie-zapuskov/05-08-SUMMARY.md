---
phase: 05-vosstanovlenie-razmera-i-sravnenie-zapuskov
plan: '08'
subsystem: documentation
tags: [dotnet, wpf, readme, save-04, run-01, benchmark, evidence, final-verification, sdk-11.0.100]
requires:
  - phase: 05-vosstanovlenie-razmera-i-sravnenie-zapuskov
    provides: "05-06 sealed comparison: solo winner f385c328… integrated in f3e7463, post-merge clean run 201/201, DPI errata recorded"
  - phase: 05-vosstanovlenie-razmera-i-sravnenie-zapuskov
    provides: "05-07 RUN-01 single-instance behavior, BUILD.md facts and 13 SingleInstance tests (214/214 total)"
provides:
  - "Root README.md in Russian: project/build/run, actual SAVE-04 and RUN-01 behavior, solo/team scheme, accounting methodology, exact models/time/tokens for both runs, D-08 winner/approval/merge/post-integration result, DPI errata, limitations, six unresolved assumptions and links"
  - "Final clean git-archive verification of HEAD e34a02f with pinned SDK 11.0.100: restore, build -warnaserror, full test 214/214, Release publish; actual durations, exit codes and log hashes recorded in README section 9 and temp evidence"
affects: [phase-05, milestone-report]
actuals:
  tokens: 12204
  tasks: 2
  commits: 2
plan_head_before: 68f33fa3644abb1ceb07213a0881eb53422d9675
plan_head_after: d7e20fe2cee52ea60652d59cab7e3e6df8d7c110

tech-stack:
  added: []
  patterns:
    - "README is the single report: every number is copied literally from comparison.json / solo run.json / team run.json / docs/BUILD.md; no estimates or averages; absent roles are shown as absent, not as zero"
    - "External temp verification harness: git archive HEAD -> new empty directory -> pinned SDK restore/build/test/publish with per-step logs, exit codes, durations and SHA-256 stored outside the repository"
key-files:
  created:
    - README.md
    - .planning/phases/05-vosstanovlenie-razmera-i-sravnenie-zapuskov/05-08-SUMMARY.md
  modified: []
key-decisions:
  - "README records the 96/100% -> actual 125% DPI erratum (scale 1.25, Win32 120, AppliedDPI 120, same environment for both runs, no effect on time/token totals) without rewriting the frozen protocol"
  - "Final clean verification archived HEAD e34a02f (README task-1 commit); the only following commits are documentation (README final section d7e20fe and this SUMMARY), so the verified product tree is unchanged"
  - "RUN-01, README, post-acceptance integration and IN-01 are explicitly outside the comparison; the final suite is 214 = 201 SAVE-04 + 13 RUN-01"
  - "Per the lead's explicit instruction only README.md and 05-08-SUMMARY.md were written; STATE/ROADMAP/REQUIREMENTS, protocol/preflight/evidence and build inputs were not edited"
patterns-established:
  - "README evidence table pairs every run fact with its source JSON field and keeps exact digits (e.g. 52702882 vs 89504956 tokens; 3646.02 vs 3499.942 seconds)"
  - "Clean-snapshot verification is measured on an extracted archive without .git and records timestamps, durations, exit codes and output-log hashes in a JSON artifact"
requirements-completed: [SAVE-04, BENCH-02, BENCH-03, RUN-01]
coverage:
  - id: D1
    description: "README.md explains the project and build/run, actual SAVE-04 and RUN-01 behavior, solo/team scheme, accounting methodology, exact solo/team models/time/tokens, D-08 winner/approval/merge/post-integration (201/201), DPI errata, limitations and six unresolved assumptions"
    requirement: "BENCH-03"
    verification:
      - kind: other
        ref: "README.md required-needle check (SAVE-04, RUN-01, BENCH-01..03, protocol/preflight/comparison/run/handoff paths, ограничени, D-08, D-10, D-17): pass"
        status: pass
      - kind: other
        ref: "README.md numeric cross-check against comparison.json, solo/run.json, team/run.json, docs/BUILD.md: 0 mismatches"
        status: pass
    human_judgment: true
    rationale: "Prose accuracy and completeness of the report are human-judged; automated checks cover required sections/links and exact saved numbers."
  - id: D2
    description: "Final clean archive of HEAD e34a02f passes pinned SDK 11.0.100 restore, build -warnaserror, full test 214/214 with failed 0 and skipped 0, and Release publish to .artifacts/publish"
    requirement: "SAVE-04"
    verification:
      - kind: integration
        ref: "C:\\Users\\User\\AppData\\Local\\Temp\\fw05-benchmark\\final-head-evidence\\final-head-check.json (version/restore/build/tests/publish, all exit 0)"
        status: pass
    human_judgment: false
  - id: D3
    description: "RUN-01 behavior and its outside-comparison status are documented and linked to docs/BUILD.md, SingleInstanceTests.cs and SingleInstanceProcessTests.cs; 13 SingleInstance tests passed in the clean run"
    requirement: "RUN-01"
    verification:
      - kind: automated_ui
        ref: "final-head-evidence/tests.log: 214 passed, 0 failed, 0 skipped; 13 SingleInstance tests confirmed passed"
        status: pass
    human_judgment: false
  - id: D4
    description: "All relative markdown links in README resolve to existing files and the solo/team evidence files were not changed by this plan"
    requirement: "BENCH-02"
    verification:
      - kind: other
        ref: "README link check: 63 relative links, 0 broken; git diff --name-only 68f33fa..d7e20fe = README.md only"
        status: pass
    human_judgment: false

duration: 10 min
completed: 2026-12-22
status: complete
---

# Phase 5 Plan 05-08: README с фактическими результатами и итоговая чистая проверка HEAD — Summary

**Russian README documents SAVE-04, RUN-01, the solo/team scheme and exact comparison facts (solo wins on 52702882 vs 89504956 tokens; merge f3e7463) and records a green clean-archive HEAD check with 214/214 tests.**

## Performance

- **Duration:** 10 min
- **Started:** 2026-12-22T18:03Z
- **Completed:** 2026-12-22T18:13Z
- **Tasks:** 2/2
- **Files modified:** 1 deliverable file (`README.md`, new) plus this SUMMARY
- **Measured commits:** 2 in `68f33fa..d7e20fe` (`git rev-list --count`): README task-1 and task-2 commits. The final SUMMARY metadata commit is the third and is not counted.

## Accomplishments

- **Root [README.md](../../../README.md) written in Russian** with all required sections: project/build/run with pinned SDK 11.0.100 and isolated APPDATA; actual SAVE-04 behavior (D-01–D-04, including pair validation, reset to 180×76, repair, proportional fit, no regrowth, presets, shared snapshot, non-preset restore, Unavailable merge); RUN-01 behavior (D-14–D-17: session+SID `Local\` mutex, quiet code-0 second copy, no settings access, Exit/Kill release, Debug-only test scope, outside comparison).
- **Comparison section is sourced only from saved evidence:** solo and team scheme (one fresh solo agent vs Logic/WPF/Tests in separate worktrees with per-role handoffs; orchestrator accounting; fresh reviewer; identical watcher config/exe and one repair attempt per episode); frozen base `7561498e4134009d13859b0580a8a2e5a143af20` / tag `bench-05-base`; preflight `passed`; D-10–D-13 accounting rules and dedup key `(sessionId, data.message.id)`.
- **Exact results copied without rounding:** solo `3646.02` s, `52702882` tokens; team `3499.942` s, `89504956` tokens; per-role breakdown (orchestrator 13785828 / 25540707, solo 26536724, logic 2573494, wpf 15485801, tests 37214951, reviewer 5652460 / 8690003, background-repair 6727870) and token fields; accounting reconciles (raw == unique, duplicates 0, arithmetic mismatches 0). Solo background-repair attempt (failed at git commit, not merged) is counted; team had no repair attempt.
- **D-08 outcome documented:** winner `solo`, reason `fewer-tokens`, tieBreakUsed false, `winnerCandidateSha f385c3282544594d20dc5b50043810c2355e05cb`; integration approval at `2026-12-22T17:32:44.229Z`, merge commit `f3e746310de866acf3cf8b7bb397052fb9ed33fa`; post-integration clean run 201/201 (`3m 13s 281ms`, failed 0, skipped 0). DPI errata: protocol recorded 96/100% from a non-DPI-aware measurement; actual WPF scale 1.25, Win32 DPI 120, AppliedDPI 120 for both runs; same environment, no effect on time/token totals; protocol not rewritten.
- **Limitations included:** one task/one run/one machine/one model set, human pauses and approval wait inside the interval, team topology and coordination cost part of the comparison, RUN-01/README/post-acceptance integration/IN-01 outside it, langwatch absent (DSH/LLM runtime metadata is the source), other-session RUN-01 and manual other-DPI/monitor checks not performed, non-blocking edge-flush residual and extreme-aspect non-proportional clamp, plus the six `unresolved` edge-probe assumptions.
- **Final clean verification green:** `git archive HEAD` of `e34a02f19f2b172c3b85fd3ac41806764ac204e4` extracted to a new empty `C:\Users\User\AppData\Local\Temp\fw05-benchmark\baseline\final-head` (no `.git`, 170 files, zip SHA-256 `a134cc3c…5bd68`). Pinned SDK `11.0.100`; restore, strict build, full test and Release publish all exit 0. Test summary: **total 214, failed 0, succeeded 214, skipped 0, duration 3m 11s 264ms** (`201 SAVE-04 + 13 RUN-01`; all 13 SingleInstance tests confirmed passed, 0 failed/skipped lines). README section 9 records date, SHA, path, commands, durations, exit codes, log hashes and exe size/SHA-256.
- **Evidence integrity:** `git diff --name-only 68f33fa..d7e20fe` is exactly `README.md`; `docs/benchmarks/05/**`, protocol, preflight, comparison.json, run.json, docs/BUILD.md, docs/WATCHER.md, STATE/ROADMAP/REQUIREMENTS, global.json and packages were not modified.

## Task Commits

1. **Task 1 — README:** `e34a02f` `docs(05-08): write README with SAVE-04, RUN-01 and benchmark evidence`
2. **Task 2 — final clean check in README:** `d7e20fe` `docs(05-08): record clean HEAD verification in README`

**Plan metadata:** final `docs(05-08): complete README and final clean HEAD verification plan` commit containing this SUMMARY (third commit; not included in the measured 2).

## Files Created/Modified

- `README.md` (new, 216 lines) — Russian entry point: project/build/run, SAVE-04, RUN-01, solo/team comparison scheme, accounting methodology, results and per-role token tables, D-08/integration, DPI errata, limitations/unresolved assumptions, verification commands and actual final clean-check results.
- `.planning/phases/05-vosstanovlenie-razmera-i-sravnenie-zapuskov/05-08-SUMMARY.md` (new) — this summary.

## Verification Evidence

| Check | Result |
|---|---|
| README required content check | All needles present: SAVE-04, RUN-01, BENCH-01/02/03, `docs/benchmarks/05/protocol.md`, `comparison.json`, `solo/run.json`, `team/run.json`, `solo/handoff.md`, three team handoffs, `ограничени`, `D-08`, `D-10`, `D-17` |
| README relative links | 63 relative markdown links extracted; 0 broken (`Test-Path` for each target) |
| README numeric cross-check | 0 mismatches against `comparison.json`, `solo/run.json`, `team/run.json`, `docs/BUILD.md` (models, startedAt/acceptedAt, durations, totals, per-role records/tokens, token fields, winner/merge/approval, post-integration counts, DPI errata, RUN-01 214/214 + `3m 17s 789ms`) |
| Clean archive | HEAD `e34a02f19f2b172c3b85fd3ac41806764ac204e4`; `git archive HEAD --format=zip`; 170 files; `hasGit=False`; zip SHA-256 `a134cc3c48e2eb1399046a079a2183e1f704805ffbb5827aa4b7a9487f15bd68` (947731 bytes) |
| SDK | `C:\Users\User\.dotnet-sdk-11.0.100\dotnet.exe`; `dotnet --version` exit 0 → `11.0.100` (0.073 s; log SHA-256 `ded1afb7…efbd`) |
| Locked restore | `dotnet restore FloatingWatch.slnx --locked-mode --source https://api.nuget.org/v3/index.json` exit 0, 0.575 s; no NU1903/NU1904/warnings in log (`d367251d…d660`) |
| Strict build | `dotnet build FloatingWatch.slnx --no-restore -warnaserror` exit 0, 2.646 s; `0 Warning(s)`, `0 Error(s)` (`6d20410a…e6d8`) |
| Full test | `dotnet test --solution FloatingWatch.slnx --no-build --no-restore --output Detailed` exit 0, 191.851 s; `total: 214`, `failed: 0`, `succeeded: 214`, `skipped: 0`, `duration: 3m 11s 264ms`; 214 explicit `passed` lines, 0 `failed`/`skipped` lines; SingleInstance 13/13 (`be5d6ae1…7a79`) |
| Release publish | `dotnet publish src/FloatingWatch/FloatingWatch.csproj -c Release --no-restore -o .artifacts/publish` exit 0, 1.020 s; `.artifacts\publish\FloatingWatch.exe` 74240 bytes, SHA-256 `bdb14ae4cba0d1ad0244f9cb9a7ff6236a01740e2b9ef6fd27f1766a6a03f344` (`3441f753…c6e1`) |
| Check interval | `2026-12-22T18:06:28.156Z` — `2026-12-22T18:09:44.356Z` |
| Temp evidence | `C:\Users\User\AppData\Local\Temp\fw05-benchmark\final-head-evidence\final-head-check.json` and `version.log`, `restore.log`, `build.log`, `tests.log`, `publish.log` |
| Evidence untouched | `git diff --name-only 68f33fa..d7e20fe` = `README.md` only; no changes under `docs/benchmarks/05/**`, `docs/BUILD.md`, `docs/WATCHER.md`, `.planning/STATE.md`, `ROADMAP.md`, `REQUIREMENTS.md`, `global.json` |
| Working tree | clean after task commits (`git status --short` empty) |

## Decisions Made

- README was committed in two task commits: task 1 published the full report with a placeholder final section; task 2 archived the actual HEAD (`e34a02f`), ran the clean check and replaced the placeholder with measured facts. No product or test file changed at any point.
- All README numbers are literal saved-evidence values; missing roles in the token table use "—" (with explanation) instead of zero, and no averages/estimates were introduced.
- DPI errata are presented as an explicit erratum without editing the frozen protocol; RUN-01, README, post-acceptance integration and IN-01 are explicitly outside the comparison.
- Per the lead's explicit instruction, STATE.md, ROADMAP.md and REQUIREMENTS.md were not edited and no state/roadmap/requirements commands were run; progress updates remain for the lead/orchestrator.

## Deviations from Plan

None product-scope — the plan was executed as written for both tasks.

Process notes:

1. **Worked directly in the main worktree on `main` and committed there**, as explicitly instructed by the lead (instead of a GSD phase/agent branch). Only `README.md` and this SUMMARY were written.
2. **No separate watcher publish** was run in the final check: the plan's required verification set is version/restore/build/test/Release publish; the full solution build already covers the watcher project. Watcher publication and contract remain documented in `docs/WATCHER.md` and linked from README.
3. **Windows PowerShell execution policy** blocked direct `& script.ps1`; the temp verification script was run with `powershell.exe -NoProfile -ExecutionPolicy Bypass -File`. No repository files were affected; all logs/artifacts live under `%TEMP%\fw05-benchmark`.

**Total deviations:** 0 auto-fixed product issues; 3 process notes.

## Issues Encountered

None blocking. Two README cross-check findings were corrected before the task-1 commit: the protocol SHA-256 was added, and the RUN-01 test duration from `docs/BUILD.md` (`3m 17s 789ms`) was included; both re-checks then passed with 0 mismatches.

## Threat Flags

None — documentation-only changes; no new runtime surface, dependencies, network paths or secrets.

## Known Stubs

None.

## User Setup Required

None — no external services or configuration needed.

## Next Phase Readiness

- Phase 05 documentation is complete: the root README is the single report, and the final clean verification is green and recorded.
- Verified code/README state is commit `e34a02f`; the only later commits are documentation (`d7e20fe` README final section and the SUMMARY metadata commit). Evidence for this plan lives outside the repository in `%TEMP%\fw05-benchmark\final-head-evidence\` and in README section 9.
- State/roadmap/requirements progress updates and any release/merge actions after this SUMMARY are left to the lead. Comparison evidence was not changed.

---

*Phase: 05-vosstanovlenie-razmera-i-sravnenie-zapuskov*
*Completed: 2026-12-22*

## Self-Check: PASSED

- [x] `README.md` exists at the repository root and contains all mandatory sections, required needle strings and 63 resolving relative links.
- [x] Task commits `e34a02f` and `d7e20fe` are ancestors of HEAD; measured `git rev-list --count 68f33fa..d7e20fe == 2`.
- [x] Clean archive of `e34a02f` checked with pinned SDK 11.0.100: exit 0 for version/restore/build/test/publish; total 214, failed 0, succeeded 214, skipped 0; all 13 SingleInstance tests passed.
- [x] README numbers match `comparison.json`, `solo/run.json`, `team/run.json` and `docs/BUILD.md`; final-section numbers match `final-head-check.json`.
- [x] `docs/benchmarks/05/**`, protocol, preflight, comparison, run files, docs/BUILD.md, docs/WATCHER.md, global.json and packages unchanged by this plan (`git diff --name-only 68f33fa..d7e20fe` = `README.md` only).
- [x] SUMMARY frontmatter `requirements-completed: [SAVE-04, BENCH-02, BENCH-03, RUN-01]` matches the plan's `requirements` field; no stubs or threat flags.
