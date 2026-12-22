---
phase: "05"
slug: vosstanovlenie-razmera-i-sravnenie-zapuskov
status: validated
nyquist_compliant: false
wave_0_complete: true
created: 2026-12-22
---

# Проверки этапа 5

Ретроспективный Nyquist-аудит (State B: `05-VALIDATION.md` отсутствовал, SUMMARY всех 8 планов есть). Исследование этапа было пропущено пользователем (`--skip-research`), поэтому нет `05-RESEARCH.md` и исходного контракта RESEARCH/VALIDATION: соответствие оценено по [REQUIREMENTS.md](../../REQUIREMENTS.md), [ROADMAP.md](../../ROADMAP.md), PLAN/SUMMARY и сохранённым доказательствам. Аудит только читал артефакты; новых тестов, правок кода/тестов и коммитов нет. Полный прогон тестов при аудите не перезапускался — использованы сохранённые логи и JSON, у которых выборочно перепроверены сводки, хэши и имена тестов.

`nyquist_compliant: false` (частичное покрытие): SAVE-04 и RUN-01 покрыты MSTest, но BENCH-01–03 по плану и [05-PATTERNS.md](05-PATTERNS.md) проверяются протоколом, сохранёнными данными и README, а не автотестами; часть проверок — человеческое ревью, и несколько реальных сценариев не наблюдались (ниже). Все выполненные автоматические прогоны зелёные, известных падений или пропусков нет.

## Инфраструктура проверок

| Свойство | Значение |
|---|---|
| SDK | `11.0.100`, закреплён в `global.json`; исполняемый файл `C:\Users\User\.dotnet-sdk-11.0.100\dotnet.exe` |
| Тесты | Microsoft.Testing.Platform, MSTest.Sdk 4.5.3; `tests/FloatingWatch.Tests` (`net11.0-windows`, UseWPF, STA); инфраструктура существовала до этапа 5 |
| Восстановление | `dotnet restore FloatingWatch.slnx --locked-mode --source https://api.nuget.org/v3/index.json` |
| Сборка | `dotnet build FloatingWatch.slnx --no-restore -warnaserror` |
| Полный прогон | `dotnet test --solution FloatingWatch.slnx --no-build --no-restore --output Detailed` |
| Публикация | `dotnet publish src/FloatingWatch/FloatingWatch.csproj -c Release --no-restore -o .artifacts/publish` |
| Wave 0 | Не требовался: на закрытии этапа 04 было 150 зелёных тестов; тесты SAVE-04, RUN-01 и регрессии WR-01–WR-04 добавлялись в планах 05-01…05-07 |

## Планы и подтверждения

