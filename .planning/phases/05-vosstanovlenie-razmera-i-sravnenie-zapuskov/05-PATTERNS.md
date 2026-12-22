# Phase 5: Восстановление размера и сравнение запусков — карта паттернов

**Mapped:** 2026-12-22
**Основание:** [05-CONTEXT.md](05-CONTEXT.md). `RESEARCH.md` для этапа 5 не создавался: исследование явно пропущено. Дополнительно прочитаны исходники, тесты, документация, `04-REVIEW.md`, `04-REVIEW-DISPOSITION.md`, `.planning/ROADMAP.md`, `.planning/REQUIREMENTS.md`, `.planning/research/ARCHITECTURE.md` и `PITFALLS.md`.
**Область:** SAVE-04, BENCH-01–03, RUN-01, README и обязательные до базовой линии исправления WR-01–WR-04 этапа 4.

> Имена новых полей JSON, новых файлов, директорий замеров и классов ниже — возможные места реализации, а не зафиксированный контракт. `05-CONTEXT.md` оставляет планировщику имена и вложенность полей размера, структуру README, форму хранения исходных данных и способ изоляции. Ни один исходный файл или тест при подготовке этой карты не изменялся.

Снимок дерева на момент картирования: ветка `main`, HEAD `00325f58951a6d1a567575dfa3d6c10aacccc9ec`, рабочее дерево чистое. В корне нет `README.md`; `src/FloatingWatch/App.xaml.cs` отсутствует; в каталоге этапа 5 есть только `05-CONTEXT.md` и `05-DISCUSSION-LOG.md`. В ходе картирования тесты не запускались.

## Классификация областей

| Возможная область | Роль | Поток данных | Ближайший tracked-аналог | Качество |
|---|---|---|---|---|
| `src/FloatingWatch.Core/WatchSettings.cs` — модель размера | domain / schema | JSON → проверенная неизменяемая запись настроек → WPF и хранилище | сама запись `WatchSettings` и `SettingsPlacement` (`WatchSettings.cs:3-22`) | partial: схема есть, размера нет; пресеты и DIP сейчас живут только в WPF |
| `src/FloatingWatch.Core/SettingsStore.cs` — разбор, ремонт, запись размера | validation / repository | байты файла → `JsonDocument` → поля и их независимая валидация → `SettingsLoadResult`; обратно — анонимный объект → временный файл → замена | `Parse` и `WriteFile` (`SettingsStore.cs:52-104,176-237`) | strong: готовая схема валидации, ремонта и атомарной записи; нужно расширить её размером |
| `src/FloatingWatch/MainWindow.xaml.cs` — загрузка размера, применение, снимок сохранения | WPF stateful controller / composition | `WatchSettings` → `_sessionSize` → `RequestedClockSize` → `WindowPlacement`/`WindowInputHost`; изменения → `_committed` + `Changes` → `SettingsSaveCoordinator` | `ApplyPreferences`, `UpdateDisplay`, `RememberPlacement`, `Merge`, `CommitPreferences`, `SetClockSize` (`MainWindow.xaml.cs:187-193,211-306,356-392,661-687`) | partial: размер уже применяется и уменьшается в памяти, но не входит в снимок и не сохраняется |
| `src/FloatingWatch/WindowPlacement.cs` — политика восстановления и fit | чистая геометрия | `SettingsPlacement` + запрошенный DIP-размер + монитор → физический `Rect` → clamp в рабочую область | `RestorePlacement`, `CapturePlacement`, `ClampToWorkArea` (`WindowPlacement.cs:67-130`) | strong: пропорциональное уменьшение уже здесь; отсутствует возврат уменьшенного размера в DIP для сохранения |
| `src/FloatingWatch/WindowInputHost.cs` — `FitClockSize`/`ApplyRequestedSize` | WPF/native геометрия | запрошенный DIP-размер + рабочая область + масштаб → пиксельный размер; `ApplyRequestedSize` и `MoveToPointer` вызывают fit | `FitClockSize` (`WindowInputHost.cs:175-206`), `ApplyRequestedSize` (`:208-254`), `MoveToPointer` (`:595-638`) | strong: существующий путь уменьшения переиспользуется без нового алгоритма |
| `src/FloatingWatch/SettingsWindow.xaml.cs` и `.xaml` — три пресета размера | WPF view/binding | `SelectedIndex` → `SetClockSize` → `RequestedClockSize` → размер окна; обратно — `ClockSizeIndex` | `SizeControl` (`SettingsWindow.xaml.cs:50-57`, `SettingsWindow.xaml:49-55`) | partial: пресеты работают, но `ClockSizeIndex` — обязательный `int`; восстановленный не-пресетовый размер не имеет естественного отображения |
| `src/FloatingWatch/App.xaml` (+ новый `App.xaml.cs`) и новый примитив блокировки экземпляра | composition root / lifecycle guard | запуск процесса → проверка блокировки сеанса → только владелец создаёт `MainWindow` (и тем самым читает настройки) | `App.xaml:1-5`; `WatcherProcessLock` (`src/FloatingWatch.Watcher/EpisodeStateStore.cs:375-403`); логирование `Program.cs:36-40,74-78` | partial: есть образец файловой эксклюзивной блокировки и порядок запуска watcher, но WPF-кода запуска нет, named mutex в репозитории не используется |
| `src/FloatingWatch.Watcher/{Program,WatchScope,WatcherLoop,ProcessCommand,RepairCoordinator}.cs` — WR-01–WR-04 | инфраструктура watcher (правки до baseline) | блокировка → состояние; файлы → отпечаток; подписка ФС → события; stdout/stderr → ограниченный хвост → журнал/отчёт | те же файлы и `WatcherProcessLock`, `SnapshotFingerprint`, `Subscribe`, `BoundedOutputTail` | exact: адреса замечаний известны, нужны правки и регрессионные тесты |
| Протокол и журнал двух замеров (новые файлы, имя не задано) | оркестрация / measurement harness | базовый SHA + задание → изолированные worktree/ветки → сессии и участники → фактические метаданные токенов и времена → нормализованные итоги → правило победителя | `docs/handoffs/03/*.md`; журнал watcher `artifacts/watcher/journal.jsonl`; `.planning/phases/04-*/04-*-SUMMARY.md` (только структура, не данные о токенах) | none для замера; partial для ручных handoff и JSONL-журнала |
| Исходные данные замеров (новый tracked-каталог, имя не задано) | evidence / data store | сырые выгрузки метаданных, времена, журналы, вывод проверок → ссылки из README и handoff | `.planning/**` и `docs/**` tracked; `artifacts/` и `TestResults/` в `.gitignore` | none: готового каталога, схемы или скрипта сбора нет; `tokens:` в SUMMARY — оценка, не факт |
| `README.md` | итоговый отчёт для читателя | схема команды, ссылки на handoff и сырые данные, методика, фактические результаты, ограничения | `docs/BUILD.md`, `docs/WATCHER.md` (разделы «Фактические результаты»), `docs/handoffs/03/logic.md` | none для README; strong для стиля документации |
| `docs/BUILD.md`, `docs/WATCHER.md` | процедурная документация | команды проверки, ручные сценарии, актуальное поведение watcher | сами файлы | strong; после WR-исправлений и RUN-01 отдельные утверждения могут устареть |
| `tests/FloatingWatch.Tests/SettingsStoreTests.cs`, `SettingsWindowTests.cs`, `SettingsProcessTests.cs`, `WindowPlacementTests.cs` | тесты Core, WPF, процессов, геометрии | временный профиль/каталог и управляемые мониторы → наблюдаемые настройки, пиксельные границы, записи | сами файлы | strong; часть существующих ожиданий буквально фиксирует «размер не сохраняется» и должна измениться |
| Новые тесты блокировки экземпляра (имя файла не задано) | tests / process scenarios | изолированное имя/область блокировки + реальный exe → один живой процесс, код выхода 0 у второго, байты настроек не меняются | `SettingsProcessTests.cs:51-172,242-352`; `WatcherEpisodeStateTests.cs:278-314` | partial: процессные приёмы есть, но блокировки часов и изоляции имени нет |
| `FloatingWatch.slnx`, `tests/FloatingWatch.Tests/FloatingWatch.Tests.csproj`, юнит-проекты | сборка/подключение | перечень проектов → restore/build/test | сами файлы; SDK-style globs включают новые `.cs` автоматически | exact: новые файлы в существующих проектах не требуют правок этих файлов; новые пакеты не нужны |

