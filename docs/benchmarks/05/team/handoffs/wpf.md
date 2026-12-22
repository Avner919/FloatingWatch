# Handoff роли WPF — SAVE-04

- **Роль:** WPF (командный замер FloatingWatch, этап 05).
- **Worktree:** `C:\Users\User\AppData\Local\Temp\fw05-benchmark\runs\team\work\wpf`
- **Ветка:** `bench/05-team-wpf`
- **Базовый SHA:** `7561498e4134009d13859b0580a8a2e5a143af20` (`bench-05-base`)
- **Коммит реализации:** `d2f6573c26fe1266b750f7e537813590b33fa33e` (`feat(save-04): restore and persist clock size in WPF`); первый handoff — `ebd1cfa01c21e41beb1cbd2ef7d564e8cb56ea7e`.
- **Коммит исправления Finding 1:** `911eb700e839e67ef7d8cf16e22bfd90a0e33654` (`fix(save-04): persist fit for sizes clamped by the WPF minimum window`), подробности — в «Дополнении» в конце.
- **Коммит handoff:** HEAD ветки `bench/05-team-wpf` (родитель — `911eb70`); полный SHA выдаётся оркестратору в финальном ответе и доступен через `git rev-parse HEAD`.
- **Время UTC составления:** `2026-12-22T16:36:57.715Z`

## Изменённые файлы

| Файл | Изменение |
|---|---|
| `src/FloatingWatch/MainWindow.xaml.cs` | Загрузка пары `WidthDip`/`HeightDip` в размер сеанса; `Changes.Size`; обновление `_committed`, `_unsaved`, `_dialogChanges`; `RememberPlacement`/fit сохраняет уменьшенный размер в снимок; `Merge`, `CommitPreferences`, `MergeReloadedSettings`, `SetClockSize`; индекс пресета `-1` для не-пресета. |
| `src/FloatingWatch/SettingsWindow.xaml.cs` | `SizeControl.SelectedIndex` берётся из `ClockSizeIndex` (включая `-1`, без ложного пресета и без вызова `SetClockSize` при инициализации); `SyncSizeSelection` для синхронизации выбора без побочного применения размера. |
| `docs/benchmarks/05/team/handoffs/wpf.md` | Этот handoff. |

Других файлов в ветке `bench/05-team-wpf` нет: `git diff --stat bench-05-base..d2f6573` — только два файла WPF (99 вставок, 17 удалений). Core, watcher, тесты, пакеты, `global.json`, протокол и данные замеров не редактировались. Временная локальная ветка для проверки (`wpf-verify-tmp`) создавалась только в моём worktree и удалена; в `bench/05-team-wpf` она не попала.

## Потребляемый контракт Logic

Подтверждён Logic (ветка `bench/05-team-logic`, Core-коммит `a3c5f1138fd6476167dd70a95ad9e56f441d6c48`, tip `62709e9f675b9dd2d466058e6177ee6948cfcfe8`):

- `WatchSettings` — record с `double WidthDip`, `double HeightDip` (read/init), trailing optional параметры конструктора со значениями по умолчанию `180`/`76`, константы `DefaultWidthDip`, `DefaultHeightDip`, `MinimumDip=1d`, `MaximumDip=4096d`; равенство record включает размер.
- `SettingsStore` строго читает корневые `widthDip`/`heightDip` (числа, конечные, 1–4096 включительно, дробные сохраняются); отсутствие/невалидность любого поля → `RepairRequired`, оба размера `180×76`, остальные валидные поля сохраняются; запись — полная схема; `SaveAsync` отклоняет невалидную пару.
- WPF использует `with`-выражения и свойства `WidthDip`/`HeightDip`, не пересобирает запись пятиаргументным конструктором (чтобы не сбросить размер молча). Core не изменялся.

## Принятые решения по отображению и сохранению размера