| План | Задачи и подтверждения | Результат |
|---|---|---|
| 05-01 | WR-01: блокировка до `Exists`/`Load`, детерминированная гонка `LateSecondWatcherReadsTerminalStateOnlyAfterAcquiringLock`, `CorruptStateFailsClosedWithoutRunningCommands`, `SecondWatcherOnSameStateDirectoryExitsAndFirstKeepsRunning`. WR-02: `SnapshotFingerprintResult`, повтор неполного снимка без записи состояния/эпизодов, отказ `RepairCoordinator` от команды — `SnapshotFingerprintIsIncompleteWhenWatchedFileCannotBeRead`, `RepairCoordinatorRefusesIncompleteSnapshotWithoutRunningCommand`, `ExclusiveWatchedFileReadFailureDoesNotOpenEpisodeUntilContentChanges`. RED→GREEN записан в SUMMARY. | 154/154, 0 failed/skipped; build `-warnaserror` exit 0 |
| 05-02 | WR-03: `DirectoryCreatedAfterStartIsWatchedRecursively` (цель наблюдения появилась после старта); WR-04: байтовые лимиты вывода/журнала/отчёта, длинная строка не зависает; `docs/WATCHER.md` обновлён. | 155/155 → 157/157 → 157/157 (три прогона), 0 failed/skipped |
| 05-03 | Тег `bench-05-base` → коммит `7561498e…a143af20`; чистый архив: restore, build, 157/157, publish watcher. `protocol.md` sha256 `735405dc…c202772609` (D-01–D-13, D-17, шесть unresolved). `preflight.json` sha256 `6ba304b5…f871b676`, status `passed`: 7 ролей с фактическими DSH usage-записями, reconciliation/дедупликация, границы интервала и headless watcher repair probe. | exit 0; 157/157; preflight passed |
| 05-04 | Solo-замер SAVE-04: ветка `bench/05-solo`, кандидат `f385c328…c2355e05cb`; 10 сценариев SAVE-04; ревью: раунд 1 `CHANGES_REQUIRED` (крайние пропорции, устаревший пресет) → раунд 2 `APPROVED`; одобрение пользователя 2026-12-22T16:20:52.268Z; `bundle verify` exit 0. | 201/201 (2m 58s 138ms), 0 failed/skipped; status accepted |
| 05-05 | Team-замер SAVE-04: роли `logic`, `wpf`, `tests`; ветка `bench/05-team`, кандидат `bf32e955…83c74cd6e`; 9 сценариев; watcher — 2 эпизода (242/242, 249/249), 0 ремонтов; ранний WPF-дефект early-return при 125% для крайних размеров исправлен (`911eb70`, тест `fb06b50`); одобрение 2026-12-22T17:21:41.824Z. | 249/249 (3m 10s 258ms), 0 failed/skipped; status accepted |
| 05-06 | Публикация sealed→`docs/benchmarks/05` (sha256 копий совпали). `comparison.json`: `winner=solo`, `reason=fewer-tokens`, `tieBreakUsed=false`, `measurementComplete=true`; одобрение интеграции 2026-12-22T17:32:44.229Z; merge `f3e74631…397052fb9ed33fa`; чистая пост-интеграционная проверка. | winner solo; 201/201 (3m 13s 281ms), 0 failed/skipped |
| 05-07 | RUN-01: 13 `SingleInstance`-тестов (8 unit + 5 process): `Local\` + SessionId + SID, вторая копия — тихий `Shutdown(0)` без окна/сообщений/доступа к настройкам, одновременный запуск, Kill→relaunch, освобождение после Exit, Debug-only тестовый scope. Clean snapshot + Release publish + Release smoke. | 13/13; 214/214 в рабочем дереве и чистом снимке; smoke пройден |
| 05-08 | README: SAVE-04, RUN-01, BENCH-01–03, схема, методика, время/токены, ограничения, ссылки: 63 относительные ссылки, 0 битых; числа сверены с `comparison.json`/`run.json`/`docs/BUILD.md` — 0 расхождений. Финальный чистый `git archive` e34a02f…: version, restore, build `-warnaserror`, test, Release publish. | 214/214 (3m 11s 264ms), 0 failed/skipped; restore/build/publish exit 0 |

## Покрытие требований

| Требование | Проверки и артефакты | Класс | Статус |
|---|---|---|---|
| SAVE-04 | `SettingsStoreTests`, `SettingsSizeTests`, `SettingsWindowTests`, `SettingsProcessTests`, `WindowPlacementTests`: восстановление обеих размерностей после Exit, ремонт 180×76, fit без роста, сохранение при Settings close/move/Exit, Unavailable→merge, пресеты/не-пресет, дробные DIP и границы; те же регрессии в 214/214. | MSTest + процессные тесты | COVERED (ручные DPI/монитор — не выполнялись) |
| BENCH-01 | `bench-05-base`, `protocol.md`, `preflight.json`, ревью и одобрения в `run.json`, одинаковые checks/review; изоляция solo→team; watcher с одинаковой конфигурацией и командой. | Артефакты + PowerShell-verify + человеческое ревью | MISSING для MSTest → manual-only (подтверждено данными) |
| BENCH-02 | `preflight.json` (7 ролей), `run.json` (usage records, интервалы, токены), `comparison.json`: reconciled; solo — 297 записей / 52 702 882 токена, team — 382 записи / 89 504 956 токенов; суммы ролей сходятся. | Артефакты + PowerShell-проверки JSON/арифметики | MISSING для MSTest → manual-only (подтверждено данными) |
| BENCH-03 | [README.md](../../../README.md): схема ролей, методика, фактические время/токены, ограничения, ссылки на handoff и исходные данные; needles — 0 отсутствующих, 0 числовых расхождений. | PowerShell-проверки README + человеческое чтение | MISSING для MSTest → manual-only (подтверждено данными) |
| RUN-01 | 13 `SingleInstance`-тестов в 214/214 (8 unit + 5 process), Release smoke, [docs/BUILD.md](../../../docs/BUILD.md). | MSTest + процессные тесты + smoke | COVERED (текущий сеанс; другой сеанс/пользователь — не проверялся) |

## Бенчмарк: сохранённые факты

- **База и протокол.** Тег `bench-05-base` → коммит `7561498e4134009d13859b0580a8a2e5a143af20`; чистый архив: restore/build/test 157/157 (0 failed/skipped) и publish watcher. [protocol.md](../../../docs/benchmarks/05/protocol.md) sha256 `735405dce5da080e88cc419f1d88026f0793ed2771eaf0b54b5990c202772609` (заморожен до назначений); [preflight.json](../../../docs/benchmarks/05/preflight.json) sha256 `6ba304b5d8d6e76d966b24590a0e4fe24c9ccb0fad3e29f30528b6bcf871b676`, status `passed`: 7 ролей, reconciliation/dedup, boundary attribution и watcher repair probe пройдены.
- **Solo.** Ветка `bench/05-solo`, кандидат `f385c3282544594d20dc5b50043810c2355e05cb`; 4 роли (`orchestrator`, `solo`, `reviewer`, `background-repair`), 297 уникальных записей; `startedAt` 15:20:06.248Z → `acceptedAt` 16:20:52.268Z, 3646.02 c, 52 702 882 токена; одобрение 2026-12-22T16:20:52.268Z; полный тест 201/201 (2m 58s 138ms), 0 failed/skipped.
- **Team.** Ветка `bench/05-team`, кандидат `bf32e955dc41f1d7a43bd33db03b6eb83c74cd6e`; 5 ролей (`logic`, `wpf`, `tests`, `orchestrator`, `reviewer`), 382 уникальные записи; `startedAt` 16:23:21.882Z → `acceptedAt` 17:21:41.824Z, 3499.942 c, 89 504 956 токенов; одобрение 2026-12-22T17:21:41.824Z; полный тест 249/249 (3m 10s 258ms), 0 failed/skipped.
- **Сравнение и интеграция.** [comparison.json](../../../docs/benchmarks/05/comparison.json): `fairness.passed=true`, `eligibility` обоих запусков accepted/checksPassed/reviewApproved, `accounting.*.reconciled=true`; `winner=solo`, `reason=fewer-tokens`, `tieBreakUsed=false`, `measurementComplete=true`. У team интервал короче на 146.078 c, но первичный критерий — токены. Одобрение интеграции 2026-12-22T17:32:44.229Z; merge `f3e746310de866acf3cf8b7bb397052fb9ed33fa`; чистая пост-интеграционная проверка 201/201 (3m 13s 281ms), 0 failed/skipped.
- **Watcher и учёт.** Solo: 7 эпизодов, одна фоновая попытка ремонта (`dae7225358c7`, `repair-exhausted`, `attemptsUsed=1`) — изменения не закоммичены из-за отсутствия repo-local git author identity; её токены учтены, код не влит. Team: 2 эпизода, 0 ремонтов. Токены watcher, ревью и фоновых исправлений входят в суммы обоих запусков.
- **DPI-эррата.** Протокол записал 96 DPI / 100% по не-DPI-aware измерению; фактически оба запуска шли при WPF scale 1.25, DPI-aware Win32 `GetDpiForSystem` = 120, `AppliedDPI` = 120 (одна машина, одинаковое окружение). Записано в `comparison.json` (`dpiErrata`) и README; замороженный протокол не переписывался; на сравнение времени/токенов не влияет. Ранняя запись 05-04 про 96 DPI заменена этой эрратой.
- **Границы сравнения.** Одна задача (SAVE-04), один запуск на режим, одна машина, один сеанс пользователя, один набор моделей (`deepseek-account/deepseek-flash` во всех ролях); интервал включает человеческие паузы, ожидание ревью/одобрения и фоновые исправления; топология команды и координационные издержки — часть сравнения; RUN-01, README, пост-приёмочная интеграция и IN-01 вне сравнения (D-17); `langwatch` отсутствовал — источник чисел — фактические метаданные DSH/LLM-рантайма. Выводы не доказывают превосходство команды или агента вообще.

## Ручные и остаточные проверки

| Проверка / риск | Почему не покрыто автоматически | Статус |
|---|---|---|
| RUN-01: реальный запуск из другого сеанса Windows или под другим пользователем | Недоступно в окружении; различие имён по SessionId/SID и независимость областей проверены юнит-тестами, но фактический кросс-сеансный запуск не выполнялся | manual-only, не проверено |
| SAVE-04: реальный другой монитор, ручная смена DPI/отключение монитора | fit проверен тестами с синтетическими мониторами и реальным primary-экраном; фактическое окружение обоих замеров — 125%; ручное наблюдение не выполнялось (перенесено из 03-VALIDATION) | manual-only, не проверено |
| BENCH-01–03: смысловая полнота протокола, справедливость условий, качество README | Скрипты проверяют needles, ссылки, числа и поля JSON, но не оценивают смысл; протокольные ревью кандидатов записаны в `run.json`, одобрения пользователя — в `run.json`/`comparison.json`; отдельного `05-REVIEW.md`/`05-VERIFICATION.md` нет | human review (выполнено в рамках запусков) |
| 6 допущений edge probe | `comparison.json.assumptions`: все 6 `unresolved` — SAVE-04 unclassified; BENCH-01 idempotency; BENCH-01 concurrency; BENCH-02 unclassified; BENCH-03 unclassified; RUN-01 unclassified; `05-SPEC.md` нет | принятые допущения, не проверены |
| Остаточный дефект WPF у края рабочей области | Окно, вплотную прижатое к краю, может попасть в старый early return при WPF-минимуме 1 DIP и выйти за рабочую область на пиксель; невалидные DIP не сохраняются, обязательные регрессии не затронуты | принятый остаточный риск (не блокирует) |
| Экстремальные пропорции `(1,4096)`/`(4096,1)` | После fit минимальная сторона ограничивается 1 DIP, строгая пропорциональность на границе нарушается; сохраняемая пара остаётся валидной | принятый остаточный риск (одобрен ревью) |
| Solo background repair | Попытка не закоммитила изменения (нет repo-local git author identity); токены попытки учтены, код не влит | зафиксировано в 05-04, не блокирует |
| Границы сравнения | Одна задача/один запуск/одна машина/один набор моделей; паузы и одобрения в интервале; RUN-01, README, интеграция, IN-01 вне сравнения; `langwatch` отсутствует | residual risk для выводов |

## Итог

- Состояние: `status: validated`, `nyquist_compliant: false` (частичное покрытие), `wave_0_complete: true`. Известных красных или пропущенных автоматических тестов нет; все сохранённые автоматические прогоны зелёные.
- Перепроверено при аудите: сводки `tests.log` для solo (201/201), team (249/249), post-merge (201/201) и final-head (214/214) — все 0 failed/skipped; 13/13 имён `SingleInstance` в финальном логе со статусом `passed`; `final-head-check.json` — version/restore/build/test/publish exit 0, exe 74 240 байт; sha256 `protocol.md` и `preflight.json` совпадают с записями; README needles — 0 отсутствующих; кандидат-победитель — предок HEAD; ветки `bench/05-solo`, `bench/05-team` и merge-коммит существуют. Темповые доказательства: `%TEMP%\fw05-benchmark\sealed\*`, `...\final-head-evidence\*`, `%TEMP%\fw05-run01\logs\*`.
- Аудит не менял код/тесты, не добавлял тестов и не делал коммитов; единственный созданный артефакт — этот файл.
- Учётные расхождения на момент аудита (не проверочные): [STATE.md](../../STATE.md) всё ещё `status: executing`, «05-07 complete; README next»; чекбоксы SAVE-04/BENCH-01..03/RUN-01 в [REQUIREMENTS.md](../../REQUIREMENTS.md) не отмечены, таблица статусов — Pending; ROADMAP сообщает 8/8 планов, но его правка не закоммичена. Закрывает оркестратор.