## Обязательная последовательность до baseline

`05-CONTEXT.md` D-06/D-07/D-17 задают порядок: **WR-01–WR-04 → новый зафиксированный baseline SHA без SAVE-04 → одиночный замер → командный замер → RUN-01 → README/интеграция**. RUN-01 и README не входят в baseline и в сравнение. IN-01 не обязателен (D-06, `<deferred>`).

### WR-01–WR-04: что именно исправляется до baseline

Источник: `04-REVIEW.md:39-64`, статусы — `04-REVIEW-DISPOSITION.md:7-15`. Все четыре замечания имеют статус `open`; они не блокировали приёмку этапа 4, но должны быть исправлены в следующей работе, то есть до заморозки общего SHA.

| ID | Файл и строки | Требуемое свойство и правка | Ближайший аналог | Тест, который нужно добавить/поправить |
|---|---|---|---|---|
| WR-01 | `src/FloatingWatch.Watcher/Program.cs:74-78` | Только владелец блокировки читает `Exists`/`Load` и состояние, по которому выдаётся бюджет. Порядок: создать каталог → `WatcherProcessLock.Acquire` → `stateStore.Exists`/`Load` → создать цикл; блокировку удерживать до конца. | `WatcherProcessLock` (`EpisodeStateStore.cs:375-403`) на `FileStream(..., FileAccess.ReadWrite, FileShare.None)`; освобождение handle ОС при завершении процесса. Принцип «сначала lock, потом чтение состояния» — тот же, что нужен RUN-01. | Воспроизвести гонку: второй процесс приходит, пока первый удерживает блокировку и исчерпывает попытку, после освобождения блокировки второй обязан прочитать уже сохранённое терминальное состояние и не повторять проверку/команду. Для детерминизма предусмотреть точку синхронизации (в исходном баге — паузу между чтением и захватом). Существующий `SecondWatcherOnSameStateDirectoryExitsAndFirstKeepsRunning` (`WatcherEpisodeStateTests.cs:278-314`) покрывает только одновременный старт. **Внимание:** `CorruptStateFailsClosedWithoutRunningCommands` (`WatcherEpisodeStateTests.cs:258-275`) сейчас утверждает, что при повреждённом состоянии lock-файл не создан (строки 273–274); после переноса захвата блокировки раньше чтения это ожидание станет неверным (lock уже может существовать, но должен быть освобождён при выходе). |
| WR-02 | `src/FloatingWatch.Watcher/WatchScope.cs:247-272` (`Compute`, `SnapshotFingerprint`) | При ошибке чтения файла отпечаток не должен меняться и открывать ложный эпизод. Считать хеш файла в отдельный буфер и добавлять в общий хеш только после полного успешного чтения; при сбое прекращать вычисление снимка без открытия эпизода и повторить позже либо сохранять последнее известное значение файла. | Текущий `IncrementalHash` и `AppendData` в `WatchScope.cs:243-267`; фильтр и `SnapshotFingerprint` уже покрыты `WatcherChangeDetectionTests.cs:69+`. | Юнит- или процессный тест: взять базовый снимок, открыть файл с несовместимым sharing (например, `FileShare.None`) и вызвать `Compute()`: не должно быть нового отпечатка/эпизода; после снятия блокировки снимок снова корректен. |
| WR-03 | `src/FloatingWatch.Watcher/WatcherLoop.cs:180-222` (`Subscribe`) | Отсутствующий при старте каталог из `watch` не должен навсегда остаться нерекурсивным. Подписаться рекурсивно на ближайший существующий предок и переподписаться/обновить наблюдение при появлении цели либо отклонять отсутствующий каталог конфигурацией. | `Subscribe` и `OnPathChanged` (`WatcherLoop.cs:180-233`); уже существующие процессные сценарии `WatcherProcessTests`. | Процессный тест «создать каталог после старта и изменить файл внутри»: ожидается проверка нового файла. Сейчас `WatchFilter...` и `WatcherProcessTests` используют существующие каталоги. |
| WR-04 | `src/FloatingWatch.Watcher/ProcessCommand.cs:18-19,52-65,91-92,255-265`; `RepairCoordinator.cs:481-498`; `WatcherLoop.cs:608-610,626` | Лимит памяти и отчёта должен считаться в байтах, а не в символах; одна огромная строка без `\n` не должна буферизоваться без ограничения. Заменить `BeginOutputReadLine`/`OutputDataReceived` на чтение обоих потоков фиксированными байтовыми буферами в кольцевой буфер; ограничения журнала (`MaximumOutputTail = 8192` символов, `WatcherLoop.cs:19`) и отчёта (`maximumReportLength = 64 * 1024` символов, `RepairCoordinator.cs:481`) пересчитать в байтах. | Текущий `BoundedOutputTail` (`ProcessCommand.cs:244-275`) и `OutputTailLimit = 28672` (`:19`); `TruncateTail` (`WatcherLoop.cs:608-630`). | Тест с одной очень длинной строкой без перевода строки (процесс/заглушка, выводящая мегабайты): память и размер хвоста/отчёта ограничены в байтах, процесс не зависает, чтение обоих потоков завершается. Расширить `JournalAndFailureReportTruncateOutputTail` (`WatcherVerificationTests.cs:209`). |

Проверять WR-исправления нужно тем же штатным набором, что и раньше: полный `dotnet test --solution FloatingWatch.slnx --no-build --no-restore --output Detailed`; на момент приёмки этапа 4 было **150/150** без пропусков (`04-REVIEW.md:37`, `04-VERIFICATION.md:11`, `docs/WATCHER.md:207`). После исправлений и новых тестов число изменится — в отчётах указывать фактическое, а не копировать 150.

## SAVE-04: схема DIP-размера и валидация в Core

### Что уже есть

`src/FloatingWatch.Core/WatchSettings.cs:12-22` — позиционная запись настроек без размера и статический `Default`:

```csharp
public sealed record WatchSettings(
    string Theme,
    int DigitOpacity,
    string TimeFormat,
    bool AlwaysOnTop,
    SettingsPlacement Placement)
{
    public static WatchSettings Default { get; } = new(
        "Light", 100, "24-hour", true,
        new SettingsPlacement(null, null, null, null, null, null, null));
}
```

`SettingsStore.Parse` (`SettingsStore.cs:52-104`) разбирает каждое поле отдельно, подставляет значение по умолчанию только для неверного поля и выставляет общий статус `RepairRequired`, если хотя бы одно поле неверно (строки 96–103). Существующие поля размера в схеме отсутствуют; известные JSON-поля перечислены в `WriteFile` (`SettingsStore.cs:188-204`) — `theme`, `digitOpacity`, `timeFormat`, `alwaysOnTop`, `placement` и семь полей `placement`. Запись атомарная: временный файл рядом с целевым, `Flush(flushToDisk: true)`, закрытие, затем `File.Replace` (или `File.Move(overwrite: false)` при первом создании); при сбое замены временный файл удаляется, а прежние байты остаются (`SettingsStore.cs:152-237`). `SaveAsync` отказывается писать после `Unavailable`, пока не выполнен успешный `Load` (`:157-162`).

Для валидации чисел уже есть два образца:

```csharp
private static double? ReadOffset(JsonElement element) =>
    element.ValueKind == JsonValueKind.Number && element.TryGetDouble(out double value) &&
    double.IsFinite(value) && value >= 0 ? value : null;

private static int? ReadAnchor(JsonElement element) =>
    element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out int value) ? value : null;
```

