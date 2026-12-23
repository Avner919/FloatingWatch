# FloatingWatch

FloatingWatch — цифровые часы для рабочего стола Windows 11: прозрачное окно без рамки с местным временем, которое можно переместить мышью и оформить без перезапуска. Вторая цель проекта — на одной задаче (SAVE-04) измерить календарное время и фактический расход токенов одного агента и команды из трёх агентов.

## 1. Проект, сборка, тесты и запуск

- `src/FloatingWatch.Core/` — логика: время ([ClockTime.cs](src/FloatingWatch.Core/ClockTime.cs)), модель настроек ([WatchSettings.cs](src/FloatingWatch.Core/WatchSettings.cs)) и строгое чтение/запись `%APPDATA%\WinWatch\settings.json` ([SettingsStore.cs](src/FloatingWatch.Core/SettingsStore.cs)).
- `src/FloatingWatch/` — интерфейс WPF: окно часов, настройки, размещение и размер ([MainWindow.xaml.cs](src/FloatingWatch/MainWindow.xaml.cs)), запуск и единственный экземпляр ([App.xaml.cs](src/FloatingWatch/App.xaml.cs), [SingleInstanceLock.cs](src/FloatingWatch/SingleInstanceLock.cs)).
- `tests/FloatingWatch.Tests/` — тесты MSTest для логики, WPF, процессов, watcher и SingleInstance.
- `src/FloatingWatch.Watcher/` — фоновый watcher; его контракт описан в [docs/WATCHER.md](docs/WATCHER.md).
- `docs/` — процедуры и доказательства: [docs/BUILD.md](docs/BUILD.md) (сборка, ручные проверки, фактические результаты RUN-01), [docs/WATCHER.md](docs/WATCHER.md), [docs/benchmarks/05/](docs/benchmarks/05/) (протокол, предполётная проверка, сравнение, данные и handoff обоих запусков).

SDK закреплён в [global.json](global.json): `11.0.100`, `rollForward: disable`. Из корня снимка последовательно выполните:

```powershell
dotnet --version
dotnet restore FloatingWatch.slnx --locked-mode --source https://api.nuget.org/v3/index.json
dotnet build FloatingWatch.slnx --no-restore -warnaserror
dotnet test --solution FloatingWatch.slnx --no-build --no-restore --output Detailed
dotnet publish src/FloatingWatch/FloatingWatch.csproj -c Release --no-restore -o .artifacts/publish
```

Ожидается `dotnet --version` → `11.0.100`; после каждой команды проверяйте код выхода. Полный тест выполняется последовательно; в подробном отчёте не должно быть `failed` и `skipped`. Публикация создаёт `.artifacts\publish\FloatingWatch.exe`. Запуск для разработки: `dotnet run --project src/FloatingWatch/FloatingWatch.csproj --no-build`; после публикации запускайте `.artifacts\publish\FloatingWatch.exe`.

Для ручных и процессных проверок используйте временный `APPDATA`, чтобы не менять профиль пользователя: настройки читаются из `%APPDATA%\WinWatch\settings.json`. Процедура, ограничения и подготовка снимка описаны в [docs/BUILD.md](docs/BUILD.md). Публикация и запуск watcher (`artifacts\watcher\host\FloatingWatch.Watcher.exe watch --config watcher.json`) — там же и в [docs/WATCHER.md](docs/WATCHER.md); запущенный exe нельзя перезаписать, поэтому watcher публикуется в отдельный каталог.

## 2. Восстановление размера (SAVE-04)

Фактическое поведение, реализованное и проверенное в обоих запусках (решения D-01–D-04 из [05-CONTEXT.md](.planning/milestones/v1.0-phases/05-vosstanovlenie-razmera-i-sravnenie-zapuskov/05-CONTEXT.md) и общее задание [protocol.md](docs/benchmarks/05/protocol.md)):

- **Хранение (D-01).** В корне `%APPDATA%\WinWatch\settings.json` сохраняются ровно два числовых поля DIP — `widthDip` и `heightDip`. Индекс пресета и физические пиксели не сохраняются. Полная схема содержит 7 корневых ключей: `theme`, `digitOpacity`, `timeFormat`, `alwaysOnTop`, `placement`, `widthDip`, `heightDip`.
- **Валидность и ремонт (D-02).** Валидна только пара конечных чисел в диапазоне 1–4096 DIP включительно; дробные DIP допустимы. Если хотя бы одно поле отсутствует или неверно, текущий сеанс стартует со стандартного размера 180×76 DIP, оба поля размера сбрасываются, остальные валидные поля сохраняются, а файл исправляется существующим стартовым путём сохранения полной схемы. `SettingsStore.Load()` возвращает `RepairRequired` и сам файл не переписывает; запись выполняет стартовый путь сохранения (`SaveAsync`).
- **Уменьшение под рабочую область (D-03).** Если сохранённый размер не помещается в доступную рабочую область с учётом запаса под Settings, он пропорционально уменьшается существующей логикой fit. Уменьшенный размер сохраняется как текущий размер сеанса; на большем экране часы сами не растут; стартовый пресет остаётся 180×76 DIP. Для экстремальных валидных пар (1×4096 и 4096×1) минимальная сторона после fit ограничивается 1 DIP, поэтому у самой границы уменьшение не строго пропорционально; это одобренный остаточный случай, а сохранённая пара остаётся валидной.
- **Пресеты, общий снимок и сохранение (D-04).** Пресеты 180×76, 270×114 и 360×152 сохранены и применяются сразу. Размер входит в тот же общий снимок, merge и очередь записи, что тема, непрозрачность, формат, Topmost и позиция, и сохраняется при закрытии Settings, перемещении и Exit. Новый элемент управления для сброса размера не добавлялся. Валидный не-пресетовый размер восстанавливается без округления к пресету; `SizeControl` не показывает ложный пресет (`SelectedIndex == -1`) и не сбрасывает размер при инициализации. Чистый Exit при неизменённых настройках файл не переписывает. При `Unavailable` размер по умолчанию не записывается поверх недоступного файла, а после успешного reload размер корректно сливается с диском.

