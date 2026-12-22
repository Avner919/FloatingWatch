# Handoff роли Logic — SAVE-04 (team, этап 05)

## Идентификация

- **Роль:** Logic.
- **Базовый SHA:** `7561498e4134009d13859b0580a8a2e5a143af20` (`bench-05-base`).
- **Ветка:** `bench/05-team-logic`.
- **Рабочее дерево:** `C:\Users\User\AppData\Local\Temp\fw05-benchmark\runs\team\work\logic`.
- **Коммит с кодом Core и тестами Logic:** `a3c5f1138fd6476167dd70a95ad9e56f441d6c48`
  (`feat(core): persist and strictly validate widthDip/heightDip size`).
- **Коммит с этим handoff:** HEAD ветки `bench/05-team-logic` (отдельный коммит сразу после
  `a3c5f1138fd6476167dd70a95ad9e56f441d6c48`); его полный SHA передан оркестратору в финальном
  ответе и определяется командой `git rev-parse HEAD` / `git log -1 -- docs/benchmarks/05/team/handoffs/logic.md`.
  Вписать SHA самого коммита handoff в его содержимое невозможно без изменения SHA.
- **Время UTC составления handoff:** `2026-12-22T16:32:31.698Z` (окончательные результаты
  тестового прогона получены в `2026-12-22T16:32:16.598Z`).

## Изменённые файлы (коммит `a3c5f1138fd6476167dd70a95ad9e56f441d6c48`)

| Файл | Изменение |
|---|---|
| `src/FloatingWatch.Core/WatchSettings.cs` | модель: trailing-поля `WidthDip`/`HeightDip`, константы размера, `IsValidSize` |
| `src/FloatingWatch.Core/SettingsStore.cs` | строгий разбор пары `widthDip`/`heightDip`, парный сброс к 180×76, запись в корень полной схемы, отказ записи невалидной пары |
| `tests/FloatingWatch.Tests/LogicSettingsSizeContractTests.cs` | новый отдельный файл тестов Core (51 тест-кейс с учётом DataRow), владелец — Logic |

В коммите handoff добавлен только `docs/benchmarks/05/team/handoffs/logic.md`.

Другие файлы не изменялись: WPF, watcher, существующие общие тестовые файлы, `global.json`,
пакеты/`packages.lock.json`, протокол, `.planning`, README, RUN-01, IN-01 не затронуты. Главное
дерево, `main`, интеграционное дерево, чужие worktree и данные замеров не читались и не менялись;
собственный watcher не запускался, `.bench-watcher.json` в моём дереве отсутствует и не менялся.

## Контракт Core (точный, для WPF и Tests)

### 1. `WatchSettings` — `src/FloatingWatch.Core/WatchSettings.cs`

```csharp
public sealed record WatchSettings(
    string Theme,
    int DigitOpacity,
    string TimeFormat,
    bool AlwaysOnTop,
    SettingsPlacement Placement,
    double WidthDip = WatchSettings.DefaultWidthDip,
    double HeightDip = WatchSettings.DefaultHeightDip)
{
    public const double DefaultWidthDip = 180;
    public const double DefaultHeightDip = 76;
    public const double MinimumDip = 1;
    public const double MaximumDip = 4096;

    public static WatchSettings Default { get; } // WidthDip = 180, HeightDip = 76

    public static bool IsValidSize(double widthDip, double heightDip);
}
```

- `WidthDip`, `HeightDip` — публичные `double`-свойства позиционной записи (чтение + `init`,
  поддержка `with { WidthDip = ..., HeightDip = ... }`), единица — DIP. Имена точно как в протоколе.
- Старые вызовы `new WatchSettings(Theme, DigitOpacity, TimeFormat, AlwaysOnTop, Placement)`
  продолжают компилироваться и означают размер **180×76** благодаря trailing-дефолтам. Это
  совместимость сигнатуры, а не разрешение WPF пересобирать снимок 5-аргументным конструктором:
  такой вызов молча подставит 180×76. Для снимка используйте `with` или все 7 аргументов.
- `WatchSettings.Default` имеет `WidthDip == 180`, `HeightDip == 76` и равен 5-аргументной
  конструкции с пустым `SettingsPlacement`.
- Равенство и хэш записи теперь включают обе размерности. На это опираются
  `SettingsSaveCoordinator` (`snapshot == _baseline`) и тесты.
