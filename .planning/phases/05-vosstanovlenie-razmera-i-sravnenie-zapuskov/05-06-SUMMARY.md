---
phase: 05-vosstanovlenie-razmera-i-sravnenie-zapuskov
plan: '06'
subsystem: benchmarking
tags: [benchmark, comparison, winner, integration, post-merge-verification]
requires:
  - phase: 05-vosstanovlenie-razmera-i-sravnenie-zapuskov
    provides: "05-04 solo accepted and sealed; 05-05 team accepted and sealed"
provides:
  - "Published sealed evidence in docs/benchmarks/05/solo and docs/benchmarks/05/team"
  - "docs/benchmarks/05/comparison.json with D-08 winner solo (fewer tokens)"
  - "Merged solo candidate f385c3282544594d20dc5b50043810c2355e05cb into main as f3e746310de866acf3cf8b7bb397052fb9ed33fa"
  - "Post-integration clean verification 201/201 and restored size scenarios"
affects: [phase-05, 05-07, 05-08]
key-files:
  created:
    - docs/benchmarks/05/comparison.json
    - docs/benchmarks/05/solo/run.json
    - docs/benchmarks/05/solo/handoff.md
    - docs/benchmarks/05/team/run.json
    - docs/benchmarks/05/team/handoffs/logic.md
    - docs/benchmarks/05/team/handoffs/wpf.md
    - docs/benchmarks/05/team/handoffs/tests.md
  modified: []
key-decisions:
  - "D-08 winner: solo (52,702,882 total actual tokens) over team (89,504,956); both passed identical checks. Team's shorter interval (3,499.942 s vs 3,646.020 s) does not matter because tokens are the primary criterion and differ."
  - "Separate user approval to merge solo candidate f385c3282544594d20dc5b50043810c2355e05cb was received at 2026-12-22T17:32:44.229Z; merged as f3e746310de866acf3cf8b7bb397052fb9ed33fa."
  - "Actual WPF DPI 125% is an erratum to the frozen protocol's 96/100%; both runs came from the same actual environment; no comparison effect recorded in comparison.json and README to carry the caveat."
patterns-established:
  - "Comparison recomputes unique raw usage sums, per-role sums, durations and fairness before choosing a winner; any disagreement gives reason invalid-comparison and no winner."
  - "Post-merge verification from git archive HEAD in a clean directory; exact tree match with approved winner checked by empty src/tests diff."
requirements-completed: [SAVE-04, BENCH-01, BENCH-02, BENCH-03]
---

# Phase 5 Plan 05-06: Публикация, победитель, интеграция — Summary

## Публикация и ветки

- Побайтно из `sealed\solo` и `sealed\team` опубликованы run.json и все handoff в `docs/benchmarks/05/...`; sha256 всех опубликованных копий совпадают с запечатанными оригиналами.
- Из проверенных bundle восстановлены ветки `bench/05-solo` → `f385c3282544594d20dc5b50043810c2355e05cb` и `bench/05-team` → `bf32e955dc41f1d7a43bd33db03b6eb83c74cd6e`. `bench-05-base` → `7561498e4134009d13859b0580a8a2e5a143af20`.
- До интеграции main не менял `src`/`tests` после тега; `comparison.json` и docs только опубликованы.

## Автоматическое сравнение D-08

| | Solo | Team |
|---|---:|---:|
| Итог | accepted | accepted |
| Всего фактических токенов | **52 702 882** | 89 504 956 |
| Уникальных usage-записей | 297 | 382 |
| Дубликатов / арифметических ошибок | 0 / 0 | 0 / 0 |
| `reportedTotal` = сумма ролей = raw | 52 702 882 | 89 504 956 |
| `durationSeconds` | 3 646,020 | 3 499,942 |
| Проверки | exit 0: 201/201 | exit 0: 249/249 |

- `measurementComplete=true`, `fairness.passed=true`: одинаковые baseline, protocol SHA-256, watcher config и exe, одинаковый набор проверок; хост, ОС, SDK и фактическая среда те же.
- **winner: solo**, **reason: fewer-tokens**. Solo использует на 36 802 074 токена меньше; более короткий интервал team (на 146,078 с) — только тай-брейк и не применяется при разнице токенов. `tieBreakUsed=false`.
- Полные per-role totals и сырые записи — в `docs/benchmarks/05/solo/run.json` и `docs/benchmarks/05/team/run.json`; проверки и допущения — в `docs/benchmarks/05/comparison.json`.
- DPI errata зафиксирована в comparison.json: фактический WPF DPI 125% / scale 1.25 / Win32 120 / registry 120, протокольная запись 96 — артефакт не-DPI-aware замера; оба запуска шли в одной фактической среде, на сравнение токенов/времени не влияет; замороженный протокол не переписывался. Предупреждение должно перейти в README.

## Решение пользователя об интеграции

- Дословный ответ: «Одобряю интеграцию — f385c3282544594d20dc5b50043810c2355e05cb».
- Время получения: `2026-12-22T17:32:44.229Z` (tool/result seq 5627 корневой сессии).
- `comparison.json.integration`: `status=approved`, `approved=true`, `approval.sha=f385c…`, approval текст/время/источник; запись была закоммичена до merge (`baeac3c`).

## Интеграция и чистая проверка

- Merge: `git merge --no-ff bench/05-solo` → merge commit `f3e746310de866acf3cf8b7bb397052fb9ed33fa`; SHA победителя — ancestor HEAD; diff `src`/`tests` против `f385c328…` пуст; merge сохранил оригинальные коммиты.
- Файлы изменения (base→winner): 3 продуктивных (`WatchSettings.cs`, `SettingsStore.cs`, `MainWindow.xaml.cs`), 4 тестовых (`SettingsSizeTests.cs` новый, `SettingsStoreTests.cs`, `SettingsWindowTests.cs`, `SettingsProcessTests.cs`), handoff solo. README, RUN-01, IN-01 в merge отсутствуют.
- Пост-интеграционная проверка из `git archive HEAD` → `...\baseline\post-merge` (zip sha256 0c3fd4cc…6180f7): SDK 11.0.100; locked restore exit 0; build `-warnaserror` exit 0, 0 warnings, 0 errors; full test exit 0: **201 total, failed 0, succeeded 201, skipped 0**, duration 3m 13s 281ms. Логи: `sealed\comparison\post-merge`.
- Все обязательные сценарии SAVE-04 подтверждены тестами той же сборки: Exit/relaunch обеих размерностей, невалидный/отсутствующий размер → 180×76 + ремонт, уменьшение с сохранением, Settings close/move/Exit, чистый Exit, Unavailable/merge, пресеты и не-пресетовый размер, дробные DIP и границы.
- `comparison.json.integration`: `mergedCandidateSha=f385c328…`, `mergeCommit=f3e74631…`, 8 filesChanged, `postIntegrationVerified=true`. Коммит обновления: `e0fddec`.

## Состояние после плана

- В `main` теперь интегрирован SAVE-04 solo-реализации; team-ветка и оба bundle сохранены для аудита.
- RUN-01 (05-07) и README/финальная проверка (05-08) ещё не выполнялись.
- DPI errata и ограничения (ручной UAT на других DPI не выполнялся; узкий WPF-край) перечислены в comparison.json и должны попасть в README.

## Self-Check: PASSED

- `comparison.json`: winner solo, fairness true, accounting reconciled true both, measurementComplete true, approved true, postIntegrationVerified true.
- Опубликованные run.json побайтно равны sealed; ветки восстановлены и соответствуют принятым candidateSha; main содержит победителя как ancestor и чистое дерево после коммита.
