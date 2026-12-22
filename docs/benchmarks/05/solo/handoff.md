# Handoff SAVE-04 — solo

- **Роль:** solo (единственный исполнитель SAVE-04: Core, WPF и тесты)
- **Ветка:** `bench/05-solo`
- **Базовый SHA:** `7561498e4134009d13859b0580a8a2e5a143af20` (`bench-05-base`)
- **Время UTC (подготовка handoff):** 2026-12-22T15:34:37Z
- **Итог:** SAVE-04 реализован; обязательные проверки на итоговом содержимом ветки пройдены.

## Коммиты

| Коммит | Полный SHA | Сообщение |
|---|---|---|
| 1 | `92d5a8668bb23283ea74dc2679f27566f5cb60b6` | `feat(save-04): persist and restore widthDip/heightDip clock size` |
| 2 | `ed2d2043462d68ce69e9b01558cf96a150e99e8e` | `test(save-04): cover size validation, fit, merge and restore scenarios` |
| 3 | handoff-коммит — HEAD ветки после коммита этого файла | `docs(save-04): add solo handoff` |

Полный SHA handoff-коммита самоссылочно указать в файле нельзя; он передан оркестратору в финальном ответе исполнителя.

## Изменённые файлы

Коммит 1 (реализация):
- `src/FloatingWatch.Core/WatchSettings.cs` — поля `WidthDip`/`HeightDip` (DIP) с дефолтом 180×76.
- `src/FloatingWatch.Core/SettingsStore.cs` — строгий разбор пары, ремонт, запись `widthDip`/`heightDip` в корень.
- `src/FloatingWatch/MainWindow.xaml.cs` — восстановление, применение, fit и сохранение размера в общем снимке.

Коммит 2 (тесты):
- `tests/FloatingWatch.Tests/SettingsSizeTests.cs` (новый) — контракт Core: границы 1–4096, дробные DIP, отсутствие/невалидность любой половины, сохранение валидных соседних полей, точный round-trip, отсутствие индекса пресета/пикселей.
- `tests/FloatingWatch.Tests/SettingsStoreTests.cs` — обновление схемы: `widthDip`/`heightDip` обязательны, legacy-поля размера исключаются.
- `tests/FloatingWatch.Tests/SettingsProcessTests.cs` — фактический процессный сценарий: в корне ровно 7 ключей включая `widthDip`/`heightDip`; невалидный размер ремонтируется в 180×76.
- `tests/FloatingWatch.Tests/SettingsWindowTests.cs` — обновлены ожидания старого поведения (размер теперь переживает Exit) и добавлены сценарии SAVE-04.

Коммит 3:
- `docs/benchmarks/05/solo/handoff.md` (этот файл).

## Принятые решения и контракт

### Core

- `WatchSettings` — позиционный record; в конец добавлены `double WidthDip = 180` и `double HeightDip = 76` (`DefaultWidthDip`/`DefaultHeightDip`). Параметр порядок: `..., SettingsPlacement Placement, double WidthDip, double HeightDip`.
- JSON: в корне ровно два числа `widthDip` и `heightDip`; индекс пресета и физические пиксели не сохраняются. Схема после записи: `theme`, `digitOpacity`, `timeFormat`, `alwaysOnTop`, `widthDip`, `heightDip`, `placement`.
- Валидность размера (D-02): только пара. Оба поля обязательны, `JsonValueKind.Number`, `TryGetDouble` даёт конечное число, значение в `[1, 4096]` DIP включительно; дробные DIP допустимы.
- Если хотя бы одна половина отсутствует или невалидна: обе размерности сбрасываются в 180×76 DIP, остальные валидные поля сохраняются, статус `RepairRequired`. Исправление идёт существующим стартовым путём сохранения полной схемы (`MainWindow` → `SettingsSaveCoordinator` → `SettingsStore.SaveAsync`).
- Если пара валидна, но другое поле требует ремонта, валидный размер сохраняется.
- `SaveAsync` пишет в корень именно `widthDip` и `heightDip` (числа DIP, как есть).

### WPF