Подтверждение по сценариям (подробные списки тестов и фактические результаты — в `scenarioResults` файлов [solo/run.json](docs/benchmarks/05/solo/run.json) и [team/run.json](docs/benchmarks/05/team/run.json), а также в [comparison.json](docs/benchmarks/05/comparison.json) для пост-интеграционного прогона):

| Наблюдаемый сценарий | Подтверждение |
|---|---|
| После Exit и повторного запуска при том же DPI восстанавливаются обе размерности | `ExitAndRelaunchRestoreBothSavedDimensionsAtSameDpi` (solo), `BuiltClockRestoresBothDipDimensionsAfterExitAndRelaunch` (team); процессные и WPF-тесты в [SettingsProcessTests.cs](tests/FloatingWatch.Tests/SettingsProcessTests.cs) и [SettingsWindowTests.cs](tests/FloatingWatch.Tests/SettingsWindowTests.cs) |
| Отсутствие/невалидность любого поля → 180×76 DIP и ремонт файла; остальные валидные поля сохраняются | `MissingOrInvalidHalfResetsBothDimensionsAndRepairsFile`, `InvalidSavedSizeRepairsToStandardPresetThroughStartupSave`, `OneValidHalfAloneDoesNotSurviveRepair`, `ValidSizeIsKeptWhenAnotherFieldNeedsRepair` (solo); `MissingOrInvalidSizeFieldResetsBothSizesAndKeepsValidSiblings`, `InvalidOrMissingSavedSizeStartsAtDefaultAndRepairsFile` (team); [SettingsStoreTests.cs](tests/FloatingWatch.Tests/SettingsStoreTests.cs), [SettingsSizeTests.cs](tests/FloatingWatch.Tests/SettingsSizeTests.cs) |
| Уменьшение под маленькую рабочую область сохраняется и не растёт на большем экране; экстремальные пары (1×4096)/(4096×1) | `TooLargeSavedSizeIsFittedPersistedAndDoesNotGrowOnLargerScreen`, `ExtremeAspectSizeFitsToPersistableDipAndSurvivesRelaunch` (solo); `SavedSizeShrinksOnSmallWorkAreaAndDoesNotRegrowOnLargerMonitor`, `ExtremeValidSavedSizeIsClampedByFitAndSurvivesRelaunch`, `ExtremeSavedSizeIsFittedToAtLeastOnePhysicalPixel` (team, 125%: сохранено 1×80 и 256×1 DIP); [WindowPlacementTests.cs](tests/FloatingWatch.Tests/WindowPlacementTests.cs) |
| Сохранение при закрытии Settings, перемещении/drag, Exit; чистый Exit не переписывает файл | `ClosingClockWithOpenSettingsPersistsSelectedSize`, `ReleasedDragPersistsClampedPlacement`, `ExitWaitsForSettingsWrite`, `CleanExitDoesNotRewriteSettings`; [SettingsWindowTests.cs](tests/FloatingWatch.Tests/SettingsWindowTests.cs) |
| `Unavailable` не перезаписывает файл размером по умолчанию и сливается после reload | `UnavailableLocalSizeChangeMergesWithDiskAfterReload` (solo), `UnavailableStartupKeepsDiskSizeAndReloadMergeAdoptsIt`, `SizeSelectedWhileUnavailableWinsReloadMerge` (team) |
| Пресеты, дробный/не-пресетовый размер, `SizeControl` без ложного выбора, синхронизация после live fit | `RestoredNonPresetSizeIsExactAndSizeControlHasNoFalseSelection`, `DefaultIsTheStandardPresetPair`, `ValidNonPresetPairRoundTripsExactlyAndIsWrittenAsTwoRootNumbers`, `InclusiveBoundariesAndFractionalDipAreValid`, `OpenSettingsSizeControlClearsPresetAfterLiveFit` (solo); `RestoresNonPresetFractionalSizeWithoutFalsePresetOrReset`, `SelectingPresetInSmallWorkAreaUpdatesOpenSettingsToFittedSizeAndPersistsIt` (team) |

Оба кандидата прошли одинаковые проверки в чистых копиях: solo — `total: 201`, `failed: 0`, `succeeded: 201`, `skipped: 0`; team — `total: 249`, `failed: 0`, `succeeded: 249`, `skipped: 0` (подробности и коды выхода — в `checks` обоих `run.json`). Ручная проверка на реальном втором мониторе или ручной смене DPI не выполнялась; fit проверен тестами с синтетическими мониторами и реальным primary-экраном (см. [solo handoff](docs/benchmarks/05/solo/handoff.md)).

## 3. Один экземпляр (RUN-01)

