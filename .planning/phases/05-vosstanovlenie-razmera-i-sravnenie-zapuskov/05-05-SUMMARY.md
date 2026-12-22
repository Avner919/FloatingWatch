---
phase: 05-vosstanovlenie-razmera-i-sravnenie-zapuskov
plan: '05'
subsystem: benchmarking
tags: [benchmark, team, save-04, accepted, sealed]
requires:
  - phase: 05-vosstanovlenie-razmera-i-sravnenie-zapuskov
    provides: "05-03 passed preflight/tag/protocol; 05-04 accepted solo and sealed solo clone removed"
provides:
  - "Accepted team SAVE-04 candidate bf32e955dc41f1d7a43bd33db03b6eb83c74cd6e on bench/05-team"
  - "Sealed team evidence under C:\\Users\\User\\AppData\\Local\\Temp\\fw05-benchmark\\sealed\\team"
  - "Verified team bundle sha256 eabde8c6ba14b1eba8b65a34b7deb3611b9cbe68d4063c6bcf2427242cd9d649"
affects: [phase-05, 05-06, 05-08]
key-files:
  created:
    - docs/benchmarks/05/team/handoffs/logic.md
    - docs/benchmarks/05/team/handoffs/wpf.md
    - docs/benchmarks/05/team/handoffs/tests.md
  modified: []
key-decisions:
  - "Team candidate bf32e955dc41f1d7a43bd33db03b6eb83c74cd6e accepted by the user after checks and final reviewer approval."
  - "Three fresh roles (Logic/WPF/Tests) in separate worktrees from bench-05-base; orchestrator merged approved commits with --no-ff; role review decisions recorded."
  - "Review round 1 required boundary/settings regressions; those exposed a real WPF early-return bug at actual 125% DPI for extreme valid sizes, fixed in 911eb70, tested in fb06b50, clean checks 249/249."
  - "Actual WPF DPI is 125%, not the 96/100% recorded in the frozen protocol from a non-DPI-aware measurement; both runs used the same actual host environment; recorded as errata in comparison/README, protocol not rewritten."
patterns-established:
  - "Team role branches merged into integration while watcher verified the integration tree; watcher episode c28f8721219c passed 249/249 with zero repairs."
  - "Sealed team manifest covers run.json, raw usage, journal, handoffs, prompts, reviews, checks and bundle."
requirements-completed: [SAVE-04, BENCH-01, BENCH-02]
---

# Phase 5 Plan 05-05: Командный замер SAVE-04 — Summary

**Результат:** пользователь явно одобрил командный запуск; кандидат принят и запечатан. Оба замера готовы к сравнению в 05-06.

## Границы и идентичность

- runId: `bench/05-team`; mode: `team`; baseline `7561498e4134009d13859b0580a8a2e5a143af20` (`bench-05-base`).
- candidateSha: `bf32e955dc41f1d7a43bd33db03b6eb83c74cd6e`; ветка `bench/05-team`.
- startedAt: `2026-12-22T16:23:21.882Z` (самый ранний user/message трёх ролей: Logic `.882Z`, WPF `.895Z`, Tests `.911Z`).
- acceptedAt: `2026-12-22T17:21:41.824Z` (tool/result выбора пользователя, seq 5455 корневой сессии).
- durationSeconds: `3499.942`.
- Явное одобрение: «Одобряю командный запуск — bf32e955dc41f1d7a43bd33db03b6eb83c74cd6e».

## Роли, ветки и коммиты

- Logic: `bench/05-team-logic`; HEAD `62709e9f675b9dd2d466058e6177ee6948cfcfe8`; код `a3c5f1138fd6476167dd70a95ad9e56f441d6c48`; handoff `docs/benchmarks/05/team/handoffs/logic.md` sha256 fbae3b41826ab94750fbe0647895c22ecd82169241b76ece1549ae1c0be691a0.
- WPF: `bench/05-team-wpf`; HEAD `5dd96b18d46fb04e0fa8bf039898b70d6f87b5ed`; код `d2f6573c26fe1266b750f7e537813590b33fa33e` и fix `911eb700e839e67ef7d8cf16e22bfd90a0e33654`; handoff sha256 8a8a2a887e037702a9fcafa521e1a4d279b1332c58c03c91d1e7ae31eb2afaf8.
- Tests: `bench/05-team-tests`; HEAD `51f619f8f1c5a511cf263d1bf60b474d97c633d4`; тесты `0e6d146acf5d198f587351852e213eb413531e8b` и регрессии `fb06b50c916a04604a3a4a3a9785649ffed8469e`; handoff sha256 33f58b7ed0abeda4ba5ec9c2193d1358517df2cd5228b0d23cc088ec86862588.
- Integration merge commits: `5b8cc74`, `2cdde37`, `a0e9e1a` (первая сборка) and `d27f655`, `bf32e955` (после ревью); оригинальные author/SHA ролей сохранены.