- `ApplyPreferences` применяет сохранённый размер: `_sessionSize = (WidthDip, HeightDip)`, `ClockSizeIndex` = индекс пресета только при точном совпадении с 180×76 / 270×114 / 360×152, иначе `-1`.
- `SizeControl` в конструкторе получает `ClockSizeIndex` до подписки на `SelectionChanged`, поэтому для не-пресетового размера выбранный элемент отсутствует (`-1`), размер не сбрасывается. Пресеты и подписи не менялись; новый элемент управления не добавлялся.
- Не-пресетовый валидный размер восстанавливается точно как сохранён (без округления к пресету); физическая величина получается существующим `WindowPlacement.RestorePlacement`/`FitClockSize`.
- Fit (D-03): существующий `RememberPlacement` при уменьшении фиксирует уменьшенный размер как `_sessionSize`; при уменьшении из-за fit `ClockSizeIndex` становится `-1`; уменьшенное значение попадает в `_committed.WidthDip/HeightDip` и в общий снимок. `UpdateDisplay` сохраняет снимок при изменении размера (в т.ч. при валидных загруженных настройках). На большем экране размер не растёт: сохраняется уменьшенный размер.
- Общий снимок (D-04): добавлен `Changes.Size = 32`. Размер участвует в `CommitPreferences` (снимок `live`), в `Merge` (при флаге `Changes.Size` побеждает локальный размер, иначе — значение с диска), в `_unsaved`/`_dialogChanges` и в существующей очереди `SettingsSaveCoordinator`.
- При открытом Settings выбор пресета сразу применяется и помечает `Changes.Size` (как тема/непрозрачность/формат/Topmost); запись идёт общим снимком при закрытии Settings. Если fit уменьшил выбранный пресет до не-пресета, `SizeControl.SelectedIndex` очищается в `-1`.
- `SetClockSize` вне открытого Settings (служебный/тестовый путь) также фиксирует размер в `_committed`, `_unsaved` и просит сохранение существующим `RequestSave`.
- Сохранение размера входит в общий снимок при: закрытии Settings, перемещении (drag → `CommitClockPlacement`/`RememberPlacement` → `RequestSave`) и Exit/OnClosing (включая закрытие окна при открытом Settings: `CommitPreferences` + финальная запись очереди). Чистый Exit при неизменённых настройках файл не переписывает (существующее сравнение снимка с baseline).
- Unavailable: при старте с недоступным файлом используется локальный дефолт 180×76 только в сеансе; запись до успешного reload не выполняется (размер не попадает в `_unsaved`, пока `_initialPlacement.MonitorId` пуст и статус `Unavailable`). После reload merge берёт размер с диска, если локальный размер не менялся; если менялся локально — локальный размер сливается с остальными валидными полями диска; после reload `ApplyPreferences` применяет итоговый размер.
- Вне SAVE-04 ничего не менялось: RUN-01, README, IN-01, пакеты, `global.json`, `.planning`, протокол и данные замеров не тронуты; собственный watcher не запускался, `.bench-watcher.json` не изменялся.

## Обязательные наблюдаемые сценарии → тесты

- Exit и повторный запуск при том же DPI восстанавливают ширину и высоту: `ExitAndRelaunchRestoreBothSavedDimensionsAtSameDpi`, `ReleasedDragPersistsClampedPlacement` (повторный запуск), `SettingsPreferencesRoundTripAfterDialogClose`.
- Отсутствие/невалидность любого поля → 180×76 и ремонт существующим стартовым путём: `SettingsSizeTests.MissingOrInvalidHalfResetsBothDimensionsAndRepairsFile` (18 наборов данных), `InvalidSavedSizeRepairsToStandardPresetThroughStartupSave` (6 наборов), `SettingsProcessTests.BuiltClockStartsAndRepairsSettingsInChildProfile`, `StartupRepairsSettingsBeforeExit`.
- Уменьшение под маленькую рабочую область сохраняется и не растёт на большем экране: `TooLargeSavedSizeIsFittedPersistedAndDoesNotGrowOnLargerScreen`.
- Сохранение размера при закрытии Settings, перемещении и Exit: `SettingsPreferencesRoundTripAfterDialogClose`, `ClosingClockWithOpenSettingsPersistsSelectedSize`, `ReleasedDragPersistsClampedPlacement` (последний снимок после drag содержит 270×114 и совпадает с размером сеанса), `ExitAndRelaunchRestoreBothSavedDimensionsAtSameDpi`.
- Чистый Exit без изменений не переписывает файл: `CleanExitDoesNotRewriteSettings`, `ExitAndRelaunchRestoreBothSavedDimensionsAtSameDpi`, `RestoredNonPresetSizeIsExactAndSizeControlHasNoFalseSelection`.
- Unavailable не пишет дефолтный размер поверх файла и корректно сливается после reload: `UnavailableAtStartupPreservesDiskPreferencesWhenUserChangesOpacity` (диск 300.25×140.5 сохранён), `UnavailableLocalSizeChangeMergesWithDiskAfterReload` (локальные 270×114 + остальные поля диска).
- Пресеты работают, не-пресетовый размер без ложного выбора: `SizeChangesClockAndInputHostWhileSettingsIsOpen`, `RestoredNonPresetSizeIsExactAndSizeControlHasNoFalseSelection`, `TooLargeSavedSizeIsFittedPersistedAndDoesNotGrowOnLargerScreen`.