- `IsValidSize(widthDip, heightDip)` истинно ⇔ оба значения — конечные `double` (`double.IsFinite`)
  и каждое лежит в `[1, 4096]` включительно. Дробные значения допустимы.
- Сам record-конструктор не бросает исключений за диапазон (это data-модель). Инвариант пары
  обеспечивают `SettingsStore.Load` и `SettingsStore.SaveAsync`; невалидную пару можно создать
  только явным программированием, и сохранить её нельзя.

### 2. JSON-схема `%APPDATA%\WinWatch\settings.json`

`SettingsStore.SaveAsync` пишет корневой объект с полным набором ровно из 7 ключей:

`theme`, `digitOpacity`, `timeFormat`, `alwaysOnTop`, `widthDip`, `heightDip`, `placement`

- `widthDip` и `heightDip` — **два JSON-числа в корне**, CLR-тип `double`, DIP. Других полей
  размера нет ни в корне, ни в `placement`.
- Индекс пресета, физические пиксели, `bounds` и т. п. не сохраняются.
- `placement` сохраняет прежние 7 ключей: `monitorId`, `horizontalEdge`, `verticalEdge`,
  `horizontalOffsetDip`, `verticalOffsetDip`, `anchorX`, `anchorY`.
- Целые `double` сериализуются как JSON-числа без обязательной дробной точки (`180`, а не `180.0`);
  дробные DIP записываются в кратчайшем round-trip представлении `double` и при повторном чтении
  не округляются к пресетам (проверены, например, `233.25×97.5` и `163.93939393939394×69.230000000000004`).
- Неизвестные ключи (включая старые `width`, `height`, `sizeIndex`, `preset`, `pixelWidth`,
  `pixelHeight`, `bounds`, `size`, `extra`, а также `pixelX`/`pixelY`/`sizeIndex` в `placement`)
  игнорируются при чтении и не пишутся при сохранении. Совместимость старых имён как размера
  **не** поддерживается: старый файл без `widthDip`/`heightDip` требует ремонта.

### 3. Разбор и ремонт — `SettingsStore.Load`

- Пара валидна ⇔ **оба** корневых свойства `widthDip` и `heightDip` присутствуют (имена
  регистрозависимы, `ReadFields` использует `StringComparer.Ordinal`), оба имеют
  `JsonValueKind.Number`, успешно читаются как `double`, конечны и входят в `[1, 4096]`.
- Если хотя бы одно поле отсутствует, не число (`"300"`, `null`, `true`, массив, объект) или
  неверно (`0`, отрицательное, `< 1`, `> 4096`, переполнение/недостача) — **обе** размерности
  сбрасываются к `180` и `76`. Валидная ширина при невалидной высоте (и наоборот) не сохраняется.
- Переполняющее JSON-число (`1e400`, также `1e309` и т. п.) считается невалидным, наружу
  исключение не выходит. `1e-400` даёт ноль/недостачу и тоже невалидно. Токены `NaN`/`Infinity`
  не являются допустимым JSON: документ не разбирается целиком и даёт `WatchSettings.Default`.
- Если размер невалиден, но остальные поля валидны — они сохраняются как раньше, статус
  `RepairRequired`, размер в результате `180×76` (в том числе `Placement`).
- Если пара размера валидна, а ремонт нужен из-за другого поля — валидная пара **сохраняется**
  без сброса, статус `RepairRequired` (проверено тестом `ValidSizeSurvivesRepairRequiredByAnotherField`).
- Невалидный JSON, пустой файл, не-объект в корне (`[]`, `null`, `42`) → `RepairRequired` и
  полный `WatchSettings.Default` (180×76 и дефолты остальных полей).
- `Load` **файл не пишет**. Ремонт выполняет существующий стартовый путь WPF:
  `UpdateDisplay` при первом размещении с `_readStatus` `Missing`/`RepairRequired` вызывает
  `RequestSave()`, а `SaveAsync(loaded.Settings)` записывает полную схему. Core-уровень проверен:
  `Load` невалидного размера → `RepairRequired` + исправленный снимок; `SaveAsync(loaded.Settings)`
  → 7 корневых ключей, `widthDip=180`, `heightDip=76`, валидные соседи сохранены; повторный
  `Load` → `Valid`, исходные байты до записи не изменены.
- Статусы: `Missing` — файла/каталога нет, `Settings = WatchSettings.Default`; `Valid` — все поля
  валидны; `RepairRequired` — файл прочитан, но есть невалидные/отсутствующие поля; `Unavailable`
  — `IOException`/`UnauthorizedAccessException` при открытии/чтении, `Settings = WatchSettings.Default`.
