---
phase: 05-vosstanovlenie-razmera-i-sravnenie-zapuskov
plan: '04'
subsystem: benchmarking
tags: [benchmark, solo, save-04, accepted, sealed]
requires:
  - phase: 05-vosstanovlenie-razmera-i-sravnenie-zapuskov
    provides: "05-03 passed preflight, frozen protocol, tag bench-05-base"
provides:
  - "Accepted solo SAVE-04 candidate f385c3282544594d20dc5b50043810c2355e05cb on bench/05-solo"
  - "Sealed solo evidence under C:\\Users\\User\\AppData\\Local\\Temp\\fw05-benchmark\\sealed\\solo"
  - "Verified solo bundle sha256 ea5b37ab637027c86f842d4e18f01d672586db7491f084de737b35591a20c64a"
affects: [phase-05, 05-05, 05-06, 05-08]
key-files:
  created:
    - docs/benchmarks/05/solo/handoff.md
  modified: []
key-decisions:
  - "Candidate f385c3282544594d20dc5b50043810c2355e05cb accepted by the user after checks and reviewer approval."
  - "Review round 1 required two fixes in MainWindow: clamp fitted DIP pair to [1,4096] and sync open SizeControl.SelectedIndex after live fit; round 2 approved."
  - "Watcher remained active until acceptedAt; seven episodes recorded, one background repair attempt failed at git commit due missing repo-local author identity and was not integrated; its usage is included."
patterns-established:
  - "Independent clean verification in a detached worktree from the candidate SHA; all check logs SHA-256 recorded in verification.json."
  - "Sealed data plus bundle manifest under temp outside main; solo clone removed before team start."
requirements-completed: [SAVE-04, BENCH-01, BENCH-02]
---

# Phase 5 Plan 05-04: Одиночный замер SAVE-04 — Summary

**Результат:** пользователь явно одобрил одиночный запуск; кандидат принят и запечатан. Команда (05-05) ещё не начиналась.

## Границы и идентичность

- runId: `bench/05-solo`; mode: `solo`; baseline `7561498e4134009d13859b0580a8a2e5a143af20` (`bench-05-base`).
- candidateSha: `f385c3282544594d20dc5b50043810c2355e05cb`; ветка `bench/05-solo`.
- startedAt: `2026-12-22T15:20:06.248Z` (first user/message solo-сессии).
- acceptedAt: `2026-12-22T16:20:52.268Z` (tool/result с выбором пользователя, seq 4722 в корневой сессии).
- durationSeconds: `3646.020`.
- Явное одобрение: «Одобряю одиночный запуск — f385c3282544594d20dc5b50043810c2355e05cb».

## Кандидат

- `92d5a86` feat(save-04): persist and restore widthDip/heightDip clock size
- `ed2d204` test(save-04): cover size validation, fit, merge and restore scenarios
- `4d5e78c` docs(save-04): add solo handoff
- `8d213c9` fix(save-04): clamp fitted DIP size and sync open SizeControl
- `9bdacca` test(save-04): cover extreme aspect fit clamp and live SizeControl sync
- `f385c32` docs(save-04): update solo handoff after review fixes
- Diff: `WatchSettings.cs`, `SettingsStore.cs`, `MainWindow.xaml.cs`; `SettingsSizeTests.cs`, `SettingsProcessTests.cs`, `SettingsStoreTests.cs`, `SettingsWindowTests.cs`; `docs/benchmarks/05/solo/handoff.md`.
- Handoff sha256: `4eaa834474d7e19e11e569ee84a2849a6e950d230f73ece3c9b8dd14156f6838`.

## Независимые проверки (чистый detached worktree)