`ReadOffset` (`SettingsStore.cs:145-147`) — прямой образец для конечного числа: проверка `ValueKind == Number`, `TryGetDouble`, `double.IsFinite`, диапазон. В `Parse` также видна проверка диапазона до округления (`digitOpacity`, `:70-75`) и независимое сохранение валидных соседей (`PartialCorruptionPreservesEveryValidSibling`, `SettingsStoreTests.cs:78-95`).

### Что следует из D-01–D-04

- В `settings.json` пишутся ровно два числа в DIP — ширина и высота. **Не** индекс пресета (`sizeIndex`/`preset`) и **не** физические пиксели. Имена и вложенность (например, `widthDip`/`heightDip` или объект `size`) — решение планировщика; от них зависит, какие старые имена останутся «неизвестными полями».
- Валидна только пара: оба поля обязательны, оба конечные числа в диапазоне **1–4096 DIP включительно**. Если отсутствует или неверно хотя бы одно, оба значения размера заменяются стандартом **180 × 76 DIP**. Остальные валидные поля (тема, прозрачность, формат, Topmost, placement) должны сохраняться, как и раньше; общий статус становится `RepairRequired`. Примеры невалидных значений: отсутствие одного/обоих, строка, `null`, `true`, массив/объект, `0`, отрицательное, `< 1`, `> 4096`, переполнение в `Infinity` (именно поэтому `double.IsFinite`), дробное значение в диапазоне — валидно, если является конечным числом.
- Старый файл этапа 3 без полей размера — это `RepairRequired` с размером по умолчанию 180 × 76. «Исправление идёт через существующее поведение стартового ремонта»: в `MainWindow.UpdateDisplay` при `_readStatus is Missing or RepairRequired` и первом размещении вызывается `RequestSave()` (`MainWindow.xaml.cs:272-279`), и файл перезаписывается полной актуальной схемой. Для отсутствующего файла — тот же путь с `Missing`.
- Размер входит в тот же снимок `WatchSettings`, что тема, непрозрачность, формат, Topmost и позиция (D-04). Поэтому его нужно добавить в `SettingsStore.WriteFile` и во все места, где строится/сливается `WatchSettings`, а не хранить отдельным файлом или отдельной записью.
- `WatchSettings` — позиционная запись, сравнение по значению используется в `SettingsSaveCoordinator` (`snapshot == _baseline`, `:59,78-82`), в `RequestSave`/`Merge` и в `Assert.AreEqual` тестов. Добавление поля автоматически включает размер в равенство. Если добавить его позиционным параметром, сломаются все существующие вызовы `new WatchSettings(...)` в `WatchSettings.cs`, `SettingsStore.cs`, `MainWindow.xaml.cs` и тестах — их придётся обновить; `with { ... }`-вызовы продолжат работать. Это планировочный выбор, а не готовый паттерн.
- В Core нет отдельного типа `Size`: WPF `System.Windows.Size` не должен попадать в `net11.0` Core. Для DIP-пары понадобится собственный тип/поля в `WatchSettings` (или два числовых свойства). Аналог — `SettingsPlacement` как отдельная запись в `WatchSettings.cs:3-10`.

### Тестовые ожидания, которые уже есть и изменятся

`SettingsStoreTests.cs:25-38` задаёт `Preferences`, `Defaults` и `ValidJson`; `AssertSchema` (`:230-248`) проверяет точный набор ключей корня и `placement`. `UnknownPropertiesAndSizeAreExcludedFromSavedSchema` (`:139-151`) сейчас явно вставляет `"width":360,"height":152,"sizeIndex":2,"extra":{}` и утверждает, что после загрузки/сохранения их нет в файле. После SAVE-04 этот тест нельзя оставлять как есть: он фиксирует прежнее правило «размер не сохраняется». Нужно:

1. Обновить `Defaults`/`Preferences` и `AssertSchema`: в корне появляется размер (в выбранной схеме), `sizeIndex`/`preset`/`bounds`/`extra` по-прежнему не пишутся; при необходимости сохранить `width`/`height` как неизвестные имена, если выбраны другие имена полей.
2. Добавить табличные `[DataRow]` по образцу `OpacityChecksRangeBeforeRoundingHalfUp` (`:116-136`): валидные границы `1` и `4096`; невалидные `0`, `-1`, `<1`, `>4096`, строка, `null`, пропуск; отдельно — «валидная ширина + отсутствующая/неверная высота → обе 180 × 76»; отдельно — «невалидный размер + валидные соседи → соседи сохранены, обе размерности стандартные, статус `RepairRequired`». Проверить `double.IsFinite` на значении, переполняющем `double` (например, `1e400`).
3. Проверить round-trip не-пресетового размера (например, уменьшенного дробного, полученного после fit) и убедиться, что он не округляется до одного из трёх пресетов и не теряется. Существующий `MissingFileOrDirectoryReturnsDefaultsAndAllowsFirstCreation` (`:40-56`) должен увидеть новый `Default` с 180 × 76.
4. `SettingsStore` по-прежнему не должен писать файл при простом `Load`; ремонт выполняется существующим путём `SettingsSaveCoordinator`/`RequestSave`. Проверить, что `Unavailable` не приводит к записи размера по умолчанию и не затирает недоступный файл.

## SAVE-04: WPF — восстановление, уменьшение и сохранение размера

### Текущий поток размера

Размер сейчас целиком живёт в `MainWindow` и не входит в `WatchSettings`:

```csharp
private Size _sessionSize = new(180, 76);
...
private static readonly Size[] ClockSizes = [new(180, 76), new(270, 114), new(360, 152)];
internal int ClockSizeIndex { get; private set; }
internal Size RequestedClockSize => _sessionSize;
```

(`MainWindow.xaml.cs:55,71-73`). `ClockSizes` — единственный источник трёх пресетов; `MainWindow.xaml:5` задаёт начальные `Width="180" Height="76"`, а `SettingsWindow.xaml:49-55` содержит те же три подписи `180 × 76`, `270 × 114`, `360 × 152`.

Загрузка в конструкторе (`MainWindow.xaml.cs:142-151`): `LoadSettings(store)` → `_committed = loaded.Settings` → `ApplyPreferences(_committed)`; `ApplyPreferences` (`:187-193`) применяет только тему, прозрачность, формат и Topmost — размер не применяется. `WindowPlacement.PlaceInitial(this)` вызывается ещё раньше (`:109`), до загрузки настроек.

После инициализации источника `UpdateDisplay` (`:211-285`) выбирает целевой монитор, восстанавливает физический `Rect` через `WindowPlacement.RestorePlacement(placement, RequestedClockSize, target)` (`:248`, `:255`), при необходимости повторяет после чтения фактического масштаба (`GetScale(hwnd)`), затем вызывает `RememberPlacement(actual, target)` и при изменении/первом ремонте — `RequestSave()`.

`WindowPlacement.RestorePlacement` (`WindowPlacement.cs:83-98`) вызывает `WindowInputHost.FitClockSize(requestedDip, work, monitor.Scale)` и размещает результат по краям/отступам. `FitClockSize` (`WindowInputHost.cs:175-206`) — готовый пропорциональный fit, учитывающий и место под окно Settings:

```csharp
double reserve = Math.Ceiling(8 * scale) + Math.Min(Math.Ceiling(104 * scale), Math.Floor(height / 4));
double budget = height - 2 * reserve;
if (budget < 1)
    budget = height;

double factor = Math.Min(scale, Math.Min(width / requested.Width, budget / requested.Height));
return new Size(Math.Clamp(Math.Round(requested.Width * factor), 1, width),
                Math.Clamp(Math.Round(requested.Height * factor), 1, budget));
```

`Math.Round` здесь — банковское округление по умолчанию. При 125% для 270 × 114 DIP получается 338 × 142 px (`337.5 → 338`, `142.5 → 142`), что совпадает с примером в `05-CONTEXT.md`. Тесты не должны требовать точного масштабирования в другую сторону или 338 × 143.

Уменьшение в памяти уже реализовано в `RememberPlacement` (`MainWindow.xaml.cs:287-306`):