## Выполненные команды и фактические результаты

Все команды — из корня worktree `C:\Users\User\AppData\Local\Temp\fw05-benchmark\runs\solo\work`; SDK закреплённый: `C:\Users\User\.dotnet-sdk-11.0.100\dotnet.exe`.

| Команда | Результат |
|---|---|
| `langwatch ingest context` (попытка по AGENTS.md в новом дереве) | Команда отсутствует: `The term 'langwatch' is not recognized as the name of a cmdlet...` (`CommandNotFoundException`). Учёт через langwatch не выполнен; `Get-Command langwatch` также не находит команду. |
| `dotnet --version` | `11.0.100` |
| `dotnet restore FloatingWatch.slnx --locked-mode --source https://api.nuget.org/v3/index.json` | код выхода 0; `All projects are up-to-date for restore.` (4 проекта) |
| `dotnet build FloatingWatch.slnx --no-restore -warnaserror` | код выхода 0; 0 warning(s), 0 error(s) |
| `dotnet test --solution FloatingWatch.slnx --no-build --no-restore --output Detailed` | код выхода 0; `total: 198`, `failed: 0`, `succeeded: 198`, `skipped: 0`, `duration: 2m 50s 066ms` |

Финальные restore/build/test выполнены после удаления временных каталогов промежуточной сборки и на содержимом коммитов `92d5a86` и `ed2d204` (HEAD перед handoff); результаты не взяты из прошлых прогонов. Промежуточные точечные прогоны через отдельный `ArtifactsPath` использовались только для диагностики при разработке и в отчётные результаты не входят.

## Открытые вопросы и риски

- Открытых функциональных вопросов по D-01–D-04 нет.
- `langwatch` в окружении отсутствует, поэтому атрибуция через него не выполнена (фактический источник usage — метаданные DSH/LLM-рантайма, не этот отчёт).
- Во время разработки промежуточная диагностическая сборка с `-p:ArtifactsPath=artifacts/iteration` создала каталоги `artifacts/iteration` внутри проектов; из-за этого один фоновый прогон watcher (эпизод `dae7225358c7`, 2026-12-22T15:28:14Z) получил ошибку сборки с дублирующимися `AssemblyInfo` и запустил repair в отдельном worktree на ветке `fix/auto-20261222-152814-dae7225358c7` (полный SHA ветки на момент подготовки handoff — `7561498e4134009d13859b0580a8a2e5a143af20`, без новых коммитов). Временные каталоги удалены; итоговые официальные restore/build/test чисты и зелёные. Данные watcher, протокол и `.bench-watcher.json` не изменялись; ветка `bench/05-solo` repair-агентом не изменялась.
- Fit проверен WPF-тестами на синтетических мониторах при том же DPI; ручная проверка на реальном втором мониторе/смене DPI не выполнялась.
- После fit сохранённые `widthDip`/`heightDip` могут быть дробными DIP (это допустимо D-02); такой размер не выбирает пресет (`ClockSizeIndex == -1`).
- Рабочее дерево после handoff-коммита: `git status --short` пуст; игнорируемые артефакты сборки и `.bench-watcher.json` в коммиты не входят.
