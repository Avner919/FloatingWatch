# Project Retrospective

*A living document updated after each milestone. Lessons feed forward into future planning.*

## Milestone: v1.0 — FloatingWatch MVP

**Shipped:** 2026-12-23
**Phases:** 5 | **Plans:** 24 | **Tasks:** 24

### What Was Built

- Цифровые часы WPF с прозрачным окном без рамки, встроенным Comforter, меню, живыми настройками темы/непрозрачности/формата/Topmost.
- Надёжное сохранение настроек: позиция в DIP, восстановление и ремонт после повреждений, SAVE-04 для `widthDip`/`heightDip` 1–4096 DIP, сохранение fit-уменьшения, защита от роста и корректный merge после Unavailable.
- `FloatingWatch.Watcher`: фоновое наблюдение, restore/build/test, атомарное состояние, одна попытка исправления в отдельном worktree; тесты на гонку, блокировки, усечённый вывод и восстановление после перезапуска.
- Воспроизводимое сравнение solo и team на одной задаче SAVE-04: solo — 52 702 882 токена / 3 646,020 с, team — 89 504 956 / 3 499,942 с; победитель solo по меньшим токенам (D-08), кандидат `f385c328…` влит как `f3e7463`.
- RUN-01: именованный mutex в области sessionId+SID, тихий выход второй копии с кодом 0 до создания окна и чтения настроек, освобождение при Exit/Kill.
- README с фактическими числами, handoffs, методикой и ограничениями; финальный чистый прогон 214/214 тестов.

### What Worked

- Отдельные worktree, handoffs и независимое ревью ролей до интеграции; повторное ревью после исправлений.
- Замороженный protocol/preflight и обязательные фактические usage-записи DSH с дедупликацией; сравнение пересчитывается из сырых данных, а не из README.
- Чистые detached/архивные снимки для проверок; полный MSTest-набор ловит регрессии между фазами.
- Явные хард-гейты: приёмка пользователем, отдельное одобрение интеграции, security/code-review/validation артефакты.

### What Was Inefficient

- Preflight заблокировался из-за глубины субагента и отключённых в headless-профиле auth/credentials-плагинов; понадобился overlay и отдельная проверка.
- DPI был зафиксирован как 96 по не-DPI-aware замеру; фактическая среда 125% проявилась только в WPF-регрессии — потребовалась errata.
- Solo-review нашёл два дефекта, а team-review — два пробела в тестах; их исправление потребовало дополнительных циклов и токенов.
- В solo фоновый repair упал на git commit из-за не настроенной repo-local identity; стоимость учтена, правки не влиты.
- Накопился техдолг: stale-отпечатки верификаций 1–4, ручные UAT-пробелы, открытые advisory-предупреждения, документационный drift; v1.0 закрыта с `override_closeout`.

### Patterns Established

- Контрактные решения и критерии приёмки фиксировать в CONTEXT/protocol до работы.
- Для сравнения режимов сохранять сырые usage-записи и пересчитывать по ним итог; границы времени — UTC, паузы и ревью включаются.
- Проверять DPI из DPI-aware процесса/WPF, а не из общего PowerShell.
- Для каждого нового worktree заранее задавать git identity и проверять состояние до выдачи задания.
- Перед archive прогонять свежую верификацию и чистить документационные леджеры, чтобы не закрывать веху с override.

### Key Lessons

1. Проверка на чистом снимке и независимый ревьюер важнее скорости: они поймали реальные дефекты границ и UI-синхронизации.
2. Измерения без prereq-проверки (учёт токенов, DPI, identity, headless auth) превращаются в долг; проверять их до старта.
3. После больших изменений старые VERIFICATION-отпечатки становятся stale; обновлять их до milestone close, а не принимать override по умолчанию.

### Cost Observations

- Model mix was not instrumented as a milestone-wide percentage; the benchmark run totals are exact and published in README/comparison.json.
- Only the two benchmark runs have complete token accounting (solo 52 702 882; team 89 504 956, all roles included). README, RUN-01, integration and later cleanup are outside comparison.
- Notable: team spent more tokens while finishing sooner; D-08 prioritizes tokens, so solo won.

---

## Cross-Milestone Trends

### Process Evolution

| Milestone | Sessions | Phases | Key Change |
|-----------|----------|--------|------------|
| v1.0 | not separately instrumented | 5 | Initial shipped milestone; role worktrees/handoffs; frozen protocol; measured solo-vs-team comparison. |

### Cumulative Quality

| Milestone | Tests | Coverage | Zero-Dep Additions |
|-----------|-------|----------|-------------------|
| v1.0 | 214/214 final clean HEAD | 23/23 requirements; integration 15/15, flows 11/11 | 0 packages; .NET/WPF/MSTest only |

### Top Lessons (Verified Across Milestones)

1. Чистый снимок + полный набор тестов — обязательная основа приёмки.
2. Контракт и границы измерения должны быть зафиксированы до эксперимента.