```csharp
if (bounds.Width < Math.Round(_sessionSize.Width * monitor.Scale) ||
    bounds.Height < Math.Round(_sessionSize.Height * monitor.Scale))
{
    double factor = Math.Min(bounds.Width / _sessionSize.Width, bounds.Height / _sessionSize.Height) / monitor.Scale;
    _sessionSize = new Size(_sessionSize.Width * factor, _sessionSize.Height * factor);
}

SettingsPlacement actual = WindowPlacement.CapturePlacement(bounds, monitor);
bool changed = actual != _committed.Placement;
if (changed && (_initialPlacement.MonitorId is not null || _readStatus != SettingsReadStatus.Unavailable))
{
    _unsaved |= Changes.Placement;
}

_initialPlacement = actual;
_committed = _committed with { Placement = actual };
return changed;
```

Именно здесь уже уменьшается `_sessionSize` при старте, смене монитора и перетаскивании (`CaptureCurrentPlacement` → `RememberPlacement`, `:324-354`), но результат не попадает в `_committed`, `Changes` и файл. `WindowInputHost.MoveToPointer`/`ApplyRequestedSize`/`UpdateDrag` (`WindowInputHost.cs:208-254,595-674`) аналогично применяют `FitClockSize` к `RequestedClockSize`; `UpdateDrag` по отпусканию вызывает `MainWindow.CommitClockPlacement()` → `RequestSave()`.

`SetClockSize` (`MainWindow.xaml.cs:661-687`) применяет пресет сразу: устанавливает `ClockSizeIndex`, `_sessionSize`, при отсутствии `_inputHost` — `Width/Height`; иначе `_inputHost.ApplyRequestedSize()`, затем при необходимости `CaptureCurrentPlacement()`. Он **не** вызывает `RequestSave()` и не выставляет `_dialogChanges`; сохранение откладывается до закрытия Settings (`ShowSettings` → `CommitPreferences`), перемещения или Exit. Это ровно правило D-04.

Снимок для записи строится в `CommitPreferences` (`MainWindow.xaml.cs:363-384`), а слияние — в `Merge` (`:356-361`):

```csharp
var live = new WatchSettings(UseDarkTheme ? "Dark" : "Light", DigitOpacityPercent,
    Use12Hour ? "12-hour" : "24-hour", Topmost, _committed.Placement);
_committed = Merge(_committed, live, _dialogChanges);
_unsaved |= _dialogChanges;
...
RequestSave();
```

```csharp
private static WatchSettings Merge(WatchSettings disk, WatchSettings local, Changes changes) => new(
    changes.HasFlag(Changes.Theme) ? local.Theme : disk.Theme,
    ...
    changes.HasFlag(Changes.Placement) ? local.Placement : disk.Placement);
```

`Changes` (`:59-63`) содержит `None, Theme, Opacity, Format, Topmost, Placement`; для размера понадобится отдельный флаг (например, `Size = 32`) либо эквивалентное отслеживание, иначе при `MergeReloadedSettings` (`:402-422`) локально изменённый/уменьшенный размер будет потерян или затрёт дисковый. `SettingsSaveCoordinator.RequestSave` не пишет снимок, равный baseline (`SettingsSaveCoordinator.cs:59-65`), а `FlushForExitAsync` дожидается последней записи (`:72-90`); `MainWindow.OnClosing` (`MainWindow.xaml.cs:464-519`) вызывает `CommitPreferences()` для открытого Settings и `FlushForExitAsync()`, отменяя закрытие до завершения записи.

### Что нужно связать

1. **Старт.** После `LoadSettings` присвоить `_sessionSize` (и связанное состояние пресета) из `loaded.Settings` до первого `UpdateDisplay`/`ApplyPreferences`. Сейчас `ApplyPreferences` размер не трогает; если применять его там, делать это до `OnSourceInitialized`, пока `_inputHost is null`, либо сразу через `Width/Height`, как в `SetClockSize`.
2. **Процент уменьшения при старте/смене монитора/перетаскивании.** `RememberPlacement` уже вычисляет уменьшенный `_sessionSize`; надо сохранять его в `_committed` как размер сессии и помечать изменение (`Changes.Size`/`_unsaved`), чтобы `UpdateDisplay`/`UpdateDrag`/`CommitClockPlacement` записали его. Сейчас `RememberPlacement` возвращает только `actual != _committed.Placement`; если уменьшился размер, а позиция/края не изменились, `changed` останется `false` — условие сохранения в `UpdateDisplay` (`:272-279`) нужно расширить на размер. При `_readStatus == Unavailable` уменьшение, как и позиция, не должно помечаться к записи до успешного reload (существующий guard `:298`).
3. **Стабильность при повторном запуске.** После старта на большом экране `_sessionSize` берётся из файла, поэтому уменьшенный размер не вырастает. Но `FitClockSize` округляет до пикселей и резервирует место под Settings: вычисленный из `bounds` коэффициент может дать дробный DIP-размер, чуть меньше исходного; при каждой смене монитора он может ещё немного уменьшаться. Нужно осознанно нормировать сохраняемый DIP-размер и проверить, что он остаётся в диапазоне 1–4096 DIP (D-02). В частности, при экстремально маленькой рабочей области `FitClockSize` гарантирует лишь минимум 1 px; коэффициент из `RememberPlacement` может дать < 1 DIP, что нельзя записывать как валидный размер по D-02 — иначе следующий старт сбросит размер на 180 × 76. Это крайний случай для плана и теста.
4. **Пресеты и файл.** `ClockSizeIndex` — `int`, `SettingsWindow` выставляет `SizeControl.SelectedIndex = clock?.ClockSizeIndex ?? 0` до подписки на `SelectionChanged` (`SettingsWindow.xaml.cs:50-57`), а тесты сейчас ожидают `0` после любого старта. После SAVE-04 файл может содержать не только три пресета (D-02/D-03); индекс пресета нельзя хранить (D-01). Нужно решить, как отобразить не-пресетовый размер в `SizeControl` (например, «нет выбранного» или производный индекс), не сбрасывая сам размер и не вызывая ложный `SetClockSize` при инициализации. `SetClockSize` по-прежнему задаёт один из трёх пресетов; после выбора и закрытия Settings/перемещения/Exit размер попадает в общий снимок. `RequestedClockSize` остаётся DIP-размером сеанса.
5. **Снимок и merge.** Добавить размер в `live` (`CommitPreferences`), в `Merge` через `Changes.Size`, в стартовый `_committed` и в обработку `MergeReloadedSettings`/`CompletePlacement`-подобное дополнение, если оно нужно. Уменьшение, произошедшее при открытом Settings, должно пережить ответ `SettingsSaveCoordinator` после `Unavailable`/reload и быть отражено в `SizeControl`, не теряя уже введённые пользователем значения.
6. **Сохранение и Exit.** Использовать существующий `SettingsSaveCoordinator` без нового пути записи: `RequestSave(_committed, ++_version, _unsaved != Changes.None)`, ожидание в `OnClosing`, сброс `_unsaved` в `OnSaved`. Иначе возможны дубли записи/потеря последнего изменения размера.

### Ближайшие тесты, ожидания которых меняются

Все перечисленные тесты сейчас проходят (150/150 на этапе 4) и кодируют отсутствие размера в `WatchSettings`; их нужно обновить, а не обходить.

