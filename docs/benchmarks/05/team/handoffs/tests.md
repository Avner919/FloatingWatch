# Handoff Tests — SAVE-04 (team)

- **Роль:** Tests (team), владелец только `tests/FloatingWatch.Tests/**` и этого handoff.
- **Базовый SHA:** `7561498e4134009d13859b0580a8a2e5a143af20` (`bench-05-base`).
- **Ветка:** `bench/05-team-tests`.
- **Коммит тестов:** `0e6d146acf5d198f587351852e213eb413531e8b` — `test(05-05): cover SAVE-04 size persistence and recovery` (родитель — базовый SHA).
- **Handoff-коммит:** `1c3e58af0f75c647cd9a00f6f0acb3274f8b8de4` — `docs(05-05): add Tests handoff for SAVE-04`.
- **Дополнение handoff (результат внешней merged-проверки):** `8abe2fe81ad3e63e954fd016607b6ee996c71613` — `docs(05-05): record external merged verification in Tests handoff`.
- **Коммит регрессий team-review (раунд 2):** `fb06b50c916a04604a3a4a3a9785649ffed8469e` — `test(05-05): cover extreme fitted sizes and live Settings sync`.
- **Handoff-дополнение team-review (раунд 2):** следующий коммит этой ветки; его полный SHA — `git rev-parse HEAD` (родитель — `fb06b50c916a04604a3a4a3a9785649ffed8469e`). На момент финальной фиксации HEAD ветки равен этому коммиту и включает handoff-раунд 2.
- **Время UTC:** handoff — 2026-12-22T16:34:44.651Z; дополнение раунда 2 — 2026-12-22T17:09:38.968Z (время фиксации текста; полное время коммита — `git log -1 --format=%cI`).

## Изменённые файлы

Только тесты и этот handoff; продакшн-код, пакеты, `global.json`, протокол и данные замеров не менялись.

- `tests/FloatingWatch.Tests/SettingsStoreTests.cs` — схема из 7 корневых ключей с числовыми `widthDip`/`heightDip`; валидация пары, ремонт и сохранение.
- `tests/FloatingWatch.Tests/SettingsWindowTests.cs` — сценарии SAVE-04 через реальное WPF-окно, Settings, drag, Exit, Unavailable и fake-monitor fit.
- `tests/FloatingWatch.Tests/SettingsProcessTests.cs` — процессные проверки схемы, размеров окна, Exit/relaunch и ремонта реальным `FloatingWatch.exe`.
- `tests/FloatingWatch.Tests/WindowPlacementTests.cs` — дробный сохранённый размер и существующий пропорциональный fit при scale 1.0/1.25/2.0.
- `docs/benchmarks/05/team/handoffs/tests.md` — этот handoff.

## Контракт, по которому написаны тесты

- **D-01 (JSON):** в корне `%APPDATA%\WinWatch\settings.json` ровно два новых числовых поля `widthDip` и `heightDip` в DIP; индекс пресета и физические пиксели не сохраняются; сохранённая полная схема содержит ровно 7 корневых ключей: `theme`, `digitOpacity`, `timeFormat`, `alwaysOnTop`, `placement`, `widthDip`, `heightDip`. `placement` не меняется.
- **D-02 (валидность/ремонт):** валидна только полная пара конечных JSON-чисел в диапазоне 1–4096 DIP включительно (дробные допустимы, границы 1 и 4096 включены). Если хотя бы одно поле отсутствует или неверно (включая `null`, строку, bool, `0`, отрицательное, `4097`, `4096.0001`, `1e400`), `SettingsStore.Load()` возвращает `RepairRequired` с обеими величинами 180 и 76 DIP, сохраняет остальные валидные поля и не переписывает файл; `SaveAsync(loaded.Settings)` существующим стартовым путём пишет полную 7-ключевую схему, после чего reload даёт `Valid`. Валидная дробная пара при ремонте других полей сохраняется.
- **D-03 (fit):** `RequestedClockSize` — текущий размер сеанса в DIP. Сохранённый размер, не помещающийся в рабочую область с запасом под Settings, пропорционально уменьшается существующей логикой fit; уменьшенный размер становится размером сеанса и сохраняется; на большем экране он не растёт; стартовый размер по умолчанию — 180×76 DIP.
- **D-04 (пресеты/снимок):** пресеты 180×76, 270×114, 360×152 без изменений; размер входит в тот же снимок/merge/очередь записи (`Changes.Size`), что тема, непрозрачность, формат, Topmost и позиция; сохраняется при закрытии Settings, перемещении/drag и Exit; новый элемент сброса размера не добавляется.
- **CLR-контракт (подтверждён Logic в переписке, в моей ветке не проверялся):** `WatchSettings` получает trailing-параметры `double WidthDip = 180`, `double HeightDip = 76`; старые вызовы с 5 аргументами компилируются и означают 180×76; `WatchSettings.Default` — 180×76. Мои тесты новые CLR-члены по именам не используют: проверки идут через JSON-границу и существующие наблюдаемые члены.
- **WPF-наблюдаемый контракт (подтверждён WPF в переписке):** `RequestedClockSize` = размер сеанса в DIP; `ClockSizeIndex` = 0/1/2 только при точном совпадении с пресетом, иначе `-1` (включая non-preset и пропорционально уменьшенный размер); `SettingsWindow.SizeControl.SelectedIndex` = тот же индекс или `-1`; инициализация Settings не вызывает `SetClockSize` и не сбрасывает размер. При `Unavailable` fallback 180×76 не помечается как локальное изменение размера, reload-merge берёт диск; локальный выбор размера при `Unavailable` помечает Size и побеждает в merge после reload. Tests ожидают именно это.
- Тесты не меняют `[assembly: DoNotParallelize]` и не требуют новых пакетов.