1. **Загрузка.** После `store.Load()` размер сеанса `_sessionSize` инициализируется `new Size(loaded.WidthDip, loaded.HeightDip)` (Logic уже вернул `180×76` при невалидной/отсутствующей паре; missing/repair также стартуют с `180×76`). `ClockSizeIndex` вычисляется как точное совпадение с пресетом (`180×76` → 0, `270×114` → 1, `360×152` → 2), иначе `-1`. Валидный не-пресетовый размер (в т.ч. дробный) восстанавливается без округления к пресету: сохраняются `double` из файла, физические пиксели лишь округляются существующим `FitClockSize`/`RestorePlacement`.
2. **Пресеты.** `ClockSizes` и `SetClockSize` не менялись по значениям; выбор пресета по-прежнему применяется сразу. `SetClockSize` теперь обновляет `_committed` парой `(WidthDip, HeightDip)`, ставит `Changes.Size` в `_unsaved` и (при открытом Settings) в `_dialogChanges`. `ClockSizeIndex` становится `-1`, если после fit/восстановления размер перестал точно совпадать с пресетом.
3. **Fit в `RememberPlacement`.** Используется существующая пропорциональная логика (сравнение физических bounds с `round(DIP × scale)`); при уменьшении обновляются `_sessionSize`, `_committed.WidthDip/HeightDip`, `ClockSizeIndex` и `Changes.Size`. `RememberPlacement` возвращает `changed = placementChanged || sizeChanged`, поэтому первое же применение уменьшенного размера при `Valid`-загрузке запускает сохранение (даже если позиция не менялась). Результат уменьшения ограничивается `[1, 4096]` DIP, чтобы пара оставалась валидной для `SettingsStore.SaveAsync` при экстремально малой рабочей области. На большем экране роста нет: всегда используется сохранённая пара, fit может только уменьшить.
4. **Общий снимок/merge/очередь.** Размер входит в тот же `WatchSettings`-снимок, `SettingsSaveCoordinator`, `_unsaved`/`_dialogChanges` и `Merge`, что тема, непрозрачность, формат, Topmost и позиция. `Merge` выбирает пару размеров целиком: локальную при `Changes.Size`, иначе пару из перечитанного файла (никогда не смешивает ширину и высоту из разных источников). `CommitPreferences` строит live-снимок через `_committed with { Theme, DigitOpacity, TimeFormat, AlwaysOnTop }`, сохраняя текущие `Placement`, `WidthDip`, `HeightDip`.
5. **Триггеры сохранения.** Закрытие Settings → `CommitPreferences` → `RequestSave` (снимок включает размер; при отсутствии реальных отличий координатор не пишет файл). Перемещение → `CommitClockPlacement` → `CaptureCurrentPlacement` → `RequestSave`. Exit → `OnClosing` при `_unsaved != None` → `RequestSave` + `FlushForExitAsync`; для прямого `SetClockSize` вне диалога это тоже работает за счёт `Changes.Size`. Чистый Exit без изменений флагов не выставляет и файл не переписывает (снимок равен baseline, запись не выполняется).
6. **Unavailable.** Если файл недоступен, `Load` возвращает fallback `180×76`; этот fallback не помечается как `Changes.Size` (и уменьшение fallback-размера при fit тоже), чтобы не записать размер по умолчанию поверх недоступного файла. При последующем успешном reload (существующий путь `SettingsSaveCoordinator.DrainAsync` → `MergeReloadedSettings`) без локального изменения размера берётся пара с диска; `SetSessionSize` синхронизирует `_sessionSize`/`ClockSizeIndex` с результатом merge, затем `QueueDisplayUpdate` применяет размер (и при необходимости fit помечает уже реальный размер). Если пользователь выбрал пресет, пока файл недоступен, `Changes.Size` выставлен явно и локальная пара побеждает в merge; при этом `SetClockSize` в состоянии `Unavailable` не вызывает `CaptureCurrentPlacement`, чтобы механический сдвиг якоря от изменения размера не перекрывал сохранённую в файле позицию (после reload позиция, тема, непрозрачность, формат, Topmost берутся с диска, размер — локальный). Запись по-прежнему невозможна: `SettingsStore.SaveAsync` бросает `IOException` после Unavailable до успешного `Load`, ошибка показывается существующим `SaveFailureNotice`.
7. **SizeControl.** `SizeControl.SelectedIndex = clock?.ClockSizeIndex ?? 0` выполняется до подписки на `SelectionChanged`, поэтому инициализация не вызывает `SetClockSize` и не сбрасывает размер. Для не-пресетового/уменьшенного размера `SelectedIndex == -1` (`SelectedItem == null`) — неверный пресет не показывается. `SyncSizeSelection` (с флагом `_syncingSizeSelection`) обновляет выбор при изменении размера во время открытого диалога, не запуская применение размера. Новый элемент управления не добавлялся, подписи/значения пресетов прежние.
8. **Ограничение области.** Изменения только в `src/FloatingWatch/**`: `WindowPlacement.RestorePlacement` и `WindowInputHost.FitClockSize` не менялись (используется существующий fit). RUN-01, README, IN-01, пакеты и `global.json` не трогал.