| Тест | Что сейчас закрепляет | Что должно стать после SAVE-04 |
|---|---|---|
| `SettingsWindowTests.SettingsPreferencesRoundTripAfterDialogClose` (`:424-483`) | Выбор `SizeControl.SelectedIndex = 1` не попадает в `WatchSettings`; второй запуск ожидает `ClockSizeIndex == 0` (`:472`) | В сохранённом `WatchSettings` есть 270 × 114; при повторном запуске окно 270 × 114, выбран соответствующий пресет (не 0) |
| `SettingsWindowTests.ReleasedDragPersistsClampedPlacement` (`:655-718`) | `SetClockSize(1, null)`, затем перетаскивание; после второго запуска ожидается `ClockSizeIndex == 0` и 180 × 76 (`:712-713`) | Размер 270 × 114, установленный перед перемещением, входит в снимок при `CommitClockPlacement` и восстанавливается; второй запуск не сбрасывает его на 180 × 76 |
| `SettingsWindowTests.StartupRepairsSettingsBeforeExit` (`:485-511`) | После ремонта `ClockSizeIndex == 0`; строки без валидного размера дают стандарт | Старый/частичный JSON без валидной пары → после ремонта 180 × 76 в файле и в окне; добавить варианты с валидным/невалидным размером |
| `SettingsWindowTests.UnavailableAtStartupPreservesDiskPreferencesWhenUserChangesOpacity` (`:513-546`) | Ожидаемый `WatchSettings` строится из текущих 5 полей; файл без размера | Учесть размер в ожиданиях; проверить, что `Unavailable` не приводит к записи размера по умолчанию поверх недоступного файла и merge после освобождения блокировки корректен |
| `SettingsWindowTests.AppliesMonitorRemovalWhileSettingsOpen` (`:742-810`) | После удаления монитора сохраняется выбранный в диалоге размер (`sessionSize`), но в `WatchSettings` его нет; ожидаемые записи — только 5 полей | Ожидаемые `WatchSettings` включают размер; при смене на маленький монитор уменьшенный DIP-размер попадает в запись, возврат большого монитора не увеличивает его и не вызывает лишнюю запись |
| `SettingsWindowTests.NestedDisplayUpdateUsesLatestMonitorWithoutDuplicateWrite` (`:812-844`) | Ожидается ровно одна запись после отображения | Снимок включает размер по умолчанию/сессии; число записей не растёт |
| `SettingsWindowTests.MissingStartupMonitorIsReplacedImmediately` (`:720-740`) | Ожидаемые `WatchSettings` из 5 полей | Добавить размер в ожидания; размер при замене монитора следует D-03 |
| `SettingsWindowTests.CleanExitDoesNotRewriteSettings` (`:846-862`) | Чистый Exit не пишет файл | Остаётся верным; baseline включает размер, загруженный из файла |
| `SettingsWindowTests.ExitWaitsForSettingsWrite`, `SettingsSaveRetriesLatestSnapshot`, `SettingsSaveWarningFollowsFailureEpisode` | Ожидаемые снимки из 5 полей | Добавить размер в ожидания; поведение очереди/повторов не менять |
| `SettingsStoreTests` — все фикстуры `Preferences`/`Defaults` и `AssertSchema` (`:25-38,230-248`) | 5 полей корня | Добавить поля размера в фикстуры и точный набор ключей схемы |
| `SettingsProcessTests` — `ExpectedRootKeys`, `TryReadSettings`, `RunScenario` (`:18-21,51-172,242-356`) | Точный набор корневых ключей старого формата; после закрытия файл не перезаписывается | Обновить ключи и `SettingsValue`; добавить сценарии SAVE-04 (см. ниже) |

`WindowPlacementTests.FitsRequestedClockAndLeavesRoomForSettings` (`:61-97`) и `RestoredPlacementFitsSmallerWorkAreaProportionally` (`:119-129`) уже проверяют пропорциональный fit и запас под Settings; базовая формула не меняется. Новый тест должен проверять не только `RestorePlacement`, но и то, что уменьшенный DIP-размер попадает в файл, а при следующем старте не вырастает. Для чистоты можно вынести расчёт DIP-размера из `RememberPlacement` в `WindowPlacement`/`WindowInputHost` и покрыть табличными `DataRow` (как `FitClockSize`), сохранив STA-интеграцию окна в `SettingsWindowTests`.

### Процессные проверки SAVE-04

`SettingsProcessTests.RunScenario` (`:51-172`) уже даёт шаблон: временный `APPDATA`-профиль, `settings.json` в `profile\WinWatch`, реальный `FloatingWatch.exe`, ожидание видимых парных окон `FindClockWindows(pid)` (`:304-352`), проверка, что окно часов и input host совпадают по `GetWindowRect`, изолированный sentinel вне профиля, затем `CloseMainWindow()` и ожидание Exit. Для SAVE-04:

- Запустить с сохранённым валидным нестандартным размером (например, 270 × 114 или уменьшенным не-пресетовым) в изолированном профиле; дождаться окон, проверить **и ширину, и высоту** физического `Rect` относительно масштаба текущего монитора (`GetDpiForWindow`/`WindowPlacement.GetScale`); при 125% — 338 × 142 px для 270 × 114. Не хардкодить DPI машины.
- Передать файл без размера, с одним отсутствующим полем, с нечисловым/нулевым/слишком большим значением: окно должно открыться 180 × 76 DIP, а файл — быть отремонтирован существующим стартовым путём (статус `Valid` после ремонта).
- Второй сценарий «изменение → Exit → запуск» на уровне процесса: либо изменить размер в STA-тесте с реальным `SettingsStore` и закрыть окно (это уже покрывает `SettingsWindowTests`), затем запустить exe на том же профиле и измерить окно; либо заранее записать валидный файл с другим размером. Настоящее изменение через UI во время процесса требует новых действий с модальным окном; существующие процессные тесты этого не делают.
- Проверить отсутствие записи при чистом Exit и то, что после ремонта не осталось временных файлов/бэкапов (`AssertOnlyExpectedFiles`, `:203-219`).
- Для сценария уменьшения на маленьком экране процессный тест в реальной ОС менял бы разрешение; детерминированнее STA-тест с `MonitorProvider` (как `WithClock(..., monitors: () => [small])`): измерить уменьшенный размер, дождаться записи, подменить мониторы на большие, `QueueDisplayUpdate()` и убедиться, что размер не вырос и файл не получил старый большой размер.

## RUN-01: один экземпляр в сеансе пользователя Windows

### Текущая точка запуска

`src/FloatingWatch/App.xaml:1-5`:

```xml
<Application x:Class="FloatingWatch.App"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             StartupUri="MainWindow.xaml"
             ShutdownMode="OnMainWindowClose" />
```

`App.xaml.cs` отсутствует; код запуска — сгенерированный WPF. `MainWindow` в конструкторе вызывает `InitializeComponent`, `WindowPlacement.PlaceInitial`, `CreateSettingsStore()` и `LoadSettings(store)` (`MainWindow.xaml.cs:84-154`), то есть **любое создание `MainWindow` уже читает `settings.json`**. Для D-14/D-15 запрет должен сработать до этого: вторая копия не должна создавать окно, читать или писать настройки, открывать диалоги, активировать первую или печатать сообщения (WinExe не имеет консоли; второй процесс должен просто завершиться с кодом 0).

### Аналог блокировки

`WatcherProcessLock` (`EpisodeStateStore.cs:375-403`) — готовый образец эксклюзивного удержания ресурса на время жизни процесса:

```csharp
public static WatcherProcessLock Acquire(string stateDirectory)
{
    string path = Path.Combine(stateDirectory, "watcher.lock");
    try
    {
        var stream = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        return new WatcherProcessLock(stream);
    }
    catch (IOException exception)
    {
        throw new WatcherAlreadyRunningException($"another watcher holds '{path}': {exception.Message}");
    }
}
```

`Dispose` закрывает `FileStream`; при аварийном завершении ОС освобождает handle. Поведение watcher — второму процессу напечатать `WATCHER ALREADY RUNNING` и выйти с кодом 2 (`Program.cs:36-40`) — **не** подходит для RUN-01: у часов нужен тихий выход с кодом 0. Общий с RUN-01 только механизм «захват до работы, удержание, освобождение ОС». Для часов имя/путь блокировки должно быть привязано к сеансу пользователя Windows (D-15): например, named mutex в session-local пространстве имён (`Local\...`, при необходимости с идентификатором пользователя/сеанса) или файловая блокировка в пути, который включает ID сеанса; иной пользователь/сеанс должен получать собственную блокировку. Это планировочный выбор; репозиторий уже использует `FileShare.None`, но ни одного named mutex в production-коде нет.

Порядок, который нужно получить в `App` (новый `App.xaml.cs` или эквивалентный composition root):