## Что добавлено и обновлено

### SettingsStoreTests

- `ValidJson` и `AssertSchema` обновлены на 7 корневых ключей; `widthDip`/`heightDip` обязаны быть JSON-числами; старые фикстуры без размера теперь осознанно дают ремонт.
- `ValidSizePairIsKeptAsFractionalRootDipNumbers` (data rows: 1×1, 4096×4096, 203.5×87.25, 1.25×4095.75) — валидная дробная пара читается, пишется в корень без квантования к пресету, round-trip `Valid`.
- `MissingOrInvalidSizeFieldResetsBothSizesAndKeepsValidSiblings` (11 data rows: отсутствует только width/только height/оба; `0`; `-1`; `4097`; `4096.0001`; `null`; строка `"270"`; bool; `1e400`) — `RepairRequired`, оба размера 180×76, валидные соседи сохранены, `Load` файл не трогает, `SaveAsync` пишет полную валидную схему.
- `ValidSizePairSurvivesRepairOfOtherInvalidFields` — невалидные theme/opacity не сбрасывают валидную дробную пару 203.5×87.25.
- `LegacySizeFieldsPresetIndexPhysicalPixelsAndUnknownPropertiesAreExcludedFromSavedSchema` (переименован из `UnknownPropertiesAndSizeAreExcludedFromSavedSchema`) — старые `width`/`height`/`sizeIndex`, а также `presetIndex`/`pixelWidth`/`pixelHeight`/`extra`/`bounds` отбрасываются, сохраняется ровно 7 ключей.

### SettingsWindowTests

Обновлены существующие тесты, кодировавшие старое поведение:

- `SettingsPreferencesRoundTripAfterDialogClose` (оба пути закрытия) — выбранный в Settings пресет 270×114 сохраняется в том же снимке, что Dark/35/12-hour/false/позиция, и после повторного запуска `ClockSizeIndex == 1`, `RequestedClockSize == (270,114)`, `SizeControl.SelectedIndex == 1`.
- `ReleasedDragPersistsClampedPlacementAndPresetSize` — пресет 1 выбирается через диалог, затем native drag/release; сохраняются и позиция, и размер 270×114; после рестарта обе размерности и позиция восстановлены (index 1).
- `AppliesMonitorRemovalWhileSettingsOpen` — снимок после удаления монитора включает выбранный размер 270×114 вместе с остальными полями и позицией.
- `StartupRepairsSettingsBeforeExit`, `UnavailableAtStartupPreservesDiskPreferencesWhenUserChangesOpacity` — через существующий стартовый путь ремонта/слияния проверяются стандартные 180×76 и запись пары в JSON.
- `AssertSettingsContent` — по-прежнему 3 пресета и ровно одна видимая кнопка Close (нет нового элемента сброса размера).

Новые тесты:

- `RestoresNonPresetFractionalSizeWithoutFalsePresetOrReset` — seed 203.5×87.25: после запуска `RequestedClockSize` ровно (203.5,87.25), нативные границы = DIP×DPI, `SizeControl.SelectedIndex == -1` и `SelectedItem == null`, открытие Settings не сбрасывает размер; открытие/закрытие без изменений и чистый Exit не переписывают байты файла; затем выбор пресета 1 сразу даёт 270×114, закрытие пишет пару 270/114, рестарт даёт index 1/размер 270×114.
- `SavedSizeShrinksOnSmallWorkAreaAndDoesNotRegrowOnLargerMonitor` — сохранённые 360×152; подменённый `MonitorProvider` с `primary with { WorkArea = new Rect(primary.WorkArea.Left, primary.WorkArea.Top, 320, 240) }` (тот же реальный HWND/DPI 96) вызывает пропорциональное уменьшение; `RequestedClockSize` совпадает с сохранёнными DIP (±0.01) и нативными границами (±1 px), `ClockSizeIndex < 0`; возврат на большой primary и `QueueDisplayUpdate()` не увеличивают размер; рестарт на большом экране восстанавливает уменьшенный размер и `SizeControl.SelectedIndex == -1`; байты файла после рестарта не изменились.
- `UnavailableStartupKeepsDiskSizeAndReloadMergeAdoptsIt` — файл залочен (`FileShare.None`), на диске валидные Dark/60/12-hour/false/270×114; старт без записи (`Saves == 0`) с сессионными 180×76; после разблокировки и изменения Opacity в Settings reload-merge принимает диск 270×114 и остальные поля, `RequestedClockSize`/границы становятся 270×114, ровно одна запись, ошибки сняты.
- `SizeSelectedWhileUnavailableWinsReloadMerge` — при залоченном файле (диск Dark/60/12-hour/false/225×95) выбран пресет 2 (360×152): `HasSaveError == true`, 0 записей, байты диска не изменены; после разблокировки и открытия/закрытия Settings reload-merge сохраняет локальный размер 360×152, берёт disk theme/opacity/format/topmost/placement, делает одну запись, снимает ошибку; окно/сессия 360×152.
- `InvalidOrMissingSavedSizeStartsAtDefaultAndRepairsFile` (9 data rows: отсутствует width/height/оба, `0`, `4097`, `null`, `"270"`, `false`, `1e400`) — старт 180×76 DIP, index 0, валидные Dark/60/12-hour/false сохранены, файл отремонтирован в `Valid` с числовой парой 180/76, только settings-файл во временном каталоге.
- `ExitWaitsForPendingSizeWriteAndRestartRestoresIt` — закрытие Settings с пресетом 2 попадает в отложенную (`RecordingStore.DelayNext`) запись; Exit не закрывает окно, пока запись не завершена; после освобождения — ровно 2 вызова `SaveAsync` всего, файл 360×152, окно закрыто; рестарт восстанавливает 360×152/index 2.

### SettingsProcessTests

- `ExpectedRootKeys` — точный отсортированный набор из 7 ключей; `SettingsValue`/`TryReadSettings` читают и валидируют числовые `widthDip`/`heightDip`.
- `RunScenario` дополнительно проверяет записанные 180/76 и фактические нативные границы окна (180×76 DIP при реальном DPI).
- Новый `BuiltClockRestoresBothDipDimensionsAfterExitAndRelaunch` — 4 запуска реального `FloatingWatch.exe` в изолированном временном `APPDATA`:
  1. чистый запуск: в файле 180×76, окно 180×76 DIP (визуальный HWND и input host совпадают);
  2. правка файла на дробные 237.25×101.75 → Exit + relaunch восстанавливает обе размерности (округление до пикселей по DPI), файл не переписан;
  3. чистый Exit + ещё один запуск: размер 237.25×101.75 сохранён, байты файла не изменились;
  4. правка `theme=Dark`, `widthDip=0` (height остаётся валидным) → запуск стартует 180×76, файл отремонтирован до 180/76 с сохранением Dark.
  При падении `StartedClock.Dispose()` убивает только запущенный тестом процесс; чистится только созданный временный каталог.

### WindowPlacementTests

- `RestoresFractionalSavedSizeWithExistingProportionalFit` (scale 1.0, 1.25, 2.0) — `RestorePlacement` для сохранённых 333.5×140.75 на рабочей области 400×260 равен `WindowInputHost.FitClockSize`, уменьшается, сохраняет пропорцию и целиком помещается. Эти 3 строки проходят и на базовом коде (чистая геометрия, без сохранения).

## Покрытие обязательных наблюдаемых сценариев