В одном сеансе пользователя Windows работает только одна копия часов. Повторный или одновременный запуск второй копии в том же сеансе того же пользователя тихо завершается с кодом 0: она не создаёт окон, диалогов и сообщений, ничего не пишет в stdout/stderr, не читает и не пишет `%APPDATA%\WinWatch\settings.json`, не активирует первую копию и не меняет её окно, позицию, размер или настройки.

- **Область (D-15).** Блокировка — именованный мьютекс `Local\FloatingWatch.Instance.<sessionId>.<SID>` в локальном пространстве имён; идентификатор сеанса берётся у текущего процесса, SID — у текущего пользователя Windows. Другой сеанс или другой пользователь может запустить свои часы; машинно-глобальной (`Global\`) блокировки нет. Проверка выполняется в `App.OnStartup` до создания `MainWindow` и до обращения к настройкам; `StartupUri` из `App.xaml` удалён.
- **Освобождение (D-16).** Штатное закрытие окна или `Exit` освобождает мьютекс в `App.OnExit`, после чего следующая копия сразу запускается без задержки и ручного сброса. При аварийном завершении (включая `Kill`) ОС закрывает handle, и следующий запуск также разрешён. Временных lock-файлов в `%APPDATA%` нет.
- **Изоляция тестов.** Переменная `FLOATINGWATCH_TEST_INSTANCE_SCOPE` читается только в Debug-сборке для изоляции автоматических тестов; Release её не читает, обойти запрет ею нельзя, из аргументов командной строки суффикс не принимается.
- **Статус.** RUN-01 реализован и проверен в 05-07 после обоих замеров SAVE-04 и их интеграции; он не входит в сравнение, в базовый SHA и в числа запусков (D-17). README, пост-приёмочная интеграция и IN-01 также вне сравнения.

Фактические результаты, команды и Release smoke — в разделе [«Фактические результаты RUN-01»](docs/BUILD.md) документа [docs/BUILD.md](docs/BUILD.md). На момент этой проверки полный прогон дал `total: 214`, `failed: 0`, `succeeded: 214`, `skipped: 0`, `duration: 3m 17s 789ms` (`214 = 201 SAVE-04 + 13 RUN-01`), в том числе все 13 SingleInstance-тестов: восемь юнит-тестов в [SingleInstanceTests.cs](tests/FloatingWatch.Tests/SingleInstanceTests.cs) (`BuildNameUsesLocalNamespaceAndExplicitSessionAndUserScope`, `BuildNameIsStableForSameScopeAndDiffersForSessionOrUser`, `BuildNameWithExplicitScopeDoesNotDependOnEnvironment`, `CurrentNameUsesCurrentSessionUserSidAndDebugTestScope`, `UnsafeOrOversizedDebugTestScopeIsIgnored`, `TryAcquireRejectsSecondOwnerUntilDisposedAndAllowsReacquire`, `DistinctSessionOrUserNamesAreIndependent`, `LockPrimitiveDoesNotCreateFilesOrSettings`) и пять процессных тестов в [SingleInstanceProcessTests.cs](tests/FloatingWatch.Tests/SingleInstanceProcessTests.cs) (`SecondInstanceExitsQuietlyWithoutTouchingFirstOrSettings`, `SecondInstanceCannotSeeOrChangeFirstInstanceWindowState`, `SecondInstanceExitsQuietlyWhileFirstSettingsFileIsExclusivelyLocked`, `SimultaneousLaunchesLeaveExactlyOneInstance`, `CrashReleasesLockImmediately`).

Не проверялось автоматически: реальный запуск из другого сеанса Windows или под другим пользователем — в этом окружении он недоступен. Различие имён по `sessionId` и SID и отсутствие `Global\` доказаны юнит-тестами; повторный и одновременный запуск, эксклюзивно занятый `settings.json`, неизменность первой копии и её настроек, запуск после `Exit`, закрытия окна и `Kill`, а также игнорирование тестовой переменной в Release подтверждены тестами и smoke из [docs/BUILD.md](docs/BUILD.md).

## 4. Сравнение одного агента и команды

**Цель.** Оба режима независимо реализуют одну и ту же задачу — SAVE-04 — с замороженной базы `bench-05-base` (тег; полный SHA `7561498e4134009d13859b0580a8a2e5a143af20`), с одинаковым общим заданием, одинаковыми проверками и правилами ревью и с одинаково включённым watcher. Замороженный [протокол](docs/benchmarks/05/protocol.md) (SHA-256 `735405dce5da080e88cc419f1d88026f0793ed2771eaf0b54b5990c202772609`) зафиксирован до выдачи задания; протокол не переписывался. Замеры начались только после `status: passed` в [preflight.json](docs/benchmarks/05/preflight.json): он подтвердил фактические записи usage всех семи ролей, дедупликацию, разделение двух последовательных интервалов оркестратора и headless-запуск команды исправления.

### Роли агентов, worktrees и handoffs

Все исполнители и ревьюеры — свежие сессии DSH с моделью `deepseek-account/deepseek-flash` (reasoning effort `high`). Агенты не делят рабочие деревья и не читают запечатанные данные другого запуска. Оркестратор не реализует SAVE-04 за исполнителей: он выдаёт задание, следит за временем и токенами, запускает watcher, проверяет кандидатов и интегрирует только одобренные изменения.

| Роль | Что делала | Worktree и ветка | Handoff |
|---|---|---|---|
| **Оркестратор** | Ставит задачу, ведёт границы времени и токенов, запускает watcher и ревью, проверяет чистые снимки, интегрирует принятые коммиты | Основной checkout `C:\Projects\GitHub\FloatingWatch` (`main`); продуктовый код SAVE-04 не редактирует | — (решения и сырые данные в `run.json`) |
| **Solo** | Один свежий агент: владеет `src/FloatingWatch.Core/`, `src/FloatingWatch/` и `tests/FloatingWatch.Tests/`; реализует и тестирует SAVE-04 | `C:\Users\User\AppData\Local\Temp\fw05-benchmark\runs\solo\work`, ветка `bench/05-solo` | [docs/benchmarks/05/solo/handoff.md](docs/benchmarks/05/solo/handoff.md) |
| **Logic** | Только `src/FloatingWatch.Core/` (модель `widthDip`/`heightDip`, разбор/ремонт/запись `WatchSettings`/`SettingsStore`) и свои новые тесты Core; передаёт точный контракт WPF и Tests | `...\runs\team\work\logic`, ветка `bench/05-team-logic` | [docs/benchmarks/05/team/handoffs/logic.md](docs/benchmarks/05/team/handoffs/logic.md) |
| **WPF** | Только `src/FloatingWatch/`: восстановление и применение размера, fit, снимок/merge/очередь сохранения, `MainWindow`, `SizeControl` | `...\runs\team\work\wpf`, ветка `bench/05-team-wpf` | [docs/benchmarks/05/team/handoffs/wpf.md](docs/benchmarks/05/team/handoffs/wpf.md) |
| **Tests** | Только `tests/FloatingWatch.Tests/`: тесты SAVE-04 и обязательных сценариев, включая граничные случаи fit и live-sync открытых Settings | `...\runs\team\work\tests`, ветка `bench/05-team-tests` | [docs/benchmarks/05/team/handoffs/tests.md](docs/benchmarks/05/team/handoffs/tests.md) |
| **Reviewer** | Свежий независимый ревьюер (не автор и не оркестратор): проверяет handoff, diff, тесты, фактические проверки и соблюдение границ; записывает `APPROVED` или `CHANGES_REQUIRED` с SHA и временем UTC | Коммитов не создаёт; читает кандидатов и артефакты | Решения — в `reviewDecisions` соответствующих `run.json` |
| **Background repair** | Свежая headless-сессия DSH, которую запускает wrapper watcher’а; получает отчёт о сбое и правит только отдельное repair-worktree | Эфемерный `...\work\artifacts\watcher\repair\<episodeId>`, ветка `fix/auto-<timestamp>-<episodeId>` | Handoff не предусмотрен; результат — repair-коммит (если прошёл), журнал и usage в `watcher.repairs` и `roles[background-repair]` соответствующего `run.json` |

**Как устроены worktrees.** Все временные пути ниже указаны от `C:\Users\User\AppData\Local\Temp\fw05-benchmark\`; сокращение `...` в таблице означает этот каталог. Каждый запуск получил отдельный bare-клон: solo — `...\runs\solo\git`, team — `...\runs\team\git`. В клон попадал только тег `bench-05-base` (`7561498e4134009d13859b0580a8a2e5a143af20`), без `main` и без результатов другого запуска. Solo работал в одном worktree `...\runs\solo\work`; team — в трёх ролевых (`logic`, `wpf`, `tests`) и интеграционном `...\runs\team\work\integration` на ветке `bench/05-team`, куда оркестратор вливал одобренные ролевые коммиты. Каждый handoff создавался в своём worktree по пути `docs/benchmarks/05/team/handoffs/<role>.md`, затем его финальная копия опубликована по ссылкам из таблицы. Проверка кандидатов шла в отдельных чистых копиях `...\runs\solo\verify` и `...\runs\team\verify` на полном SHA кандидата, без build-выходов исполнителей. После приёмки ветки `bench/05-solo` и `bench/05-team` восстановлены из bundle в основном репозитории, временные клоны и worktrees удалены; поэтому пути `...\runs\...` в таблице исторические, а актуальные доказательства лежат в `docs/benchmarks/05/`.

### Что делал фоновый workflow watcher

В каждом запуске работал ровно один отдельный процесс `FloatingWatch.Watcher.exe` с одинаковой конфигурацией: в solo он наблюдал `...\runs\solo\work`, в team — интеграционное дерево `...\runs\team\work\integration` (не ролевые worktrees). Его конфигурация и exe совпадали в обоих режимах: `watcher.configSha256` = `cd529b3131d2d7e0ec1854baa968f6c53f996ae614b11aa868c5fd1f46e8a9bb`, `watcher.exeSha256` = `74f4779eb003fdf8e887ae83c8887bc22f419998022b1f1f64716f217eb79ef1`. Он был запущен перед выдачей задания, работал до `acceptedAt` и остановлен после приёмки; журнал — `artifacts/watcher/journal.jsonl` в дереве кандидата и `watcher.journalSealedPath` в `run.json`.

1. **Наблюдение и снимки.** Watcher следит за `src`, `tests`, `FloatingWatch.slnx` и `global.json`; каталоги `bin`, `obj`, `.git`, `artifacts` и собственное состояние исключены. После серии правок с debounce 1500 мс он строит SHA-256-отпечаток снимка. Ошибка чтения делает снимок неполным — эпизод и трата попытки не происходят.
2. **Проверка.** При изменении открывается эпизод; watcher последовательно запускает restore, build и test закреплённым SDK 11.0.100 и пишет результат в JSONL-журнал. Успешная проверка закрывает эпизод без ремонта. Если снимок изменился во время проверки, старый эпизод помечается `superseded`, а следующий проверяется заново.
3. **Одна попытка исправления.** При сбое watcher может один раз на эпизод вызвать внешнюю команду `repair.command` из доверенной конфигурации. В замерах это был wrapper, запускавший свежую headless-сессию DSH-агента с путём к отчёту о сбое. Агент должен был править только отдельный git worktree на ветке `fix/auto-...`; watcher проверял изменённый снимок и коммитил только там. Повторный сбой закрывал эпизод как `repair-exhausted` с `attemptsUsed: 1` и сообщением в журнале/stdout/stderr; в `main` ничего автоматически не вливалось. Время и токены фонового агента входили в результат запуска.

**Фактический итог.** В solo было 7 эпизодов: 4 успешных, 2 `superseded` и один эпизод `dae7225358c7` с единственной попыткой ремонта. Попытка была вызвана временной ошибкой сборки из диагностических артефактов; wrapper завершился с кодом 0, но watcher не смог закоммитить правки в repair-worktree (не была настроена repo-local identity автора), поэтому ветка `fix/auto-20261222-152814-dae7225358c7` осталась на базе, изменения не интегрированы, а usage 64 записей (6 727 870 токенов) учтён как `background-repair`. В team было 2 эпизода, оба `succeeded` с `attemptsUsed: 0`; массив `repairs` пуст. Это следует из `watcher`/`deviations` в [solo/run.json](docs/benchmarks/05/solo/run.json) и [team/run.json](docs/benchmarks/05/team/run.json); полное устройство — в [docs/WATCHER.md](docs/WATCHER.md).

**Изоляция и порядок (D-05–D-07).** Строго сначала solo, затем team; запуски не перекрываются. Каждый запуск получил собственный bare-клон и worktree от одного SHA `bench-05-base`; solo-клон после запечатывания упакован в bundle и удалён до старта team. Запечатанные данные хранились вне репозитория, не передавались участникам второго запуска до завершения обоих и публиковались после обоих одобрений. Условия сопоставимости зафиксированы в `fairness` файла [comparison.json](docs/benchmarks/05/comparison.json): `sameBaseline`, `sameProtocol`, `sameWatcherConfig`, `sameExe`, `checksSame`, `passed`, `environmentComparable` — все `true`.

Источники: [протокол](docs/benchmarks/05/protocol.md), [preflight.json](docs/benchmarks/05/preflight.json), [comparison.json](docs/benchmarks/05/comparison.json), [solo/run.json](docs/benchmarks/05/solo/run.json), [solo/handoff.md](docs/benchmarks/05/solo/handoff.md), [team/run.json](docs/benchmarks/05/team/run.json), [team/handoffs/logic.md](docs/benchmarks/05/team/handoffs/logic.md), [team/handoffs/wpf.md](docs/benchmarks/05/team/handoffs/wpf.md), [team/handoffs/tests.md](docs/benchmarks/05/team/handoffs/tests.md).

## 5. Методика учёта

- **Время (D-10).** `startedAt` — момент фактической выдачи задания (для team — всем трём ролям одновременно), `acceptedAt` — момент явного одобрения пользователем после успешных проверок и ревью. `durationSeconds = acceptedAt − startedAt`; в интервал входят паузы, ожидание, ревью, ожидание одобрения и фоновые исправления, параллельная работа учитывается один раз. Отдельное одобрение слияния в `main` после обоих запусков в интервалы не входит.
- **Токены (D-11).** Суммируются только фактические записи DSH/LLM-рантайма всех участников между границами: оркестратор (все его сессии и ходы), исполнители, ревьюер, фоновые исправления watcher и любые иные LLM-роли запуска. Сырые записи сохранены с id, временем, сессией/ходом, моделью и полями токенов. Дедупликация — по неизменяемому id записи usage, ключ `(sessionId, data.message.id)` (эквивалентно `(sessionId, seq)` для событий `assistant/message`); агрегат родительской сессии и usage дочерней не суммируются дважды. Оценки, средние и округления вместо фактов не используются.
- **Пропуски (D-12).** Если фактические токены любой роли недоступны или границу нельзя определить, замер останавливается, получает `incomplete`, победитель не выбирается, а пропуск обозначается явно. В обоих опубликованных `run.json` массив `missing` пуст, `status: accepted`, `measurementComplete: true`; сверка учёта подтверждена в `accounting` файла [comparison.json](docs/benchmarks/05/comparison.json).
- **Модели.** Модель записана по каждой роли в `roles` обоих `run.json`; во всех фактических записях обоих запусков она одна — `deepseek-account/deepseek-flash` (протокол задаёт для ролей reasoning effort `high`). Отклонений по модели в `deviations` нет.
- **Источник и langwatch.** Команда `langwatch` в окружении отсутствует; попытки её вызова зафиксированы, но источником чисел служат метаданные DSH/LLM-рантайма (`assistant/message` с `usage`), а не langwatch. Это отражено в [preflight.json](docs/benchmarks/05/preflight.json) и [protocol.md](docs/benchmarks/05/protocol.md).
- **Вне сравнения (D-17).** RUN-01, README, интеграция после приёмки и IN-01 не входят в интервалы и токены ни одного из запусков.

## 6. Результаты

Все числа ниже дословно взяты из [comparison.json](docs/benchmarks/05/comparison.json), [solo/run.json](docs/benchmarks/05/solo/run.json) и [team/run.json](docs/benchmarks/05/team/run.json) и не округлялись.

### Основные показатели

| Показатель | solo | team |
|---|---|---|
| `runId` | `bench/05-solo` | `bench/05-team` |
| `status` | `accepted` | `accepted` |
| Модель (все роли) | `deepseek-account/deepseek-flash` | `deepseek-account/deepseek-flash` |
| `startedAt` (UTC) | `2026-12-22T15:20:06.248Z` | `2026-12-22T16:23:21.882Z` |
| `acceptedAt` (UTC) | `2026-12-22T16:20:52.268Z` | `2026-12-22T17:21:41.824Z` |
| `durationSeconds` | `3646.02` | `3499.942` |
| `candidateSha` | `f385c3282544594d20dc5b50043810c2355e05cb` | `bf32e955dc41f1d7a43bd33db03b6eb83c74cd6e` |
| Ветка | `bench/05-solo` | `bench/05-team` |
| Проверки (`checks`) | все `exitCode: 0`; полный тест: `total: 201`, `failed: 0`, `succeeded: 201`, `skipped: 0`, `duration: 2m 58s 138ms` | все `exitCode: 0`; полный тест: `total: 249`, `failed: 0`, `succeeded: 249`, `skipped: 0`, `duration: 3m 10s 258ms` |
| `missing` | `[]` | `[]` |
| **Суммарные токены** | **`52702882`** | **`89504956`** |

Ревью и явные одобрения:

- **solo:** два раунда ревью — `CHANGES_REQUIRED` (2026-12-22T15:45:15.547Z, SHA `4d5e78cc446bd7ba619b1bcfe56bb41d60946d3c`), затем `APPROVED` (2026-12-22T16:01:18.455Z, SHA `f385c3282544594d20dc5b50043810c2355e05cb`). Явное одобрение пользователя: «Одобряю одиночный запуск — f385c3282544594d20dc5b50043810c2355e05cb», `2026-12-22T16:20:52.268Z`.
- **team:** ролевые решения до интеграции — `APPROVED` для Logic, WPF и Tests (2026-12-22T16:41:26.902Z); итоговый кандидат — `CHANGES_REQUIRED` (2026-12-22T16:50:55.308Z, SHA `a0e9e1a9fc05d36209f8c7b3b62fc87c4f7cadbf`), затем `APPROVED` (2026-12-22T17:20:30.683Z, SHA `bf32e955dc41f1d7a43bd33db03b6eb83c74cd6e`). Явное одобрение пользователя: «Одобряю командный запуск — bf32e955dc41f1d7a43bd33db03b6eb83c74cd6e», `2026-12-22T17:21:41.824Z`.
- В `eligibility` сравнения оба запуска имеют `runStatus: accepted`, `accepted: true`, `checksPassed: true`, `reviewApproved: true`, пустой `missing`.

### Токены по ролям

| Роль | solo: записей | solo: `totalTokens` | team: записей | team: `totalTokens` |
|---|---:|---:|---:|---:|
| orchestrator | 55 | 13785828 | 67 | 25540707 |
| solo | 131 | 26536724 | — | — |
| logic | — | — | 29 | 2573494 |
| wpf | — | — | 88 | 15485801 |
| tests | — | — | 139 | 37214951 |
| reviewer | 47 | 5652460 | 59 | 8690003 |
| background-repair | 64 | 6727870 | — | — |
| **Итого** | **297** | **52702882** | **382** | **89504956** |

Прочерк означает отсутствие роли/записей в данном запуске, а не нулевые токены. Это совпадает с `accounting.perRole` и `accounting.uniqueRecords` файла [comparison.json](docs/benchmarks/05/comparison.json).

Поля токенов (из `accounting.tokenFields`):

| Поле | solo | team |
|---|---:|---:|
| `inputTokens` | 452933 | 574347 |
| `outputTokens` | 366045 | 530737 |
| `cacheReadTokens` | 51883904 | 88399872 |
| `cacheWriteTokens` | 0 | 0 |
| `totalTokens` | 52702882 | 89504956 |

Сверка учёта: в обоих запусках `rawRecords == uniqueRecords` (297 и 382), `duplicateRecords: 0`, `arithmeticMismatches: 0`, `roleDuplicateIds: 0`, `uniqueRecordSum == reportedTotal == roleSum`, `reconciled: true`. `totalTokens` — сумма фактических полей `inputTokens + outputTokens + cacheReadTokens + cacheWriteTokens`; чтение кэша входит в фактические записи рантайма.

Watcher: в solo — 7 эпизодов и одна попытка фонового исправления (`episodeId` `dae7225358c7`), которая не была интегрирована (`merged: false`): она завершилась ошибкой `git commit` из-за отсутствующей локальной идентичности автора; её usage учтён как роль `background-repair` (64 записи, `6727870` токенов). В team — 2 эпизода и `repairs: []`, фоновых исправлений и роли `background-repair` нет. Это отражено в `watcher` и `deviations` обоих `run.json`.

### Правило D-08, победитель и интеграция

**Правило D-08:** сравниваются только запуски, которые завершились и прошли одинаковые проверки; побеждает меньшая сумма фактических токенов всех участников, при равенстве — меньший календарный интервал; при отсутствии прошедших или неполных данных победителя нет. Слияние в `main` дополнительно требует явного одобрения пользователя.

- **Победитель:** `solo`, причина `fewer-tokens`, `winnerCandidateSha`: `f385c3282544594d20dc5b50043810c2355e05cb`, `winnerBranch`: `bench/05-solo`, `tieBreakUsed: false`.
- `decisionSummary`: `soloTotalTokens: 52702882`, `teamTotalTokens: 89504956`, `tokenDifferenceSoloMinusTeam: -36802074`, `soloDurationSeconds: 3646.02`, `teamDurationSeconds: 3499.942`, `durationDifferenceSoloMinusTeam: 146.078`. У team интервал короче, но первичный критерий — меньшие токены; у solo их меньше.
- **Одобрение интеграции:** «Одобряю интеграцию — f385c3282544594d20dc5b50043810c2355e05cb» в `2026-12-22T17:32:44.229Z` (`integration.status: approved`, `integration.approved: true`).
- **Слияние:** `mergedCandidateSha`: `f385c3282544594d20dc5b50043810c2355e05cb`; `mergeCommit`: `f3e746310de866acf3cf8b7bb397052fb9ed33fa`.
- **Пост-интеграционная проверка SAVE-04:** `postIntegrationVerified: true` — чистый архив снимка `f3e746310de866acf3cf8b7bb397052fb9ed33fa` прошёл все проверки (`exitCode: 0`), полный тест: `total: 201`, `failed: 0`, `succeeded: 201`, `skipped: 0`, `duration: 3m 13s 281ms` (`postIntegration.checks`).

### DPI-поправка (errata)

Протокол записал 96 DPI / 100%, но это было не-DPI-aware измерение. Фактическое окружение WPF обоих запусков — 125%: `actualWpfScale` 1.25, DPI-aware Win32 `GetDpiForSystem` = 120, реестровый `AppliedDPI` = 120; `WPF VisualTreeHelper.GetDpi(actual clock) = 1.25`, `GetDpiForSystem = 120`, `AppliedDPI = 120`. Оба запуска шли на одной и той же машине и в одном фактическом окружении; поправка не влияет на сравнение времени и токенов. Это зафиксировано как errata в `dpiErrata` файла [comparison.json](docs/benchmarks/05/comparison.json) и в `deviations` team-запуска; замороженный [протокол](docs/benchmarks/05/protocol.md) не переписывался.

## 7. Ограничения и неразрешённые допущения

### Ограничения выводов

- Это один прогон одной задачи SAVE-04, одна машина, один сеанс пользователя и один набор моделей (`deepseek-account/deepseek-flash` во всех ролях). Результаты не доказывают превосходство команды или одного агента вообще.
- Календарный интервал включает человеческие паузы, ожидание ревью и одобрения и фоновые исправления; параллельная работа учитывается один раз. Топология команды и координационные издержки — часть сравнения, а не вынесенная наружу величина.
- RUN-01, README, интеграция после приёмки и IN-01 находятся вне сравнения; их стоимость не входит в токены и время ни одного из запусков.
- `langwatch` в окружении отсутствовал; источник чисел — фактические метаданные DSH/LLM-рантайма. Отсутствие команды не означает полноту какого-либо внешнего учёта.
- Не выполнялись: реальный запуск RUN-01 из другого сеанса Windows или под другим пользователем (недоступно в окружении; различие имён по `sessionId`/SID проверено юнит-тестами); ручная проверка SAVE-04 на реальном другом мониторе или ручной смене DPI (fit проверен тестами с синтетическими мониторами; фактическое окружение обоих замеров — 125%).
- **Ненулевой остаточный случай (не блокирует приёмку):** окно, вплотную прижатое к краю рабочей области, может по-прежнему попасть в старый early return, когда WPF-минимум в 1 DIP выталкивает фактический прямоугольник на один пиксель за рабочую область. Невалидные DIP при этом не сохраняются, обязательные регрессии с отступом по умолчанию не затронуты. Второй остаточный случай — упомянутое выше непропорциональное ограничение минимальной стороны для экстремальных пар (1×4096)/(4096×1), одобренное ревью.

### Неразрешённые допущения edge probe

`05-SPEC.md` отсутствует (`EDGE_ABSENT=1`, `PROHIB_ABSENT=1`); все шесть строк остаются `unresolved` и не считаются решёнными протоколом (см. [protocol.md](docs/benchmarks/05/protocol.md) и `assumptions` в [comparison.json](docs/benchmarks/05/comparison.json)):

| Требование | Строка probe | Статус | Допущение |
|---|---|---|---|
| SAVE-04 | unclassified | unresolved | Валидный размер — пара конечных чисел 1–4096 DIP включительно; дробные DIP допустимы; отсутствие/невалидность любого поля сбрасывает обе размерности к 180×76 и требует ремонта, сохраняя остальные валидные поля; уменьшенный размер сохраняется и не растёт. |
| BENCH-01 | idempotency | unresolved | Один запуск с данным run id выполняется один раз: после выдачи задания повторный запуск не переигрывает его и не перезаписывает запечатанные данные; новая попытка возможна только до выдачи задания с записью причины. |
| BENCH-01 | concurrency | unresolved | В один момент активен только один замер; solo и team не перекрываются; повторный/параллельный вызов оркестратора обязан отказаться от старта. |
| BENCH-02 | unclassified | unresolved | Токены — только фактические записи DSH/LLM-рантайма с уникальным id; при пропуске любой роли замер останавливается и публикуется как неполный только с явной пометкой; интервал — UTC-метки от выдачи до приёмки. |
| BENCH-03 | unclassified | unresolved | README содержит только числа, совпадающие с comparison.json/run.json, ссылки на исходные данные и явные ограничения одной задачи; пропуски обозначаются явно. |
| RUN-01 | unclassified | unresolved | Граница «один сеанс пользователя Windows» — идентификатор сеанса входа плюс SID; проверки RUN-01 вне сравнения, в 05-07. |

## 8. Проверка

Полная воспроизводимая проверка из чистого снимка HEAD (SDK `11.0.100` из [global.json](global.json)):

```powershell
dotnet --version
dotnet restore FloatingWatch.slnx --locked-mode --source https://api.nuget.org/v3/index.json
dotnet build FloatingWatch.slnx --no-restore -warnaserror
dotnet test --solution FloatingWatch.slnx --no-build --no-restore --output Detailed
dotnet publish src/FloatingWatch/FloatingWatch.csproj -c Release --no-restore -o .artifacts/publish
```

Фактические результаты этих же проверок для RUN-01, включая Release smoke, и процедура — в [docs/BUILD.md](docs/BUILD.md); методика и контракт фоновой проверки — в [docs/WATCHER.md](docs/WATCHER.md). Дата, полный SHA, путь чистого снимка, фактические числа, длительности и хэши логов итоговой проверки HEAD приведены в следующем разделе.

## 9. Фактические результаты проверки

**Дата (UTC):** 2026-12-22. **Проверенный снимок:** `git archive HEAD` из коммита `e34a02f19f2b172c3b85fd3ac41806764ac204e4` (HEAD на момент выполнения проверки). Снимок распакован в новый пустой каталог `C:\Users\User\AppData\Local\Temp\fw05-benchmark\baseline\final-head`; `.git` в нём отсутствует, файлов — 170. SHA-256 zip-архива: `a134cc3c48e2eb1399046a079a2183e1f704805ffbb5827aa4b7a9487f15bd68` (947731 байт). Все команды выполнялись из корня снимка с закреплённым SDK `C:\Users\User\.dotnet-sdk-11.0.100\dotnet.exe`; `dotnet --version` → `11.0.100`. Общий интервал проверки: `2026-12-22T18:06:28.156Z` — `2026-12-22T18:09:44.356Z`.

| Команда | Код выхода | Фактическая длительность | SHA-256 сохранённого вывода |
|---|---:|---:|---|
| `dotnet --version` | 0 | 0.073 с | `ded1afb7e66a8bb3b039f2913a17cc112cc4361aa1bd5bec098209debc9fefbd` |
| `dotnet restore FloatingWatch.slnx --locked-mode --source https://api.nuget.org/v3/index.json` | 0 | 0.575 с | `d367251df71485e1e7e1a9975ea48cce596b0decd7032b43575a8df73780d660` |
| `dotnet build FloatingWatch.slnx --no-restore -warnaserror` | 0 | 2.646 с | `6d20410a9660d94d2fa00a5c99918c8c1395b95b668e88c1b6148a5c8bdee6d8` |
| `dotnet test --solution FloatingWatch.slnx --no-build --no-restore --output Detailed` | 0 | 191.851 с | `be5d6ae14494e191ce229496f1b931c81b164e0de970be8aa9a9728bffd97a79` |
| `dotnet publish src/FloatingWatch/FloatingWatch.csproj -c Release --no-restore -o .artifacts/publish` | 0 | 1.020 с | `3441f7538fd05d89972320f2969821655d7820dbae65bd4229c22c91c87fc6e1` |

- **Восстановление:** код 0, `11.0.100`; предупреждений и ошибок `NU1903`/`NU1904` нет.
- **Сборка:** код 0; `0 Warning(s)`, `0 Error(s)`.
- **Полный тест:** код 0; `total: 214`, `failed: 0`, `succeeded: 214`, `skipped: 0`, `duration: 3m 11s 264ms`. Это `201 SAVE-04 + 13 RUN-01`; все 13 `SingleInstance`-тестов прошли, тесты `SettingsSizeTests`/`SettingsStoreTests`/`SettingsProcessTests`/`SettingsWindowTests`/`WindowPlacementTests` прошли, пропусков нет.
- **Публикация Release:** код 0; `.artifacts\publish\FloatingWatch.exe` существует (74240 байт, SHA-256 `bdb14ae4cba0d1ad0244f9cb9a7ff6236a01740e2b9ef6fd27f1766a6a03f344`).
- **Сохранённые доказательства этого прогона:** `C:\Users\User\AppData\Local\Temp\fw05-benchmark\final-head-evidence\final-head-check.json` и логи `version.log`, `restore.log`, `build.log`, `tests.log`, `publish.log` с зафиксированными хэшами выше.

Проверка зелёная. После неё менялись только документы — этот раздел [README.md](README.md) и план-резюме (коммиты документации); исходники, тесты, `global.json`, пакеты и доказательства замеров не менялись. Прежняя фактическая проверка RUN-01 (214/214) описана в [docs/BUILD.md](docs/BUILD.md); её числа совпадают с этой проверкой по итоговому набору (расхождение длительности теста допустимо и относится к измерению времени конкретного запуска).