- Прежнее поведение парсера для остальных полей (opacity, theme, placement, последнее значение при
  дубликате JSON-ключа) не изменялось.

### 4. Запись — `SettingsStore.SaveAsync`

- Перед доступом к файлу синхронно проверяет `WatchSettings.IsValidSize(settings.WidthDip, settings.HeightDip)`.
  Для невалидной пары (включая `NaN`, `±Infinity`, `<1`, `>4096`) **синхронно** бросает
  `ArgumentOutOfRangeException` (имя параметра `settings`) ещё до возврата `Task`; файл не
  открывается, отсутствующий файл не создаётся, существующие байты не меняются. Для валидной
  пары поведение асинхронное, как раньше.
- Если store в состоянии `Unavailable`, `SaveAsync` (как и раньше) после `await` бросает
  `IOException`; записать размер по умолчанию поверх недоступного файла нельзя. После успешного
  `Load` запись снова разрешена и идёт обычным путём.
- Валидная запись: полная схема выше, атомарный временный файл рядом, `Flush(true)`, `File.Replace`
  (или `File.Move(overwrite:false)` при первом создании), удаление временного файла при сбое,
  коллизия первого создания → `Unavailable` и `IOException` — существующая логика без изменений.
- Размер входит в тот же `WatchSettings`-снимок и то же сравнение/сохранение, отдельного файла
  или отдельного API для размера нет.

## Что нужно от WPF (конкретные запросы; Core-файлы не редактировать)

1. **Старт.** После `Load` инициализировать DIP-размер сеанса из `loaded.Settings.WidthDip/HeightDip`
   (для `Valid` — сохранённая пара; для `Missing`/`RepairRequired`/`Unavailable` контракт уже даёт
   180×76). Не оставлять `_sessionSize` жёстко `(180, 76)` до первого сохранения — иначе
   перемещение/закрытие/Exit перезапишет восстановленный размер.
2. **Пресеты и `SizeControl`.** Стартовый пресет 180×76; пресеты 180×76, 270×114, 360×152 и
   «применять сразу» сохранить. Индекс пресета — только производное от точного совпадения пары
   (`WidthDip == preset.Width && HeightDip == preset.Height`); для не-пресетовой пары
   `ClockSizeIndex = -1`, `SizeControl.SelectedIndex = -1` (ничего не выбрано, без ложного
   выбора и без сброса размера). `SizeControl.SelectedIndex` выставлять до подписки на
   `SelectionChanged`, как сейчас, чтобы инициализация не вызывала `SetClockSize`. Валидный
   не-пресетовый размер не округлять.
3. **Снимок и merge.** Добавить признак изменения размера (например `Changes.Size = 32`) и
   включить его в `_dialogChanges`/`_unsaved`. `CommitPreferences` должен собирать `live` с
   текущими `_sessionSize.Width/Height` (через `with` или 7 аргументов), а `Merge` — выбирать
   **пару** `(local.WidthDip, local.HeightDip)` при установленном Size-флаге, иначе пару из
   `disk`; никогда не смешивать ширину одного источника с высотой другого. Убрать пересборку
   снимка 5-аргументным `new WatchSettings(...)` (она сбросит размер к 180×76).
4. **Fit (D-03).** Пропорциональное уменьшение существующей логикой `RememberPlacement`.
   Уменьшенный `_sessionSize` становится текущим размером сеанса и должен попасть в снимок:
   при изменении размера ставить Size-флаг, обновлять `_committed`, при необходимости
   пересчитывать `ClockSizeIndex`, и запрашивать сохранение даже если `Placement` не изменился.
   Это важно и на первом проходе валидно загруженных настроек (`first == true`, `_readStatus == Valid`):
   текущее условие `RequestSave` в `UpdateDisplay` сохраняет только при изменении placement —
   его нужно расширить на изменение размера. На большем экране размер не увеличивать: старт всегда
   от сохранённой пары, fit только уменьшает. Результат fit должен оставаться конечным в `[1, 4096]`,
   иначе `SaveAsync` синхронно бросит `ArgumentOutOfRangeException`.
5. **Сохранение при закрытии Settings, перемещении и Exit.** Эти пути уже вызывают
   `RequestSave`/`FlushForExitAsync`; Size-флаг должен входить в `_unsaved != Changes.None` и в
   условие сохранения при Exit. Чистый Exit без изменений: снимок равен `_baseline` (равенство
   записи включает размер), `SettingsSaveCoordinator` не вызывает `SaveAsync`, файл не переписывается.
   Убедиться, что fit/инициализация не выставляют Size-флаг без фактического изменения пары.