| Сценарий из протокола | Тесты |
|---|---|
| Exit + повторный запуск при том же DPI восстанавливает ширину и высоту | `BuiltClockRestoresBothDipDimensionsAfterExitAndRelaunch` (реальный exe), `RestoresNonPresetFractionalSizeWithoutFalsePresetOrReset`, `SettingsPreferencesRoundTripAfterDialogClose`, `ExitWaitsForPendingSizeWriteAndRestartRestoresIt` |
| Отсутствие/невалидность любого поля → 180×76 и ремонт существующим стартовым путём | `MissingOrInvalidSizeFieldResetsBothSizesAndKeepsValidSiblings`, `ValidSizePairSurvivesRepairOfOtherInvalidFields`, `InvalidOrMissingSavedSizeStartsAtDefaultAndRepairsFile`, 4-й запуск процессного теста |
| Уменьшение под маленькую рабочую область сохраняется и не растёт на большем экране | `SavedSizeShrinksOnSmallWorkAreaAndDoesNotRegrowOnLargerMonitor`, `RestoresFractionalSavedSizeWithExistingProportionalFit` |
| Сохранение размера при закрытии Settings, перемещении и Exit | `SettingsPreferencesRoundTripAfterDialogClose`, `ReleasedDragPersistsClampedPlacementAndPresetSize`, `ExitWaitsForPendingSizeWriteAndRestartRestoresIt`, `AppliesMonitorRemovalWhileSettingsOpen` |
| Чистый Exit при неизменённых настройках файл не переписывает | `RestoresNonPresetFractionalSizeWithoutFalsePresetOrReset` (байты до/после), `BuiltClockRestoresBothDipDimensionsAfterExitAndRelaunch`, существующий `CleanExitDoesNotRewriteSettings` |
| Unavailable не пишет размер по умолчанию поверх недоступного файла и корректно сливается после reload | `UnavailableStartupKeepsDiskSizeAndReloadMergeAdoptsIt`, `SizeSelectedWhileUnavailableWinsReloadMerge`, `UnavailableAtStartupPreservesDiskPreferencesWhenUserChangesOpacity` |
| Пресеты работают; не-пресетовый размер отображается без ложного выбора | `SizeChangesClockAndInputHostWhileSettingsIsOpen` (существующий), `SettingsPreferencesRoundTripAfterDialogClose`, `RestoresNonPresetFractionalSizeWithoutFalsePresetOrReset`, `SizeSelectedWhileUnavailableWinsReloadMerge`, `AssertSettingsContent` |

## Выполненные команды и фактические результаты

Все команды — в моём worktree `C:\Users\User\AppData\Local\Temp\fw05-benchmark\runs\team\work\tests`, закреплённый SDK `C:\Users\User\.dotnet-sdk-11.0.100\dotnet.exe`. Моя ветка содержит только тестовые изменения поверх базового продакшн-кода (Logic/WPF ещё не интегрированы в неё). Поэтому зелёными могут быть только сборка и тесты, не зависящие от SAVE-04 в продакшн-коде; ниже это отражено честно.

### langwatch

- `Get-Command langwatch` — команда не найдена.
- `langwatch ingest context` — попытка выполнена из корня моего worktree; результат: `CommandNotFoundException`: `The term 'langwatch' is not recognized as the name of a cmdlet, function, script file, or operable program.` Команда в окружении отсутствует; учёт контекста не выполнен. Это не доказательство учёта токенов; фактический источник — метаданные DSH/LLM-рантайма.

### Полный прогон на ветке тестов (base Core/WPF, без интеграции)

| Команда | Код | Фактический результат |
|---|---|---|
| `dotnet --version` | 0 | `11.0.100` |
| `dotnet restore FloatingWatch.slnx --locked-mode --source https://api.nuget.org/v3/index.json` | 0 | восстановлены 4 проекта |
| `dotnet build FloatingWatch.slnx --no-restore -warnaserror` | 0 | Build succeeded, 0 Warning(s), 0 Error(s) |
| `dotnet test --solution FloatingWatch.slnx --no-build --no-restore --output Detailed` | 2 | **total: 191, failed: 43, succeeded: 148, skipped: 0, duration: 3m 20s 728ms** |