1. Убрать автоматическое создание окна из `StartupUri` либо иначе гарантировать, что `MainWindow.xaml` не создаётся до проверки; в `OnStartup` (или обработчике `Startup`) сначала захватить блокировку.
2. Если блокировка занята — установить `Shutdown(0)`/`Environment.ExitCode = 0` и не создавать окон; никаких сообщений, диалогов, активации первого экземпляра. Никакого `MainWindow`/`SettingsStore` до этого.
3. Если блокировка получена — создать и показать `MainWindow`; объект блокировки хранить в поле `App` и освобождать в `OnExit`/`Dispose` (и в `finally` при ошибке запуска). При штатном `Exit`/закрытии последней копии handle освобождается немедленно; при аварийном завершении — ОС (D-16). После освобождения третий запуск должен работать без задержек и ручного сброса.
4. `ShutdownMode="OnMainWindowClose"` можно сохранить, но при тихом выходе второго экземпляра без окна завершение должно быть явным (`Shutdown(0)`), иначе WPF не завершится по режиму «по закрытию главного окна».

### Изоляция в тестах и сценарии проверки

Для тестов нельзя использовать настоящую блокировку пользователя: иначе тест столкнётся с реально запущенными часами или с другим тестом. `05-CONTEXT.md` прямо требует изолированную учётную область/имя блокировки или временный сеанс. Нужно предусмотреть переопределяемое имя/область (внутренний конструктор для юнит-тестов; для процессных тестов — например, переменная окружения, учитываемая только тестовым процессом, или иной способ, выбранный планировщиком) и проверять, что при обычном запуске ключ всё равно включает сеанс. Процессные тесты уже умеют запускать реальный exe с изолированным `APPDATA` и находить окна по PID (`SettingsProcessTests.cs:86-100,304-352`); весь набор помечен `[assembly: DoNotParallelize]` (`ClockWindowTests.cs:9`), а классы с дочерними процессами — `[DoNotParallelize]`.

Обязательные сценарии (D-17, критерий 5 ROADMAP):

- **Повторный запуск:** первый экземпляр запущен и показывает окна; зафиксировать PID, HWND/границы и байты `settings.json`; запустить второй с тем же ключом. Второй выходит с кодом 0 в пределах таймаута, для его PID нет видимых окон часов/input host, stdout/stderr (если перенаправлены) пусты; первый продолжает работать, его окна и файл побайтно не изменились, первую копию никто не активировал.
- **Одновременный запуск:** стартовать два процесса почти одновременно с одного ключа; ровно один остаётся жив с одной парой окон, второй завершается 0; настройки меняет только победитель. Нужен ограниченный по времени `WaitUntil` и гарантированная очистка процессов в `finally` (как в `SettingsProcessTests`).
- **Отсутствие чтения/записи настроек вторым:** если файл настроек уже существует — байты неизменны; если его нет — второй запуск (при живом первом с другим/пустым профилем) не создаёт `WinWatch`/`settings.json`; можно также на время второго запуска удерживать `settings.json` с `FileShare.None`: второй всё равно должен выйти 0, не пытаясь его открыть.
- **Освобождение после Exit:** после `CloseMainWindow()`/меню Exit первого процесса немедленно запустить следующий экземпляр с тем же ключом — он должен открыть окна и работать. Для аварийного освобождения — завершить первый `Process.Kill()` и сразу запустить новый: блокировка ОС освобождена, ручной сброс не нужен.
- **Область сеанса:** юнит-тест ключа/фабрики имени с подставным идентификатором сеанса/пользователя: одинаковый сеанс → одна блокировка, разные → независимые. Реальный запуск в другом сеансе Windows в автоматических тестах может быть недоступен; это ограничение отметить явно.
- **Юнит-тесты примитива блокировки:** первый `TryAcquire` успешен, второй с тем же ключом — нет; после `Dispose` первого повторный захват успешен; освобождение при исключении/сбое создания окна; отсутствие касания настроек в самом примитиве.

Существующий `WatcherEpisodeStateTests.SecondWatcherOnSameStateDirectoryExitsAndFirstKeepsRunning` (`:278-314`) — хороший образец последовательности «второй завершился кодом X, файлы неизменны, первый жив, после остановки первого новый старт удался», но ожидания кода выхода/текста и изоляция имени другие. Процессные сценарные помощники `WatcherProcessTests`/`WatcherRepairScenario` показывают ограниченные таймауты, `Process.Kill(entireProcessTree: true)` и освобождение ресурсов.

## BENCH-01–03: независимые запуски, изоляция и сбор фактов

### Чего в репозитории нет

Готового harness, скриптов замера, каталога с исходными данными, README и интеграции с учётом токенов нет. В корне нет `scripts/`, CI-конфигурации или другого исполняемого измерителя. `docs/handoffs/01–03/*.md` — ручные отчёты ролей; `.planning/phases/04-*/04-*-SUMMARY.md` — ручные SUMMARY планов; `artifacts/watcher/journal.jsonl` — runtime-журнал watcher (в `.gitignore` каталог `artifacts/`). Всё это можно использовать как **форму/источник событий**, но не как готовый сбор метрик времени и токенов.

Критично: поле `tokens:` во frontmatter SUMMARY этапа 4 — оценка, а не факт. Например, `04-01-SUMMARY.md` пишет «Actual estimate-scale tokens: 19 546 (78 185 added chars / 4 …; plan estimate was 60 000)». D-11/D-12 прямо запрещают оценки и средние вместо фактических метаданных DSH/LLM-рантайма. Эти числа нельзя переносить в отчёт как измеренные токены. В репозитории также нет доказательства доступности фактических счётчиков; `05-CONTEXT.md:105` отмечает, что команды `langwatch` в окружении нет (при этом `AGENTS.md` требует `langwatch ingest context` при смене дерева/ветки — до замеров нужно проверить и учесть это).

### Возможные области и поток данных

| Возможная область (имя не зафиксировано) | Роль | Поток данных | Аналог/образец |
|---|---|---|---|
| Протокол замера: текст задания, одинаковые проверки, правила ревью, окружение, фоновый watcher, порядок запусков | orchestration policy / docs | baseline SHA → описание запуска → выдача задания → контроль одинаковости → завершение | `05-CONTEXT.md` D-05–D-13; `docs/BUILD.md` (процедура); `.planning/research/ARCHITECTURE.md:22-28`; `PITFALLS.md:12-13,21` |
| Изоляция запусков: worktree/ветки/отдельные `APPDATA`-профили/state watcher | orchestration harness / setup | один baseline SHA → отдельные рабочие деревья и ветки → отдельные процессы, профили, журналы; ни один участник второго запуска не видит результаты первого | `docs/handoffs/01/logic.md:9-12` (worktree и сессия роли); `RepairCoordinator`/`docs/WATCHER.md:124-137` (watcher сам создаёт отдельный worktree только для исправления); готового универсального harness нет |
| Сбор фактических токенов и времени: проба, сырые выгрузки DSH/LLM-рантайма | data capture / adapter | сессия/участник/модель → записи об использовании → нормализация без двойного учёта → сумма; события UTC → интервал | в репозитории **аналога нет**; журнал watcher даёт UTC-метки событий, но не токены; `langwatch`/DSH-учёт не интегрированы |
| Журнал оркестратора и исходные данные запусков | evidence / reporting | выдача задания, участники, модели, сессии, ветки/коммиты, проверки, ревью, одобрение, токены → per-run запись и итог | `docs/handoffs/03/logic.md` (задание, SHA, QA, история решений); JSONL-журнал watcher (`docs/WATCHER.md:139-163`); YAML-frontmatter SUMMARY — только формат |
| Правило победителя и отчёт | decision / docs | прошедшие проверки + total tokens + календарный интервал по каждому запуску → автоматический победитель (токены, при равенстве время) → README/handoff | аналога нет; D-08, D-14 этапа 1 (слияние только с явным одобрением пользователя) |

### Что конкретно требуется измерять и где брать факты