- SDK 11.0.100; locked restore exit 0; build `-warnaserror` exit 0, 0 warnings, 0 errors; full test exit 0: total 201, failed 0, succeeded 201, skipped 0 (2m 58s 138ms).
- Обязательные сценарии SAVE-04 прошли: Exit/relaunch обеих размерностей; отсутствующая/невалидная половина → 180×76 и стартовый ремонт; fit и сохранение уменьшенного размера без роста; Settings close, drag/move, Exit; чистый Exit не переписывает файл; Unavailable/merge после reload; пресеты и не-пресетовый размер; экстремальные `(1,4096)`/`(4096,1)` после fit остаются валидными и переживают relaunch; открытый SizeControl синхронизируется при live fit.
- Полные логи: `C:\Users\User\AppData\Local\Temp\fw05-benchmark\sealed\solo\checks`; сводка: `...\sealed\solo\verification.json`.

## Ревью

- Раунд 1 на `4d5e78c`: `CHANGES_REQUIRED` — (1) fit мог сохранить DIP < 1 для крайних пропорций; (2) открытый Settings сохранял старый пресет после live fit.
- Раунд 2 на `f385c328`: `APPROVED` после исправлений; новых блокеров нет. Остаточный риск: у крайних пропорций минимальная сторона ограничивается 1 DIP, поэтому строгая пропорциональность на границе нарушается ради валидности пары.

## Фоновый watcher и учёт

- Watcher работал из `runs\solo\work` с канонической конфигурацией sha256 `cd529b3131d2d7e0ec1854baa968f6c53f996ae614b11aa868c5fd1f46e8a9bb`; остановлен после приёмки `2026-12-22T16:21:05.230Z`.
- 7 эпизодов, 1 попытка ремонта (`dae7225358c7`): `repair.finished outcome=failed`, `exitCode=0`, commit null — git commit не прошёл из-за отсутствия repo-local author identity; ветка осталась на базе, изменения не влиты. Остальные эпизоды `succeeded`/`superseded`.
- Все фактические DSH usage-записи четырёх ролей (`orchestrator`, `solo`, `reviewer`, `background-repair`) и временные границы лежат в запечатанном `run.json`; суммы токенов до 05-06 не публикуются. `usage-final.json` содержит 297 уникальных записей; уже принятая граница `acceptedAt` — окончательная для solo.
- Использованы 4 роли: корневой оркестратор `session-1d5c6b27-8198-44b8-98f1-1a1a4f6a0224` (55 записей), solo `c3a824e9-112d-4c52-a7b2-219d526c5130` (131), reviewer `368ee11e-cded-4b2a-a103-9035d5688d19` (47), background-repair `session-0bb609c5-9a9e-4ad4-a1b8-5c68426dc951` (64).

## Запечатывание и уборка

- `sealed\solo\run.json` — `status: accepted`, `approval.sha == candidateSha`, `missing: []`, полные rawUsageRecords; sha256 run.json `0d7b699b945da840147282ecae3db40a8345be93cff927665a4294ca77d022e7`.
- `solo.bundle` sha256 `ea5b37ab637027c86f842d4e18f01d672586db7491f084de737b35591a20c64a`, содержит `refs/heads/bench/05-solo → f385c328…`, требует ровно `bench-05-base`; `git bundle verify` exit 0.
- `manifest.json` sha256 `cd8d000f8748f5bb649fd1ad8d764fe27cc45fc90785d070c266e728885d046f`; `runs\solo` удалён после проверки bundle и manifest.
- `main` продуктовых изменений после `bench-05-base` не получил; solo-данные в `main`/docs не опубликованы. Team-клон ещё не создавался.

## Отклонения и риски

- Фоновая попытка ремонта не смогла закоммитить из-за отсутствия repo-local git author identity; её токены учтены, изменения не интегрированы. Перед следующими работами identity настроена в solo-клоне; это не retroactively меняет исход попытки.
- Реестровый AppliedDPI = 120 (устаревшее значение), фактический `GetDpiForSystem()` = 96; протокольный effective DPI 96 и размеры рабочих областей подтверждены.

## Self-Check: PASSED

- `status=accepted`; `approval.text` содержит полный SHA; `acceptedAt` и `durationSeconds` заполнены; `missing=[]`; roles=4; rawUsageRecords=297.
- Bundle и manifest проверены; solo-клон удалён; main не получил solo-код.
- 05-05/05-06 не выполнялись.