**Почему 43 failed:** на ветке Tests продакшн-код — база `bench-05-base`: в `WatchSettings`/`SettingsStore` нет `widthDip`/`heightDip`, WPF не восстанавливает/не сохраняет размер и показывает index 0 вместо non-preset `-1`. Все 43 падения — это новые/обновлённые SAVE-04 тесты (SettingsStoreTests, SettingsWindowTests, SettingsProcessTests); ни одного падения вне тематики SAVE-04 нет. Это ожидаемое красное состояние до интеграции Logic (`a3c5f1138fd6476167dd70a95ad9e56f441d6c48`) и WPF (`9571459664ba82f54411acd9dc1209e6b1a6013f`), которые в мою ветку не вливались. **Зелёным прогон не объявляется.**

### Частичные прогоны (для деталей)

| Фильтр | total | failed | succeeded | skipped | duration | Комментарий |
|---|---|---|---|---|---|---|
| `FullyQualifiedName~SettingsStoreTests` | 42 | 21 | 21 | 0 | 1s 656ms | все падения — отсутствие новых полей/схемы в базовом `SettingsStore` |
| `FullyQualifiedName~SettingsWindowTests` | 50 | 20 | 30 | 0 | 17s 427ms | все падения — отсутствие восстановления/записи размера и non-preset index в базовом WPF |
| `FullyQualifiedName~WindowPlacementTests` | 31 | 0 | 31 | 0 | 1s 670ms | включает 3 новые строки дробного fit; чистая геометрия проходит на базе |

Полный вывод полного прогона сохранён вне репозитория: `%TEMP%\fw05-team-tests-logs\final-tests-branch.txt`.

### Внешняя проверка объединённого кандидата (сообщение WPF, не мой собственный прогон)

Роль WPF сообщила, что в своём worktree на временной ветке (удалена после проверки) объединила свой финальный коммит `d2f6573c26fe1266b750f7e537813590b33fa33e`, tip ветки Logic `62709e9f675b9dd2d466058e6177ee6948cfcfe8` (включает Core-коммит `a3c5f1138fd6476167dd70a95ad9e56f441d6c48`) и мой коммит тестов `0e6d146acf5d198f587351852e213eb413531e8b`, и получила на закреплённом SDK 11.0.100:

- `dotnet restore FloatingWatch.slnx --locked-mode --source https://api.nuget.org/v3/index.json` — exit 0 (все проекты up-to-date).
- `dotnet build FloatingWatch.slnx --no-restore -warnaserror` — exit 0, 0 warnings, 0 errors.
- `dotnet test --solution FloatingWatch.slnx --no-build --no-restore --output Detailed` — exit 0: **total: 242, failed: 0, succeeded: 242, skipped: 0, duration: 3m 00s 341ms**.

Мой handoff-коммит `1c3e58af0f75c647cd9a00f6f0acb3274f8b8de4` добавляет только этот документ (родитель — коммит тестов `0e6d146...`), поэтому результаты тестов относятся и к нему. Это чужая (WPF) проверка merged-кандидата, а не мой прогон; я её не воспроизводил и не выдаю за собственную. Оркестратору всё равно нужно повторить одинаковые проверки на чистой копии итогового кандидата.

## Координация ролей

- По каналу роли Logic сообщила: контракт `WatchSettings` с trailing `WidthDip = 180`/`HeightDip = 76` реализован в `a3c5f1138fd6476167dd70a95ad9e56f441d6c48`; она добавила свой отдельный файл `tests/FloatingWatch.Tests/LogicSettingsSizeContractTests.cs` (51 случай) — я его не создавал и не редактировал, в моей ветке его нет; при интеграции он появится без конфликта с моими файлами.
- По каналу роли WPF сообщила: контракт `RequestedClockSize`/`ClockSizeIndex`/`SizeControl.SelectedIndex` и merge semantics подтверждены; её более ранний коммит `9571459664ba82f54411acd9dc1209e6b1a6013f`, финальный проверенный — `d2f6573c26fe1266b750f7e537813590b33fa33e` (в нём `SetClockSize` больше не вызывает `CaptureCurrentPlacement` при статусе `Unavailable`, поэтому merge берёт позицию с диска, а размер — локальный; это совпадает с ожиданием теста `SizeSelectedWhileUnavailableWinsReloadMerge`).
- Ни чужие worktree, ни чужие handoff я не читал; SHA других ролей приведены только из сообщений и не проверялись в моём дереве.

> Примечание (раунд 2): пункты 1–2 и 5 ниже относятся к первому раунду (до интеграции и до WPF-фикса `911eb70`); актуальные фактические результаты и уточнение по DPI — в разделе «Team-review раунд 2» в конце. Фактический DPI в текущем окружении измерен как **125%** (`VisualTreeHelper.GetDpi` и `WindowPlacement.GetMonitors` дают Scale 1.25; AppliedDPI 120), а не 96.