- **До выдачи задания** провести пробную запись и подтвердить, что доступны фактические токены **каждой роли**: одиночный агент; в команде — Logic, WPF, Tests; плюс оркестратор, ревью и фоновые исправления. Доступность должна быть подтверждена для моделей/рантайма, которые будут использоваться; не «ожидаемо есть», а записью. Если фактические токены любого участника недоступны — замер останавливается до восстановления учёта (D-11–D-12), неполное сравнение не публикуется как завершённое, автоматический выбор не выполняется, пропуск обозначается явно. В репозитории нет кода, который это делает; источник — внешний DSH/LLM-рантайм, способ выгрузки — решение планировщика.
- **Модели** для каждого участника должны быть сохранены (BENCH-02). Ни в handoff, ни в журнале watcher модели автоматически не фиксируются; это часть протокола/данных.
- **Время** — один календарный интервал от выдачи задания до успешных проверок **и одобрения**, включая паузы, ожидание, ревью и фоновые исправления; при параллельной работе время учитывается один раз как часть интервала (D-10). Нужны минимум две доверенные метки UTC (`startedAt` — выдача задания, `acceptedAt` — успешные проверки + одобрение) и, желательно, журнал событий между ними. В `docs/handoffs/03/logic.md` уже есть датированные записи решений; в watcher-журнале — `at` в UTC ISO 8601 (`docs/WATCHER.md:141,153`). Формат секунд/округления — на усмотрение планировщика, но без подмены отсутствующих данных.
- **Токены** — сумма фактических записей всех участников запуска без двойного учёта: оркестратор, исполнители, ревью, фоновые исправления. Для командного запуска — Logic, WPF, Tests и общие роли; параллельные записи не суммировать дважды; дубликаты одной записи usage исключать по идентификатору/ссылке (D-11–D-13). Сырые записи нужно хранить, чтобы читатель мог проверить сумму, а не только итоговое число.
- **Фоновый watcher.** В обоих режимах он должен быть включён одинаково: одна конфигурация, одно правило одной попытки, правки и токены входят в результат каждого запуска (D-09). В репозитории `watcher.json` (`:1-18`) задаёт `watch: ["src","tests","FloatingWatch.slnx","global.json"]`, `debounceMilliseconds: 1500`, `stateDirectory: "artifacts/watcher"`, `steps: []` (включает синтез restore/build/test с SDK 11.0.100) и **`repair.command: null`** — это режим без попытки исправления. Для замера D-09 нужна одинаковая ненулевая команда исправления в обоих запусках (или явно выбранное одинаковое правило), и её фактические токены должны учитываться. Внешняя команда и её исполнитель — открытая точка планирования: watcher лишь запускает команду и пишет `repair.started/finished`, сам токены не считает. `docs/WATCHER.md:119-137` описывает контракт команды (`FLOATINGWATCH_ROOT`, `FLOATINGWATCH_EPISODE_ID`, `FLOATINGWATCH_REPAIR_BRANCH`, `FLOATINGWATCH_FAILURE_REPORT`, отдельный worktree, ветка `fix/auto-…` только для ревью). Правки watcher не должны попадать в baseline: WR-01–WR-04 исправляются до базового SHA, а в самом сравнении baseline уже включает эти исправления.
- **Базовая линия.** Оба запуска начинаются с одного нового зафиксированного SHA **без SAVE-04** и без RUN-01/README/прочих изменений, после WR-исправлений (D-06). В отчёт и сырые данные записать полный SHA, ветки/worktree каждого запуска, коммиты handoff. Автоматическое правило победителя (D-08): среди прошедших одинаковые проверки — меньшая сумма токенов; при равенстве — меньший календарный интервал; если не прошёл ни один — ничего не интегрировать. Автоматика определяет победителя, но слияние в main — только после явного одобрения пользователя (D-14 этапа 1).

### Изоляция и последовательность

- D-05/D-07: оба замера ведёт оркестратор; одиночный — один свежий агент, командный — Logic, WPF, Tests с отдельными worktree, правилами и handoff; **сначала одиночный, затем командный, последовательно**, без параллельного перекрытия; результаты, решения и журналы первого запуска не передаются участникам второго до завершения обоих. Оркестратор ведёт журнал.
- Рабочие деревья создавать от одного нового baseline SHA, а не от текущего `main` с чужими изменениями. `git worktree list`/`git branch` — способ убедиться, что ветки разные; worktree стоит вне основного дерева (в handoff этапа 1 путь в `~/.codex/worktrees/...`), а состояние/настройки/журналы конкретного запуска — отдельно. Артефакты сборки и `artifacts/` в `.gitignore` (`:18-29`), поэтому рабочее дерево не должно зависеть от неотслеживаемых файлов другого.
- Профиль часов для проверок размера — изолированный `APPDATA` (как в `SettingsProcessTests`), а не реальный `%APPDATA%`; фоновый watcher каждого запуска — со своим состоянием (по умолчанию `<worktree>/artifacts/watcher`; если stateDirectory вне worktree, разделить явно) и без доступа к state/journal другого запуска. Для одинаковых фоновых условий обе конфигурации должны совпадать по всем полям, кроме путей конкретного дерева; фактические значения зафиксировать.
- Пока идут замеры, не менять `main` и не публиковать handoff/журналы первого запуска в общие места, доступные второму. После обоих запусков — свести ветки/документы и зафиксировать, прошли ли проверки и кто победил.
- `README.md`, `docs/**`, `.planning/**` находятся вне `watch`-списка `watcher.json`, но изменения `src/**`, `tests/**`, `FloatingWatch.slnx`, `global.json` в рабочем дереве запуска наблюдаются. Если для протокола/изоляции пишутся скрипты или шаблоны в `src`/`tests`, они становятся наблюдаемыми — планировщику выбрать место (например, `.planning/` или `docs/`), чтобы не влиять на фоновый отклик непредусмотренным образом.

### Форма хранения

Готовой схемы нет; возможны машиночитаемые JSON/JSONL и/или Markdown в tracked-каталоге (например, `.planning/benchmarks/05/` или `docs/benchmarks/05/` — это не зафиксировано). Важно:

- не хранить единственную копию исходных данных в `artifacts/` или `TestResults/`: они в `.gitignore`, и ссылки README после клонирования не откроются. Если источник — `artifacts/watcher/journal.jsonl`, экспортировать/скопировать его в tracked-место и сослаться на исходный SHA;
- в данных каждого запуска явно различить: что измерено, что отсутствует (пропуск/`null`/«не измерено»), а не нули и не оценки; приложить сырые выгрузки, из которых получена сумма; связать всё с baseline SHA, ветками, handoff, моделями и сессиями;
- `docs/handoffs/NN/role.md` — образец человеческого handoff с SHA, QA и историей решений; для этапа 5 имена/разбиение handoff не зафиксированы, а `docs/handoffs/04` не создавался (этап 4 шёл с исключением D-04). Планировщику выбрать, где лежат handoff запусков, не перезаписывая прежние.

## README.md и документация

`README.md` в корне отсутствует. Требование BENCH-03 и критерий 4 ROADMAP: README со схемой команды, ссылками на handoff и исходные данные, методикой, фактическим временем и токенами обоих запусков и ограничениями выводов по одной задаче. Пропуски измерений обозначать явно; оценки их не заменяют. Также README должен позволить проверить восстановление размера и один экземпляр (цель этапа), а также ссылаться на сборку/проверку.

Ближайшие образцы стиля и структуры:

- `docs/BUILD.md:9-18` — команды сборки/тестов; `:47-73` — раздел «Фактические результаты» и ручные проверки с чекбоксами; документ на русском, с явным разделением процедуры и фактов.
- `docs/WATCHER.md:199-226` — «Фактические результаты этапа 04»: SHA/снимок, SDK, таблица фактических команд и результатов, ограничения ручной проверки.
- `docs/handoffs/03/logic.md:5-30` — задание и версия (кандидат/SHA/ветка/worktree/сессия), ревью, QA с командами и числом тестов, история решений с временем и явным решением пользователя.
- `.planning/STATE.md` и `.planning/research/PITFALLS.md:12-13,21` — методические ограничения (один интервал, двойной учёт, изоляция, пропуски).