## Независимые проверки (чистый detached worktree)

- `runs\team\verify` на `bf32e955…`: SDK 11.0.100; locked restore exit 0; build `-warnaserror` exit 0 (0 warnings, 0 errors); full test exit 0: **total 249, failed 0, succeeded 249, skipped 0**, duration 3m 10s 258ms.
- Прошли все прежние 242 сценария и 7 новых тестовых случаев: экстремальные `(1,4096)`/`(4096,1)` после fit и relaunch; выбор пресета при открытых Settings в маленькой рабочей области с live fit (`SizeControl.SelectedIndex=-1`, `ClockSizeIndex=-1`, сохранение fitted-пары); геометрия fit на 100%/125%.
- Полные логи: `sealed\team\checks`; сводка `sealed\team\verification.json`. `diff` ограничен 4 продуктовыми файлами, 5 тестовыми файлами и 3 handoff; `git diff --check` чист.

## Ревью

- Pre-integration: свежий ревьюер одобрил Logic, WPF и Tests по отдельности (16:41:26Z).
- Final на `a0e9e1a9…`: `CHANGES_REQUIRED` — не хватало регрессий на extremes и live Settings sync; код WPF-фикса/поведения проверен.
- Фикс WPF `911eb70`, регрессии Tests `fb06b50`; final на `bf32e955…`: `TEAM_REVIEW: APPROVED` в 17:20:30Z.
- Остаточный неблокирующий край: окно вплотную к краю рабочей области может взять старый early-return, если WPF-минимум выталкивает прямоугольник на 1 px; невалидные DIP не сохраняются.

## Watcher и DPI

- Watcher: тот же exe sha256 `74f4779e…ef1`, та же конфигурация sha256 `cd529b31…9bb`, PID 12912; `startedAt` 16:22:31.333Z; остановлен 17:21:54.432Z. Эпизоды `346ae9d3027b` (242/242) и `c28f8721219c` (249/249) — оба `succeeded`, 0 repair-попыток.
- **DPI errata:** фактический WPF `DpiScaleX=1.25`, Win32 DPI=120, registry AppliedDPI=120 (125%); замороженный протокол зафиксировал 96 (100%) из не-DPI-aware замера. Оба режима работали на одной машине и в одной фактической среде; это ошибка записи протокола (errata), а не изменение среды между запусками. Исправить в comparison/README, не переписывая протокол.
- Лёгкая процедурная поправка Logic: в стартовом промпте был typo пути SDK, исправлен сообщением 16:23:29.593Z; на задание не влияло.

## Учёт и запечатывание

- Фактические usage-записи пяти ролей (orchestrator, Logic, WPF, Tests, reviewer) в границах `[startedAt, acceptedAt]`: `sealed\team\run.json` (382 raw-записи) и `usage-final.json`; суммы токенов до 05-06 не публикуются.
- `run.json` sha256 `aa7285846f3d4a5423b2cff273c838c0c8be1a288cd006f657ba0e54e00bf324`; `manifest.json` sha256 `70c4cd27103228806860a54f8b191a3f819721bd2c9963ab9fa262dd4f9d22b4`.
- `team.bundle` sha256 `eabde8c6ba14b1eba8b65a34b7deb3611b9cbe68d4063c6bcf2427242cd9d649`; `git bundle verify` exit 0; содержит `refs/heads/bench/05-team → bf32e955…`, требует ровно base.
- `runs\team` удалён после проверки bundle; solo-клон уже был удалён. `main` продуктовых изменений не получил; в 05-06 публикация и решение о победителе.

## Отклонения

- DPI errata (см. выше).
- Избыточная тестовая итерация после ревью вскрыла WPF-минимум-баг 125%; исправлена и покрыта регрессиями.
- Ручной desktop UAT на других DPI/реальных мониторах не выполнялся; автоматические WPF-тесты покрывают обязательные сценарии и 125%.

## Self-Check: PASSED

- `status=accepted`, `approval.sha == candidateSha`, `missing=[]`, `acceptedAt`/`durationSeconds` заполнены, roles=5, rawUsageRecords=382.
- Bundle/manifest проверены; team-клон удалён; main не получил командный продукт до 05-06.
- 05-06/05-07/05-08 не выполнялись.