6. **Unavailable и reload.** `Load` при `Unavailable` возвращает fallback `WatchSettings.Default`
   (180×76); использовать его для показа можно, но **не** помечать Size как локальное изменение
   только из-за этого fallback. Пока store недоступен, `SaveAsync` бросает `IOException` — WPF
   `SettingsSaveCoordinator` не должен считать размер по умолчанию записанным. После успешного
   reload `Merge(CompletePlacement(disk), local, _unsaved)` должен при отсутствии Size-флага
   взять пару с диска, затем обновить `_sessionSize`/`ClockSizeIndex` и перезапустить
   `UpdateDisplay`/fit; если пользователь явно менял размер, пока файл был недоступен, Size-флаг
   сохраняет его локальный выбор. Итог: после reload сливается корректная пара, fit применяется
   к рабочей области, сохранение идёт обычным путём.
7. **Проверки WPF/Tests.** Обязательные наблюдаемые сценарии (Exit+повторный запуск при том же
   DPI; отсутствие/невалидность любого поля → 180×76 и ремонт файла; fit под маленькую рабочую
   область сохраняется и не растёт на большом экране; сохранение при закрытии Settings,
   перемещении, Exit; чистый Exit не переписывает файл; Unavailable + reload; пресеты и
   не-пресетовый размер без ложного выбора) проверяются тестами роли Tests и приёмкой
   оркестратора. Logic проверяет только Core-границу.

## Что нужно от Tests

- Обновить существующие общие тесты, которые кодируют старую 5-ключевую схему без размера
  (`SettingsStoreTests`, `SettingsProcessTests`, фикстуры `ValidJson`, `Preferences`, `Defaults`,
  `AssertSchema`, `ExpectedRootKeys`, ожидания процесса/WPF). На моей ветке они не редактировались.
- Новый файл `tests/FloatingWatch.Tests/LogicSettingsSizeContractTests.cs` — собственность Logic;
  не перезаписывать и не удалять при интеграции.
- Покрыть WPF/процессные сценарии SAVE-04 из протокола (D-03/D-04 и список выше); Core-тесты
  Logic покрывают только JSON-границу и файловые инварианты.

## Выполненные команды и фактические результаты

Все команды — из корня моего worktree, pinned SDK `C:\Users\User\.dotnet-sdk-11.0.100\dotnet.exe`.
Прошлые (базовые) результаты протокола не использовались.

### `langwatch ingest context`

- `Get-Command langwatch -ErrorAction SilentlyContinue` → команда не найдена.
- Попытка `& langwatch ingest context` → `CommandNotFoundException`: «The term 'langwatch' is not
  recognized as the name of a cmdlet, function, script file, or operable program», код выхода
  отсутствует (PowerShell не запустил процесс). Учёт не выполнен; записано как требуемый факт.

### Сборка и тесты

| Команда | Код | Фактический результат |
|---|---|---|
| `dotnet --version` | 0 | `11.0.100` |
| `dotnet restore FloatingWatch.slnx --locked-mode --source https://api.nuget.org/v3/index.json` | 0 | восстановлены 4 проекта (Core, WPF, Watcher, Tests) |
| `dotnet build FloatingWatch.slnx --no-restore -warnaserror` (после изменений, HEAD `a3c5f11…`) | 0 | Build succeeded; 0 Warning(s), 0 Error(s); 0.99 s (повторная сборка; первая полная после изменений — 3.15 s, тоже 0/0) |
| `dotnet test --project tests/FloatingWatch.Tests/FloatingWatch.Tests.csproj --no-build --no-restore --output Detailed --filter "FullyQualifiedName~LogicSettingsSizeContractTests"` | 0 | **total: 51, failed: 0, succeeded: 51, skipped: 0**, duration 1s 764ms |
| `dotnet test --solution FloatingWatch.slnx --no-build --no-restore --output Detailed` (HEAD `a3c5f11…`, после всех изменений кода/тестов) | **2** | **total: 208, failed: 10, succeeded: 198, skipped: 0**, duration 3m 05s 729ms; UTC 16:29:09.681 → 16:32:16.598 |