Структура README (предложение, не жёсткое требование): что это за проект и как собрать/запустить (ссылки на `docs/BUILD.md`); схема команды/ролей; задание и baseline SHA; по каждому запуску — ветка/коммит/handoff, модели, фактические токены и время, прохождение проверок; фоновый watcher; правило определения победителя и его результат; ограничения одной задачи; ссылки на сырые данные. Числа брать только из сохранённых исходных данных после обоих замеров; до их появления в README должны стоять явные «не измерено/ожидает», а не оценочные значения. В README не смешивать затраты на реализацию RUN-01/SAVE-04-интеграцию с замерами SAVE-04: RUN-01 вне сравнения (D-17).

`docs/BUILD.md` и `docs/WATCHER.md`, вероятно, потребуют актуализации после WR-исправлений (WR-01 меняет порядок lock/state, WR-04 — единицы лимитов; в `docs/WATCHER.md:106,189` указаны старые детали) и после RUN-01/SAVE-04 (ручные сценарии). Это документационные правки по факту изменений, а не часть baseline-сравнения. `watcher.json` и `docs/WATCHER.md` на момент картирования отражают поведение до WR-исправлений.

## Сводка по тестам и сборке

### Существующая инфраструктура тестов

- Один тестовый проект `tests/FloatingWatch.Tests/FloatingWatch.Tests.csproj` (MSTest.Sdk/4.5.3, `net11.0-windows`, `UseWPF`, ссылки на Core, WPF и Watcher). `FloatingWatch.csproj:10-13` и `FloatingWatch.Watcher.csproj:9-11` уже имеют `InternalsVisibleTo` для `FloatingWatch.Tests` — новые внутренние классы блокировки/размера доступны тестам без новых проектов.
- В `ClockWindowTests.cs:9` стоит `[assembly: DoNotParallelize]`; классы с процессами дополнительно помечены `[DoNotParallelize]`. WPF-тесты используют `[STATestMethod]`, чистая логика — `[TestMethod]`/`[DataRow]`.
- Временные файлы — только во временных каталогах: `TemporarySettingsProfile` (`SettingsStoreTests.cs:11-20`), `TemporaryTree` в `WatcherChangeDetectionTests.cs`, сценарные `%TEMP%`-каталоги процессов. Изоляция `APPDATA` и проверка, что путь не совпадает с реальным профилем, — в `SettingsProcessTests.cs:54-100`.
- `SettingsWindowTests` имеет `RecordingStore` (`:1107-1144`) для задержки/ошибки записи, `WithClock` (`:1293-1328`) для STA-окна с реальным или подставным хранилищем, `WaitForSave` (`:1090-1105`), `AssertClockSize` (`:1198-1245`) для физических размеров и масштаба; это основа для новых тестов SAVE-04 без реального изменения экранов.
- `WindowPlacementTests` покрывает чистую геометрию `FitClockSize`, `RestorePlacement`, `ClampToWorkArea`, `CapturePlacement`, `AtPointer`; сюда добавлять табличные проверки уменьшенного DIP/пиксельного результата.
- `WatcherEpisodeStateTests.cs:278-314` — шаблон процессного теста второго экземпляра; `SettingsProcessTests.cs:304-352` — шаблон поиска пары окон часов по PID и сравнения `GetWindowRect`.

### Новые/изменяемые проверки по требованиям

| Требование | Где и что добавить |
|---|---|
| SAVE-04 | `SettingsStoreTests`: схема, границы 1–4096, парная валидность, сброс обеих размерностей, сохранение соседей, старый файл → ремонт. `SettingsWindowTests`: восстановление при старте (DIP→px), пресет/не-пресет, сохранение после закрытия Settings/перемещения/Exit, уменьшение под маленькую рабочую область и отсутствие роста на большой, merge после `Unavailable`/reload. `WindowPlacementTests`: пропорциональный fit/нормировка DIP. `SettingsProcessTests`: реальный exe после Exit/повторного запуска при том же DPI, невалидный размер → 180 × 76, файл отремонтирован. |
| RUN-01 | Новый юнит-тест примитива блокировки (повторный захват, освобождение, разные области/сеансы); процессные тесты повторного и одновременного запуска, кода 0, отсутствия окон/сообщений у второго, неизменности окон/настроек первого, запуска после Exit и после принудительного завершения. Изолированное имя/область блокировки для тестов. |
| BENCH-01–03 | Автотесты не обязательны для ручного замера; если появится код harness/валидации данных, его стоит покрыть тестами. Проверка — README и сохранённые исходные данные, а не MSTest. |
| WR-01–WR-04 | Регрессионные тесты в существующих watcher-тестах (см. таблицу WR), плюс правка `CorruptStateFailsClosedWithoutRunningCommands` под новый порядок lock → state. |

### Сборка и среда

- `global.json:1-9` жёстко закрепляет SDK `11.0.100` (`rollForward: disable`) и `Microsoft.Testing.Platform`. В этом окружении `dotnet` из `Program Files` имеет другую версию; рабочий исполняемый файл — `C:\Users\User\.dotnet-sdk-11.0.100\dotnet.exe` (или `$env:PATH = "C:\Users\User\.dotnet-sdk-11.0.100;$env:PATH"`), как описано в `docs/WATCHER.md:11-22` и `05-CONTEXT.md`. Для проверочных команд использовать именно его.
- Штатная процедура (`docs/BUILD.md:11-18`, `docs/WATCHER.md:13-22`):

```powershell
dotnet --version                       # 11.0.100
dotnet restore FloatingWatch.slnx --locked-mode --source https://api.nuget.org/v3/index.json
dotnet build FloatingWatch.slnx --no-restore -warnaserror
dotnet test --solution FloatingWatch.slnx --no-build --no-restore --output Detailed
```

- На этапе 4 в чистом прогоне: restore 0, build 0 предупреждений/ошибок, **150 тестов, 0 failed, 0 skipped**, длительность около 2 мин 33 с (`docs/WATCHER.md:199-210`). С добавлением тестов SAVE-04/RUN-01/WR общее число вырастет; в отчёт писать фактическое. Во время картирования прогон не выполнялся.
- Новых пакетов и проектов для этапа 5 не требуется: SDK-style проекты включают новые `.cs` автоматически; `App.xaml.cs` будет включён в `FloatingWatch.csproj` без правки csproj; тестовый проект уже ссылается на WPF/Core/Watcher. `global.json`, `FloatingWatch.slnx` и `packages.lock.json` менять не нужно, если не появится отдельный проект. Существующий `InternalsVisibleTo` достаточен.
- `artifacts/`, `bin/`, `obj/`, `TestResults/` в `.gitignore`: итоговые исходные данные замеров и handoff должны лежать в отслеживаемом месте; журнал watcher по умолчанию — в `artifacts/watcher/journal.jsonl` — при использовании в отчёте нужно сохранить/экспортировать в tracked-каталог.

## Открытые точки планирования (не выдумывать как факты)

1. Имена и вложенность полей размера в JSON, тип в `WatchSettings`, семантика дробных DIP и нормировка уменьшенного размера, отображение не-пресетового размера в `SizeControl`.
2. Способ тихого выхода второго экземпляра: named mutex против файловой блокировки, точная привязка к сеансу/пользователю, контракт переопределения для тестов.
3. Фактический источник токенов DSH/LLM-рантайма и способ выгрузки для всех ролей; результат пробы до задания. Без него замер блокируется, а не заменяется оценкой.
4. Исполнитель и конфигурация внешней команды исправления watcher для D-09 (сейчас `repair.command: null`), учёт его токенов и времени; одинаковая конфигурация в обоих режимах.
5. Место, формат и схема raw-данных и handoff этапа 5; как оркестратор хранит журнал и обеспечивает нераскрытие первого запуска до завершения второго.
6. Точные команды/скрипты harness для создания worktree, подготовки изолированных профилей и `APPDATA`, запуска watcher, выгрузки usage. Ни одного существующего аналога в репозитории нет.

*Составлено по состоянию репозитория на 2026-12-22. Исходный код и тесты не изменялись; создан только этот файл.*