## Выполненные команды и фактические результаты

Закреплённый SDK: `C:\Users\User\.dotnet-sdk-11.0.100\dotnet.exe`, каталог добавлялся в `PATH`; все команды выполнялись из корня моего worktree.

### langwatch (попытка по AGENTS.md)

- `Get-Command langwatch` → команда не найдена (пустой вывод).
- `langwatch ingest context` → ошибка PowerShell: `The term 'langwatch' is not recognized as the name of a cmdlet, function, script file, or operable program...`. Команда в окружении отсутствует; учёт через неё не выполнялся и доказательством не считается (фактический источник токенов — метаданные DSH/LLM-рантайма).

### На ветке роли `bench/05-team-wpf` (d2f6573) без Core Logic

Так как по ролям Core принадлежит Logic и в изолированной ветке WPF его изменений ещё нет, здесь доступны только restore и фиксированная попытка сборки:

| Команда | Результат |
|---|---|
| `dotnet --version` | `11.0.100`, exit 0 |
| `dotnet restore FloatingWatch.slnx --locked-mode --source https://api.nuget.org/v3/index.json` | exit 0; восстановлены 4 проекта (Core, FloatingWatch, Watcher, Tests) |
| `dotnet build FloatingWatch.slnx --no-restore -warnaserror` | exit 1; `0 Warning(s)`, `16 Error(s)` — все `CS1061`/`CS0117` в `MainWindow.xaml.cs`: `WatchSettings` из базового Core не содержит `WidthDip`/`HeightDip`. Это ожидаемое отсутствие контракта Logic в изолированной ветке, а не ошибка интеграции. Тесты на этой ветке не запускались (нечего запускать без успешной сборки). |

### Интеграционная проверка на временной локальной ветке (потом удалена)

В моём worktree на временной ветке `wpf-verify-tmp` были слиты (только для проверки, не в моей роли-ветке): мой `d2f6573c26fe1266b750f7e537813590b33fa33e` + Logic tip `62709e9f675b9dd2d466058e6177ee6948cfcfe8` (Core `a3c5f1138fd6476167dd70a95ad9e56f441d6c48`) + Tests `0e6d146acf5d198f587351852e213eb413531e8b` (следующий коммит Tests `1c3e58af0f75c647cd9a00f6f0acb3274f8b8de4` добавляет только handoff-документацию). После прогонов я вернулся на `bench/05-team-wpf` и удалил временную ветку.

| Команда | Результат |
|---|---|
| `dotnet --version` | `11.0.100`, exit 0 |
| `dotnet restore FloatingWatch.slnx --locked-mode --source https://api.nuget.org/v3/index.json` | exit 0; `All projects are up-to-date for restore.` |
| `dotnet build FloatingWatch.slnx --no-restore -warnaserror` | exit 0; `Build succeeded.`, `0 Warning(s)`, `0 Error(s)`, `Time Elapsed 00:00:01.52` |
| `dotnet test --solution FloatingWatch.slnx --no-build --no-restore --output Detailed` | exit 0; `Test run summary: Passed!` — **total: 242, failed: 0, succeeded: 242, skipped: 0, duration: 3m 00s 341ms**; упавших тестов нет. |

