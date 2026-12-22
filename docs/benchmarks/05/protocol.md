# Протокол сравнения запусков FloatingWatch — этап 05

Статус документа: заморожен до выдачи задания на SAVE-04; изменения после выдачи задания запрещены.

## Замороженная база

- **Дата заморозки:** 2026-12-22.
- **Тег:** `bench-05-base` (аннотированный).
- **Полный SHA:** `7561498e4134009d13859b0580a8a2e5a143af20`.
- **Коммит-родитель по истории:** после `05-01`/`05-02` (WR-01–WR-04 и документация к ним) и служебных коммитов `.planning`; тег создан на текущем `main` до любых правок 05-03.

### Что входит в базу

Продуктовые изменения относительно закрытия этапа 04 (`59839fe`) — только исправления WR-01–WR-04 и документация к ним:

- **WR-01:** `src/FloatingWatch.Watcher/Program.cs` — `Directory.CreateDirectory` → `WatcherProcessLock.Acquire` (`FileShare.None`) → `Exists`/`Load` состояния; блокировка удерживается весь цикл и освобождается при выходе/ошибке загрузки. Внутренний шов `RunWatcherAsync(..., beforeLock)` в бою равен `null`.
- **WR-02:** `src/FloatingWatch.Watcher/WatchScope.cs`, `WatcherLoop.cs`, `RepairCoordinator.cs` — `SnapshotFingerprintResult(IsComplete, Fingerprint)`, пофайловый `IncrementalHash` и слияние только после полного чтения, явный неполный снимок; `WatcherLoop` повторяет неполный снимок без записи состояния и без открытия эпизода; `RepairCoordinator` возвращает `Failed` на неполном снимке.
- **WR-03:** `src/FloatingWatch.Watcher/WatcherLoop.cs` — подписка на ближайший существующий предок отсутствующей цели `watch` с `IncludeSubdirectories=true`, дедупликация каталогов без учёта регистра, пересборка подписок при `Error`/исчезновении корня наблюдения.
- **WR-04:** `src/FloatingWatch.Watcher/ProcessCommand.cs`, `WatcherLoop.cs`, `RepairCoordinator.cs` — одновременное чтение stdout/stderr фиксированными буферами 8 KiB в байтовые кольцевые хвосты (28672 байт на поток), байтовые лимиты полей журнала 8192 байт UTF-8 и отчёта 65536 байт UTF-8, корректное усечение UTF-8.
- Тесты WR-01–WR-04 в `tests/FloatingWatch.Tests/WatcherChangeDetectionTests.cs`, `WatcherEpisodeStateTests.cs`, `WatcherProcessTests.cs`, `WatcherRepairTests.cs`, `WatcherVerificationTests.cs`.
- `docs/WATCHER.md` — актуальное описание поведения и раздела «После исправлений WR-01–WR-04».

### Что входит в тег помимо WR-01–WR-04

- Под `.planning/` (не продукт): изменённые `ROADMAP.md`, `STATE.md`, `state.json` и добавленные материалы этапа 05 — `05-CONTEXT.md`, `05-DISCUSSION-LOG.md`, `05-PATTERNS.md`, планы `05-01`…`05-08`, `05-01-SUMMARY.md`, `05-02-SUMMARY.md`.
- Других продуктовых, WPF, Core, тестовых или документационных изменений вне перечисленного нет.

### Что в базу не входит

- **SAVE-04** (поля размера в `WatchSettings`/`SettingsStore`, поведение восстановления размера, тесты и UI-изменения размера) — в `bench-05-base:src/FloatingWatch.Core/WatchSettings.cs` полей `widthDip`/`heightDip` нет.
- **RUN-01** (запрет второго экземпляра часов) — `src/FloatingWatch/App.xaml` сохраняет `StartupUri="MainWindow.xaml"`.
- **README** и `docs/benchmarks/` — в дереве тега отсутствуют (`git ls-tree bench-05-base README.md docs/benchmarks` пуст).
- **IN-01** и прочие замечания этапа 4, кроме WR-01–WR-04.
- Изменения `main` после тега: только протокол, пробная запись и `SUMMARY` этого плана; замеры начинаются только при `preflight.json.status == passed`.

### Чистая проверка базы

Из `git archive bench-05-base --format=zip` распакован чистый снимок без `.git` в `C:\Users\User\AppData\Local\Temp\fw05-benchmark\baseline\clean-05-base` (150 файлов, `snapshot-has-git=False`). Команды выполнялись из корня снимка с закреплённым SDK `C:\Users\User\.dotnet-sdk-11.0.100\dotnet.exe` (каталог добавлен в `PATH`):

| Команда | Результат |
|---|---|
| `dotnet --version` | `11.0.100` |
| `dotnet restore FloatingWatch.slnx --locked-mode --source https://api.nuget.org/v3/index.json` | код 0; восстановлены 4 проекта |
| `dotnet build FloatingWatch.slnx --no-restore -warnaserror` | код 0; 0 предупреждений, 0 ошибок |
| `dotnet test --solution FloatingWatch.slnx --no-build --no-restore --output Detailed` | код 0; `total: 157`, `failed: 0`, `succeeded: 157`, `skipped: 0`, `duration: 3m 14s 094ms` |
| `dotnet publish src/FloatingWatch.Watcher/FloatingWatch.Watcher.csproj -c Debug --no-restore -o artifacts/watcher/host` | код 0; `artifacts/watcher/host/FloatingWatch.Watcher.exe` существует |

**SHA тега:** `git rev-parse 'bench-05-base^{commit}'` = `7561498e4134009d13859b0580a8a2e5a143af20`.