## Известные пробелы и риски

1. **Главный пробел (закрыт только внешне):** на моей ветке SAVE-04 в продакшн-коде отсутствует, поэтому полный зелёный прогон здесь невозможен и не заявляется (191 total / 43 failed / 148 succeeded / 0 skipped). По сообщению WPF, её throwaway merge Logic + WPF + мои тесты дал 242 total / 0 failed / 242 succeeded / 0 skipped — но это не мой прогон. Нужно интегрировать Logic + WPF + Tests, повторить locked restore / build `-warnaserror` / полный test на чистой копии итогового кандидата и подтвердить эти числа и отсутствие пропусков.
2. **DPI:** сквозные процессные и WPF-сценарии выполнены при фактическом системном DPI 96 (100%). Восстановление дробного размера при реальных 125%/150%/200% DPI и на разных мониторах не проверялось процессно; высокий масштаб покрыт только чистой геометрией `WindowPlacementTests` (scale 1.25, 2.0) и fake-monitor сценарием при 96 DPI.
3. **Уменьшение под маленькую область:** выполнено подменой `MonitorProvider` (та же реальная рабочая область заменена на 320×240, тот же HWND/DPI), а не физическим маленьким экраном/сменой разрешения ОС. Реальное отключение монитора с сохранением размера покрыто существующими тестами `AppliesMonitorRemovalWhileSettingsOpen`/`MissingStartupMonitorIsReplacedImmediately` с проверкой нового снимка размера.
4. **`Unavailable`:** проверяется через монопольную блокировку файла `FileShare.None` и `RecordingStore`, а не через реальную ошибку доступа/ACL. 1-я и 2-я записи при блокировке не происходят; ожидаемое число `SaveAsync` после разблокировки (1) соответствует текущему `SettingsSaveCoordinator`; если WPF добавит лишнюю запись при merge, тесты это обнаружат.
5. **Процессный сценарий:** новый тест использует 4 запуска настоящего exe при 100% DPI в изолированном `APPDATA`; пресеты через процесс и `Unavailable` на уровне процесса не гоняются (они покрыты STA/юнит-тестами). Cleanup — только созданные временные каталоги/процессы.
6. **Контрактные имена:** JSON-поля фиксированы протоколом (`widthDip`, `heightDip`); тесты не ссылаются на новые CLR-члены, но опираются на подтверждённые WPF `ClockSizeIndex == -1` и `SizeControl.SelectedIndex == -1` для non-preset и на `RequestedClockSize` как DIP-размер сеанса. Если интеграция изменит эти наблюдаемые точки, потребуется согласование.
7. **Ручной smoke:** интерактивный ручной прогон мышью/меню не выполнялся; все сценарии — автоматические STA/процессные тесты. Это не заменяет приёмочную проверку оркестратора в чистой копии кандидата.

## Открытые вопросы к владельцам/оркестратору

- После интеграции прогнать полный набор и пришлите фактические total/failed/succeeded/skipped; если какие-то из новых WPF-тестов упадут из-за отличия реализации от согласованного контракта, вернуть замечание в Tests/WPF.
- Logic: сохранить в интеграционном дереве `LogicSettingsSizeContractTests.cs` и не менять ожидания 7-ключевой схемы в моих файлах. Мои `ValidJson`/`AssertSchema` уже требуют ровно 7 корневых ключей.
- Оркестратору: мои тесты не меняют продакшн; при слиянии с ветками Logic/WPF ожидается только добавление `tests/.../LogicSettingsSizeContractTests.cs` Logic; конфликтов в моих четырёх файлах быть не должно.

## Team-review раунд 2: две регрессии (оба blocking finding принадлежат Tests)

**Коммит регрессий:** `fb06b50c916a04604a3a4a3a9785649ffed8469e` — `test(05-05): cover extreme fitted sizes and live Settings sync`. Изменены только `tests/FloatingWatch.Tests/SettingsWindowTests.cs` (+267 строк) и `tests/FloatingWatch.Tests/WindowPlacementTests.cs` (+22 строки); продакшн-код не менялся, worktree чист.

### Finding 1 — экстремальные валидные пары (1×4096 и 4096×1)