Промежуточная проверка только с Logic (до обновления тестов Tests-ролью): total 208, failed 15, succeeded 193, skipped 0, duration 3m 05s 833ms; все 15 падений — старые ожидания тестовой базы (Core-тесты старой схемы и WPF-ожидания `180×76`/индекс 0 после выбора пресета). После применения коммита Tests `0e6d146` полный прогон дал 242/242 passed выше. Новые тесты Tests покрывают сценарии (a)–(f) из её сообщения: восстановление non-preset `203.5×87.25`, общий снимок пресета с темой/прозрачностью/форматом/Topmost, уменьшение под fake-monitor `320×240` и отсутствие роста, drag после пресета, отложенная запись при Exit, Unavailable reload-merge (диск/локальный размер), ремонт невалидной пары.

**Ручные интерактивные проверки на реальном рабочем столе (живой запуск, drag мышью, ручное изменение DPI/монитора) роль WPF не выполняла**; фактически выполнены только команды выше. Чистую проверку кандидата на полном SHA выполняет оркестратор.

## Открытые вопросы, риски, запросы другим ролям

- Контракт Logic получен и подтверждён, тесты Tests ориентированы на тот же наблюдаемый контракт; открытых запросов на изменение кода других ролей нет. Моя роль-ветка сама по себе не собирается до слияния Core-коммита Logic — это ожидаемая ролевая зависимость; прошу оркестратора интегрировать Logic (`a3c5f113...`) и Tests (`0e6d146...`/`1c3e58a...`) и проверить кандидата в чистой копии.
- Reload после `Unavailable` происходит только по существующему пути сохранения (`RequestSave` → `DrainAsync` → повторный `Load`); отдельного фонового наблюдения за файлом/таймера перечитывания я не добавлял — это вне SAVE-04. Поэтому «корректно сливается после reload» проверено для сценариев, где reload инициирован закрытием Settings/Exit/изменением настроек.
- При экстремально малой рабочей области (физический fit < 1 DIP) уменьшенный размер принудительно ограничивается `WatchSettings.MinimumDip == 1 DIP`; это сознательная защита валидности пары для `SaveAsync`, реальными сценариями не проверялась.
- После выбора пресета, который не поместился и был пропорционально уменьшен, `SizeControl` показывает пустой выбор (`SelectedIndex == -1`), а не исходный пресет — это намеренно (фактический размер больше не равен пресету); отдельного текста с текущими DIP не добавлял, новый элемент управления не добавлялся.
- Ручной UAT реального перемещения мышью/смены DPI на настоящих мониторах не выполнялся; автоматические тесты (242/242) пройдены на временном интеграционном merge, а не на ветке роли в одиночку.

## Дополнение: исправление Finding 1 (минимальный размер окна WPF)