Полный прогон **не зелёный** на изолированной ветке Logic: 10 падений — это существующие общие
тесты других ролей, которые ожидают старую схему без размера и ещё не обновлены в моём дереве
(их владелец — Tests; WPF-код в моём дереве базовый и размер не применяет/не сохраняет):

1. `SettingsProcessTests.BuiltClockStartsAndRepairsSettingsInChildProfile` — ожидает старый набор
   корневых ключей.
2. `SettingsStoreTests.MissingFileOrDirectoryReturnsDefaultsAndAllowsFirstCreation (False)`.
3. `SettingsStoreTests.MissingFileOrDirectoryReturnsDefaultsAndAllowsFirstCreation (True)`.
4. `SettingsStoreTests.OpacityChecksRangeBeforeRoundingHalfUp ("20",20,Valid)`.
5. `SettingsStoreTests.OpacityChecksRangeBeforeRoundingHalfUp ("35",35,Valid)`.
6. `SettingsStoreTests.OpacityChecksRangeBeforeRoundingHalfUp ("100",100,Valid)`.
7. `SettingsStoreTests.UnknownPropertiesAndSizeAreExcludedFromSavedSchema` — фиксирует прежнее
   правило «размера нет в схеме».
8. `SettingsStoreTests.LockedFileIsUnavailableAndCanBeReadAfterRelease`.
9. `SettingsStoreTests.FirstCreationCollisionPreservesOtherWriterUntilReload`.
10. `SettingsStoreTests.FailureBeforeReplacePreservesBytesCleansTemporaryFileAndAllowsRetry`.

Для строк 2–6, 8–10 причина — `ValidJson` без `widthDip`/`heightDip`: теперь это
`RepairRequired` с 180×76 вместо `Valid`, как и требует D-02; `AssertSchema` в строках 2–3 также
ждёт 5 ключей. Других падений нет; все 51 Core-теста Logic входят в `succeeded: 198`.

Логи прогонов (вне worktree): `C:\Users\User\AppData\Local\Temp\fw05-logic-build-2.log`,
`C:\Users\User\AppData\Local\Temp\fw05-logic-tests-targeted-2.log`,
`C:\Users\User\AppData\Local\Temp\fw05-logic-fulltests-2.log`.

### Чистота дерева

- До коммита handoff: коммит `a3c5f1138fd6476167dd70a95ad9e56f441d6c48` содержит только три файла
  выше; `git status --short` показывает лишь новый файл handoff.
- После коммита handoff рабочее дерево проверено: `git status --short` пуст (неотслеживаемых и
  изменённых файлов нет; bin/obj игнорируются). Ветка `bench/05-team-logic`, HEAD — коммит handoff.

## Открытые вопросы, риски и пробелы

- **Полный зелёный прогон не подтверждён Logic.** Он требует интеграции обновлённых WPF и Tests;
  на моей ветке 10 падений выше ожидаемы и честно не засчитаны. После интеграции оркестратор
  должен выполнить полный набор заново; я его не объявляю пройденным.
- **WPF-обязанности из раздела выше** (инициализация `_sessionSize`, Size-флаг в merge/снимке,
  сохранение результата fit даже при неизменившемся placement, `-1` для не-пресета, отсутствие
  ложного Size-флага при `Unavailable`) ещё не реализованы в моём дереве — это зона WPF.
  Без них зелёные Core-тесты не закрывают D-03/D-04 и наблюдаемые сценарии.
- **Fit ниже 1 DIP.** Протокол не задаёт поведение, если пропорциональный fit в патологической
  рабочей области даст размер < 1 DIP. Core отклонит такую пару (`ArgumentOutOfRangeException`),
  чтобы не записать невалидный файл; WPF должен учитывать это ограничение. На реальных
  конфигурациях из протокола (рабочие области 2048×1104 и 1536×912, 96 DPI) такого не возникает.
- **Дубликаты JSON-ключей.** Как и для остальных полей в базовом `SettingsStore`, при дубликате
  ключа `widthDip`/`heightDip` действует «последнее значение побеждает»; отдельного запрета
  дубликатов D-01/D-02 не требуют. Отмечено как унаследованная особенность, не менялось.
- **SHA коммита handoff** не может быть вписан внутрь самого файла (меняет SHA); полный HEAD
  передан оркестратору в финальном ответе.
- Известных вопросов к контракту Core у Tests нет: их сообщение подтвердило совпадение
  (trailing-дефолты, 7 корневых ключей, парный сброс, `1e400` без исключения). WPF получил
  точные имена/типы и список обязанностей; ждёт его реализации.
