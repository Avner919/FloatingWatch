# Milestones

## v1.0 — FloatingWatch MVP (Shipped: 2026-12-23)

**Phases completed:** 5 phases, 24 plans, 24 tasks
**Milestone audit:** `tech_debt` — 23/23 requirements satisfied, 15/15 cross-phase connections wired, 11/11 E2E flows complete, 0 blockers; 13 grouped tech-debt entries.
**Closeout:** `override_closeout` — user accepted the accumulated tech debt and the stale verification fingerprints of phases 1–4 on 2026-12-23.
**Known verification overrides:** 4 newly acknowledged, 0 carried forward.
**Known gaps / debt:** stale covered digests for phases 01–04; historic open advisory review warnings; manual UAT gaps (other Windows session/user, physical sleep, other DPI scales, live monitor disconnect); partial Nyquist for phase 05; six unresolved edge-probe assumptions; DPI erratum; open phase-5 watcher advisory warnings; temp-only sealed bundles/manifests; documentation drift. Full register: [v1.0-MILESTONE-AUDIT.md](milestones/v1.0-MILESTONE-AUDIT.md) and [v1.0-INTEGRATION-REPORT.md](milestones/v1.0-INTEGRATION-REPORT.md).

**Delivered:** Цифровые часы для Windows 11 с прозрачным окном, темами, размером, настройками и восстановлением позиции/размера; фоновый watcher; SAVE-04, реализованный независимо одним агентом и командой, с воспроизводимым сравнением; README с фактическими результатами; один экземпляр на сеанс Windows.

**Key accomplishments:**

- Рабочие цифровые часы WPF с встроенным Comforter, живыми Settings, темами, непрозрачностью, форматами и Topmost.
- SAVE-03/04: позиция и DIP-пара `widthDip`/`heightDip` восстанавливаются после Exit; невалидный размер ремонтируется к 180×76; fit сохраняется и не растёт на большем экране.
- `FloatingWatch.Watcher`: обнаружение правок, restore/build/test, атомарное состояние и одна попытка фонового исправления в отдельном worktree; окно, журнал и повторный запуск покрыты тестами.
- Сравнение solo против team на одной задаче: solo — 52 702 882 токена / 3 646,020 с; team — 89 504 956 / 3 499,942 с; по D-08 победил solo (fewer-tokens), его кандидат `f385c328…` влит как `f3e7463`.
- RUN-01: sessionId+SID-scoped `Local\` named mutex в `App.OnStartup`; вторая копия молча выходит с кодом 0 до окон и настроек, Exit/Kill освобождают запуск.
- Финальная чистая проверка HEAD: 214/214 тестов (201 SAVE-04 + 13 RUN-01), build 0 warnings, Release publish; README содержит методику, фактические числа, ссылки и ограничения.

**Evidence:** [README](../README.md), [archived roadmap](milestones/v1.0-ROADMAP.md), [protocol](../docs/benchmarks/05/protocol.md), docs/benchmarks/05, `.planning/milestones/v1.0-phases/`.