- **Коммит исправления:** `911eb700e839e67ef7d8cf16e22bfd90a0e33654` (`fix(save-04): persist fit for sizes clamped by the WPF minimum window`), родитель — `ebd1cfa01c21e41beb1cbd2ef7d564e8cb56ea7e`.
- **Время UTC дополнения:** `2026-12-22T17:03:51.397Z`.
- **Проблема (сообщено Tests на интегрированном `a0e9e1a9`):** при фактическом DPI 125% (`scale = 1.25`) для валидной сохранённой пары `(1, 4096)` существующий fit даёт `desired = 1×100` физических пикселей, но WPF держит минимум ~1 DIP по стороне и фактически получаются bounds `2×100`; `UpdateDisplay` делал early return `actual != desired` до `RememberPlacement`, поэтому `RequestedClockSize` оставался `(1, 4096)`, а уменьшение не сохранялось. Аналогично для `(4096, 1)`: `desired = 320×1`, `actual = 320×2`.
- **Исправление (только `src/FloatingWatch/MainWindow.xaml.cs`, +26/−1):** в `UpdateDisplay` проверка разделена: `generation != _displayGeneration` и `!host.TryGetSynchronizedBounds(...)` по-прежнему ведут к return, а `actual != desired` допускается только если сработал `IsMinimumWindowSizeClamp(desired, actual, target)`: фактический прямоугольник целиком внутри `target.WorkArea`, его левый/верхний край отличается от desired не более чем на 1 px, и по каждой стороне либо `actual == desired`, либо `desired < ceil(scale)` и `actual ∈ [desired, ceil(scale)]` (минимум WPF ≈ 1 DIP), причём хотя бы одна сторона действительно ужата минимумом. При любом другом расхождении (вне рабочей области, больше минимума, меньше desired, сдвиг) — прежний early return. После допуска `RememberPlacement` работает по фактическим bounds: его пропорциональный fit и ограничение пары `[1, 4096]` DIP дают ожидаемые `persisted DIP`: `(1, 80)` / `(256, 1)` при 125% и `(1, 104)` / `(320, 1)` при 100%; пары сохраняются и переживают повторный запуск.
- **Файлы исправления:** только `src/FloatingWatch/MainWindow.xaml.cs` (плюс это дополнение к handoff). Core/Tests/пакеты не менялись.
- **Фактические проверки после исправления:** на временной локальной ветке `wpf-verify-tmp` (потом удалена) слиты мой `911eb700e839e67ef7d8cf16e22bfd90a0e33654` + Logic tip `62709e9f675b9dd2d466058e6177ee6948cfcfe8` (Core `a3c5f1138fd6476167dd70a95ad9e56f441d6c48`) + Tests tip `8abe2fe81ad3e63e954fd016607b6ee996c71613` (тесты `0e6d146` + handoff-документация). Фактический DPI хоста в этом прогоне — **125%** (`WindowPlacement.GetMonitors().Single(IsPrimary).Scale == 1.25`). `dotnet --version` → `11.0.100`, exit 0; `dotnet restore FloatingWatch.slnx --locked-mode --source https://api.nuget.org/v3/index.json` → exit 0 (`All projects are up-to-date for restore.`); `dotnet build FloatingWatch.slnx --no-restore -warnaserror` → exit 0, `0 Warning(s)`, `0 Error(s)`; `dotnet test --solution FloatingWatch.slnx --no-build --no-restore --output Detailed` → exit 0, `Test run summary: Passed!` — **total: 244, failed: 0, succeeded: 244, skipped: 0, duration: 3m 35s 384ms**.
- **Состав 244:** 242 теста из коммитов Logic/Tests + 2 моих временных probe-теста (не закоммичены, файл `WpfTempExtremeSizeProbe.cs` удалён): (1) reflection-проверка `IsMinimumWindowSizeClamp` на scale 1.25/1.5/2/3 (принимает только ужатие до `ceil(scale)`, отвергает выход из WorkArea, лишний рост, уменьшение и несвязанное расхождение); (2) end-to-end «ExtremeValidPairAtCurrentDpiShrinksAndPersists» на fake work area `320×240` при фактическом scale 1.25: seed `(1,4096)` → `RequestedClockSize` и файл `(1,80)`, native bounds `2×100`; seed `(4096,1)` → `(256,1)`, native bounds `320×2`; повторный запуск каждого seed сохраняет те же пары и не увеличивает размер, обе пары внутри work area, `ClockSizeIndex == -1`. Временная ветка и probe-файл удалены; в роль-ветке только WPF-код и handoff.
- **Известное ограничение исправления:** допуск `IsMinimumWindowSizeClamp` рассчитан на минимум WPF ≈ 1 DIP (`ceil(scale)` физических пикселей) и на фактический прямоугольник, целиком помещающийся в `target.WorkArea`. Если окно у самого края рабочей области после минимального ужатия выходит за неё на пиксель, действует прежний early return (в тестовом сценарии `320×240` с отступами 24 DIP bounds помещаются).