- `SettingsWindowTests.ExtremeValidSavedSizeIsClampedByFitAndSurvivesRelaunch` (2 data rows): в валидный профиль через JSON-границу пишутся `widthDip=1, heightDip=4096` и `widthDip=4096, heightDip=1`; запуск идёт на подменённой рабочей области `primary.WorkArea` → `320×240` (тот же монитор/HWND, фактический DPI 125%).
- Ожидания persisted DIP: при 100% — `(1, 104)` и `(320, 1)`; при 125% — `(1, 80)` и `(256, 1)`. Проверяется, что `RequestedClockSize` равен fitted session size и строго меньше seed; оба persisted `widthDip`/`heightDip` конечны, в `[1,4096]`, не ниже 1; сохранённая пара равна `RequestedClockSize`; reload возвращает `Valid`, не `RepairRequired`; повторный запуск на той же ограниченной области и на большом primary не увеличивает размер и не переписывает пару на невалидную/исходную; `ClockSizeIndex == -1`.
- Физические границы: проверяются `>= 1 px`, нахождение в work area, совпадение host/visual; расхождение с `DIP×scale` допускается до 2 px, потому что WPF держит минимум 1 DIP по стороне (при 125% это 2 px). Именно это расхождение `actual != desired` ранее блокировало `RememberPlacement`.
- `WindowPlacementTests.ExtremeSavedSizeIsFittedToAtLeastOnePhysicalPixel` (4 data rows: обе пары при scale 1.0 и 1.25) — чистая проверка существующей геометрии: `FitClockSize`/`RestorePlacement` для работы `320×240` дают физические `(1,104)`/`(320,1)` при 100% и `(1,100)`/`(320,1)` при 125%, обе стороны ≥ 1 px и внутри work area. Эти 4 строки проходят и на базовом, и на интегрированном коде.

### Finding 2 — синхронизация открытых Settings после live fit

- `SettingsWindowTests.SelectingPresetInSmallWorkAreaUpdatesOpenSettingsToFittedSizeAndPersistsIt`: старт с `180×76` на ограниченной области `320×240`; открываются Settings с `SizeControl.SelectedIndex == 0`; выбирается пресет 2 (`360×152`) — сразу применяется сам пресет (`RequestedClockSize == 360×152`, `ClockSizeIndex == 2`, запись ещё не начата), затем ставится в очередь display update (тот же путь, что уведомление о рабочей области/дисплее), пока диалог остаётся модальным.
- После fit (таймер часов переводит время на 12:00, поэтому poll видит состояние в `beforeClose`): `RequestedClockSize` равен fitted session size (100%: `246×103.866…`; 125%: `189.473684…×80`), `ClockSizeIndex == -1`, `SizeControl.SelectedIndex == -1`, `SelectedItem == null`, размер не сброшен; нативные границы равны fitted-пикселям и лежат в work area; host совпадает с visual.
- Закрытие Settings сохраняет fitted-пару (не `360×152`) ровно одной записью `SaveAsync`; reload `Valid`; повторное открытие Settings на маленькой области показывает `-1` и не сбрасывает размер; чистый Exit не переписывает файл; запуск на большом primary восстанавливает fitted-пару и не вырастает до пресета.
- Дополнительно `Assert.IsTrue(Math.Abs(...))`-проверки физических границ учитывают минимум WPF; CLR-члены `WidthDip`/`HeightDip` тестами по-прежнему не используются (только JSON + существующие наблюдаемые члены).

### Фактические результаты раунда 2 (SDK 11.0.100, закреплённый `dotnet.exe`)

1. **Моя ветка Tests поверх базового продакшн-кода** (без интеграции, только тесты):
   - `dotnet --version` → `11.0.100`;
   - `dotnet restore FloatingWatch.slnx --locked-mode --source https://api.nuget.org/v3/index.json` → exit 0;
   - `dotnet build FloatingWatch.slnx --no-restore -warnaserror` → exit 0, 0 warnings, 0 errors;
   - `dotnet test --solution FloatingWatch.slnx --no-build --no-restore --output Detailed` → exit 2: **total 198, failed 46, succeeded 152, skipped 0, duration 4m 07s 443ms**. Это ожидаемо красное состояние: 43 прежних SAVE-04 падения + 3 новых падения (2 строки Finding 1 и Finding 2) из-за отсутствия `widthDip`/`heightDip` и WPF-логики в базовом продакшн-коде; 4 новых геометрических строки `WindowPlacementTests` проходят; посторонних падений нет.
2. **Чистый temp-снимок интегрированного кандидата `a0e9e1a9fc05d36209f8c7b3b62fc87c4f7cadbf` + мои обновлённые тесты (до WPF-фикса):**
   - restore → exit 0; build `-warnaserror` → exit 0, 0 warnings, 0 errors;
   - `dotnet test ... Detailed` → exit 2: **total 249, failed 2, succeeded 247, skipped 0, duration 3m 16s 589ms**;
   - упали ровно два data row `ExtremeValidSavedSizeIsClampedByFitAndSurvivesRelaunch`; `SelectingPresetInSmallWorkAreaUpdatesOpenSettingsToFittedSizeAndPersistsIt` и 4 геометрических строки прошли.
   - **Наблюдение на a0e9e1a9 при фактическом DPI 125%:** seed `(1,4096)` → `RequestedClockSize` оставался `(1,4096)`, нативные границы `2×100` при desired `1×100`, файл не уменьшался; seed `(4096,1)` → `RequestedClockSize` оставался `(4096,1)`, границы `320×2` при desired `320×1`. Причина: `MainWindow.UpdateDisplay` делал early return `actual != desired` до `RememberPlacement`, потому что WPF держит минимум 1 DIP по стороне (2 px при 125%). Это реальный продуктовый пробел, обнаруженный регрессией; Tests-файлы не менялись.
3. **Тот же temp-снимок + WPF-фикс `911eb700e839e67ef7d8cf16e22bfd90a0e33654`** (ветка `bench/05-team-wpf` HEAD `5dd96b18d46fb04e0fa8bf039898b70d6f87b5ed`; в снимке заменён только `src/FloatingWatch/MainWindow.xaml.cs`, sha256 `B91CBD47DB63D42E749F6BD9F9561FCD8A55CCD93DB1E4C021BC396F2AE1109E`, файл из `911eb70`):
   - restore → exit 0; build `-warnaserror` → exit 0, 0 warnings, 0 errors;
   - 7/7 новых регрессионных тестов PASS (включая оба data row Finding 1 и Finding 2);
   - полный `dotnet test --solution FloatingWatch.slnx --no-build --no-restore --output Detailed` → exit 0: **total 249, failed 0, succeeded 249, skipped 0, duration 3m 11s 866ms**.
   - WPF-фикс добавляет `IsMinimumWindowSizeClamp`: при `actual != desired`, actual целиком в work area, origin в пределах 1 px и сторона, зажатая WPF-минимумом, лежит в `[desired, ceil(scale)]`, `RememberPlacement` выполняется по actual bounds; при 125% это даёт ожидаемые persisted `(1,80)`/`(256,1)` и стабильный relaunch.

**Оговорка:** пункты 2–3 — мои проверки в чистом temp-снимке, собранном через `git archive` (вне worktree/ветки интеграции); на момент фиксации handoff WPF-фикс `911eb70` ещё не влит оркестратором в `bench/05-team`. Оркестратору нужно интегрировать этот фикс (ветка WPF HEAD `5dd96b18…`) и повторить одинаковые проверки на чистой копии итогового кандидата. Логи и полный вывод — вне репозитория: `%TEMP%\fw05-team-tests-logs\r2-final-tests-branch.txt`, `r2-integrated-a0e9e1a9-full.txt`, `r2-verify-wpf-fixed-full.txt`, `r2-regressions-wpf-fixed.txt`.

### Обновлённые пробелы/риски раунда 2

- DPI: фактическое окружение сейчас 125% (`AppliedDPI=120`); ожидания тестов учитывают 100% и 125%, а расхождения физических пикселей — до 2 px (минимум WPF 1 DIP). Другие масштабы покрыты только чистой геометрией (`WindowPlacementTests`: 1.0, 1.25, 2.0), не сквозным WPF-запуском.
- Finding 1 закрыт тестами и WPF-фиксом `911eb70` только в моём temp-снимке; до интеграции фикса в общий кандидат полный зелёный прогон кандидата не подтверждён оркестратором.
- Finding 2 проверяет live fit через `QueueDisplayUpdate` при открытом модальном Settings (эквивалент уведомления о рабочей области/дисплее), а не через физическое изменение разрешения ОС. Ограниченная область — та же подмена `MonitorProvider` (320×240), без физического маленького монитора.
- Прочие пробелы первого раунда (Unavailable через `FileShare.None`, процессные сценарии при текущем DPI, ручной smoke) остаются в силе; актуальные числа — в этом разделе.
