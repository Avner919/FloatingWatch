# FloatingWatch.Watcher · фоновая проверка изменений

## Назначение и границы этапа 4

`FloatingWatch.Watcher` — отдельный фоновый процесс вне WPF-приложения. Он наблюдает настроенные исходники, объединяет серию правок, один раз последовательно выполняет настроенные шаги проверки (по умолчанию `restore`, `build`, `test`), после сбоя делает не более одной попытки исправления через внешнюю команду и сообщает результат в JSONL-журнал, stdout/stderr и `state.json`.

Этап 4 покрывает только **AUTO-01** (один фоновый процесс запускает тесты после изменения кода, без реакции на результаты сборки и повторные события) и **AUTO-02** (не более одной попытки исправления на изменение, повтор проверки, остановка и сообщение о устойчивом сбое). В этап 4 **не входят**: сохранение размера SAVE-04, запрет второго экземпляра часов RUN-01, README, сравнение замеров и метрики, а также предупреждения WR-02–WR-05 этапа 3. Watcher не меняет поведение часов, их файл `%APPDATA%\WinWatch\settings.json`, проекты Core и WPF. Встроенного ИИ в watcher нет: единственная попытка исправления — внешняя команда из конфигурации.

## Запуск из опубликованной копии

Используйте закреплённый SDK 11.0.100. В этом окружении `dotnet` из `Program Files` имеет другую версию, поэтому либо вызывайте `C:\Users\User\.dotnet-sdk-11.0.100\dotnet.exe`, либо добавляйте этот каталог в начало `PATH` в текущей оболочке. Все команды выполняются из корня репозитория (где лежат `FloatingWatch.slnx` и `global.json`):

```powershell
$env:PATH = "C:\Users\User\.dotnet-sdk-11.0.100;$env:PATH"
dotnet --version
# должно вывести 11.0.100

dotnet restore FloatingWatch.slnx --locked-mode --source https://api.nuget.org/v3/index.json
dotnet build FloatingWatch.slnx --no-restore -warnaserror
dotnet publish src/FloatingWatch.Watcher/FloatingWatch.Watcher.csproj -c Debug --no-restore -o artifacts/watcher/host
artifacts\watcher\host\FloatingWatch.Watcher.exe watch --config watcher.json
```

Почему watcher запускается именно из `artifacts\watcher\host`, а не из `src\FloatingWatch.Watcher\bin`: проверка пересобирает решение, включая проект watcher, и Windows не позволяет перезаписать exe запущенного процесса. Опубликованная копия лежит вне выходного каталога решаемой сборки. Если исходники самого watcher изменены, его нужно опубликовать заново **вручную** и перезапустить; watcher не обновляет сам себя. `artifacts/` входит в исключаемые каталоги и не наблюдается.

Остановка — `Ctrl+C` в консоли watcher (штатное завершение, код выхода `0`).

| Код выхода | Значение |
|---|---|
| `0` | штатная остановка по `Ctrl+C` (или отмене хоста) |
| `2` | ошибка использования, конфигурации, SDK, состояния (`state.json`), занятого lock или запуск шага с недостающим исполняемым файлом |
| `1` | неожиданная ошибка |

Сообщения об ошибках до запуска наблюдения печатаются в stderr: `CONFIGURATION ERROR: <текст>`, `STATE ERROR: <текст>`, `WATCHER ALREADY RUNNING`. При ошибке конфигурации/состояния журнал и шаги не создаются, попытка исправления не расходуется. Состояние читается только после захвата эксклюзивного `watcher.lock`; при ошибке состояния lock-файл может уже существовать, но освобождается при выходе.

## Выбор SDK

Если `verification.steps` пуст, watcher ищет `dotnet` в порядке:

1. `verification.dotnetPath` (если строка);
2. переменная окружения `FLOATINGWATCH_DOTNET`;
3. `%USERPROFILE%\.dotnet-sdk-11.0.100\dotnet.exe`, если файл существует;
4. `dotnet` из `PATH`.

Найденный исполняемый файл запускается с аргументом `--version` в корне с таймаутом 60 секунд. Требуется код 0 и вывод ровно `11.0.100` после `Trim()`. Иначе — ошибка конфигурации с фактической версией и требуемой `11.0.100`; код выхода 2, ни один шаг не запускается. Если `verification.steps` непуст, SDK не проверяется и шаги используются как указаны.

Синтезируемые шаги (точные аргументы):

- `restore`: `restore FloatingWatch.slnx --locked-mode --source https://api.nuget.org/v3/index.json`
- `build`: `build FloatingWatch.slnx --no-restore -warnaserror`
- `test`: `test --solution FloatingWatch.slnx --no-build --no-restore --output Detailed`

## Конфигурация `watcher.json`

JSON строгий: неизвестное поле на любом уровне, неверный тип, отсутствующее обязательное поле, абсолютный путь или сегмент `..` в `watch`/`stateDirectory`, а также выход пути за корень отклоняются до наблюдения. Все относительные пути разрешаются относительно каталога файла конфигурации; `root` нормализуется.

| Поле | Тип / допустимые значения | По умолчанию |
|---|---|---|
| `root` | относительный путь к корню наблюдаемого дерева (нормализуется; каталог должен существовать) | `.` |
| `watch` | обязательный непустой массив относительных путей к файлам или каталогам внутри `root` | — |
| `excludeDirectories` | массив имён каталогов; имена без `/`, `\`, `.`, `..` | `["bin","obj",".git",".artifacts","artifacts",".vs"]` |
| `debounceMilliseconds` | целое 0..60000 | `1500` |
| `stateDirectory` | относительный путь строго внутри `root` | `artifacts/watcher` |
| `verification.solution` | непустая строка (имя/путь решения для синтезируемых шагов) | `FloatingWatch.slnx` |
| `verification.dotnetPath` | `null` или непустая строка | `null` |
| `verification.timeoutSeconds` | целое 1..3600 (таймаут шага по умолчанию) | `900` |
| `verification.steps` | массив объектов шагов; пустой массив включает проверку SDK и синтез трёх шагов | `[]` |
| `verification.steps[].kind` | `restore`, `build` или `test` | — |
| `verification.steps[].executable` | непустая строка | — |
| `verification.steps[].arguments` | обязательный массив строк | — |
| `verification.steps[].timeoutSeconds` | необязательное целое 1..3600 | `verification.timeoutSeconds` |
| `repair.command` | `null` или непустая строка; `null`/отсутствие — проверка без исправления | `null` |
| `repair.arguments` | массив строк | `[]` |
| `repair.timeoutSeconds` | целое 1..3600 | `900` |

Отслеживаемая конфигурация по умолчанию (`watcher.json`):

```json
{
  "root": ".",
  "watch": ["src", "tests", "FloatingWatch.slnx", "global.json"],
  "excludeDirectories": ["bin", "obj", ".git", ".artifacts", "artifacts", ".vs"],
  "debounceMilliseconds": 1500,
  "stateDirectory": "artifacts/watcher",
  "verification": {
    "solution": "FloatingWatch.slnx",
    "dotnetPath": null,
    "timeoutSeconds": 900,
    "steps": []
  },
  "repair": { "command": null, "arguments": [], "timeoutSeconds": 900 }
}
```

Пустой `repair.command` (или `null`) означает режим только проверки: при провале эпизод закрывается как `verification-failed` с `attemptsUsed=0`. Явные `verification.steps` используются по порядку как есть. По умолчанию `excludeDirectories` и `stateDirectory` дополнительно исключаются из наблюдения безусловно (как и `journal.jsonl`, `state.json`, `watcher.lock`, reparse points не обходятся).

Если путь из `watch` отсутствует при старте (файл или каталог), watcher не отклоняет конфигурацию: он подписывается рекурсивно на ближайший существующий каталог-предок внутри `root`. После создания цели и файла внутри неё событие доставляется и проходит `WatchedPathFilter`, поэтому проверка запускается без ручной переподписки. При исчезновении подписанного каталога или ошибке `FileSystemWatcher` (переполнение буфера) подписки пересобираются от ближайших существующих предков без дублирования путей; уже существующие цели остаются под наблюдением.

## Классификация проверки

Шаги запускаются последовательно в одном цикле с `UseShellExecute=false`, `ArgumentList` (без shell), перенаправленными stdout/stderr, рабочим каталогом `root` (или worktree при повторной проверке) и таймаутом шага. Первый провал останавливает последовательность; последующие шаги не запускаются. По таймауту завершается всё дерево процессов (`Kill(entireProcessTree: true)`).

- `restore` и `build` успешны только при коде выхода 0.
- `test` успешен только при коде 0 **и** разобранном блоке Microsoft.Testing.Platform/MSTest: строка `Test run summary: <статус>` и следующие за ней отдельные строки `total: <N>`, `failed: <F>`, `succeeded: <S>`, `skipped: <K>` (и `duration: ...`). Регистр и отступы допускаются; счётчики не обязаны быть в одной строке с заголовком. Успех: `N > 0`, `F == 0`, `S > 0`, `K == 0`, статус `Passed!`.
- В `verification.completed` пишутся `check` (`initial` или `after-repair`), `passed`, `failedStep` (имя шага или `null`), `failureKind` (`exit-code`, `timeout`, `no-tests`, `missing-summary` или `null` при успехе) и `steps`. Причины: `no-tests` — код 0 и `total: 0`; `missing-summary` — нет заголовка или хотя бы одного из четырёх счётчиков; `exit-code` — ненулевой код или заголовок `Failed!`; `timeout` — истёк таймаут.
- Ноль обнаруженных тестов, отсутствие разбираемого итога, падение теста, падение сборки и таймаут — это провал проверки. При настроенном `repair.command` любой такой провал ведёт в ту же единственную попытку исправления; без команды эпизод закрывается как `verification-failed`.
- Если шаг не удалось запустить (исполняемый файл не найден или отказ доступа), watcher пишет событие `configuration.error`, печатает `CONFIGURATION ERROR: <текст>` в stderr и завершается кодом 2. Попытка исправления не расходуется.
- Вывод ограничен в байтах UTF-8. stdout и stderr читаются одновременно после `Process.Start()` асинхронно, фиксированными буферами по 8 KiB, в байтовые кольцевые хвосты: не более 28672 байт на поток (примерно 56 KiB на шаг по двум потокам), без построчной буферизации — строка в несколько мегабайт без перевода строки не хранится целиком. После выхода процесса, таймаута или отмены чтение обоих потоков ограниченно дожидается (не более 2 с), а по таймауту по-прежнему завершается всё дерево процессов. В журнал пишется не более 8192 байт UTF-8 на `outputTail`/`stdoutTail`/`stderrTail` шага (усечение с конца по границе UTF-8-символа; начальные байты продолжения многобайтового символа отбрасываются, декодирование с заменой ошибок); текст после усечения остаётся корректным UTF-8. Отчёт для команды исправления — не более 65536 байт UTF-8 без BOM (заголовок и маркер усечения сохраняются, когда они помещаются).

Фактический формат полного прогона SDK 11.0.100 (заголовок и счётчики — на разных строках):

```text
Test run summary: Passed!
  total: 142
  failed: 0
  succeeded: 142
  skipped: 0
  duration: 2m 00s 054ms
```

## Контракт внешней команды исправления

Попытка выполняется только если `repair.command` задан непустой строкой.

1. Watcher пересчитывает отпечаток наблюдаемого снимка. Если он уже изменился, попытка не расходуется: старый эпизод закрывается `superseded`, новый отпечаток откроет новый эпизод.
2. База — `git rev-parse HEAD` наблюдаемого дерева. Ветка: `fix/auto-<UTC yyyyMMdd-HHmmss>-<episodeId>` (проверяется `git check-ref-format --branch`, при коллизии добавляется суффикс). Отдельный worktree: `<stateDirectory>/repair/<episodeId>` создаётся `git worktree add --no-track -b <branch> <worktree> <baseSha>`.
3. В worktree копируется текущее содержимое наблюдаемых путей из основного дерева (включая неотслеживаемые файлы; исключённые каталоги и `stateDirectory` не копируются), отсутствующие наблюдаемые файлы удаляются. Отпечаток worktree должен совпасть со сбойным снимком.
4. В `<stateDirectory>/reports/<episodeId>.txt` пишется отчёт о сбое (id, отпечаток, `failedStep`, коды и `timedOut` шагов, ограниченные хвосты stdout/stderr; не более 65536 байт UTF-8 без BOM).
5. Команда запускается без shell через `ArgumentList`, рабочий каталог — **worktree** (не основной корень), таймаут — `repair.timeoutSeconds`; по таймауту завершается дерево процессов. Наследуемое окружение дополняется четырьмя переменными:
   - `FLOATINGWATCH_ROOT` — полный путь worktree;
   - `FLOATINGWATCH_EPISODE_ID` — id эпизода;
   - `FLOATINGWATCH_REPAIR_BRANCH` — имя ветки исправления;
   - `FLOATINGWATCH_FAILURE_REPORT` — полный путь существующего отчёта о сбое.
6. Ненулевой код команды и таймаут фиксируются в `repair.finished` (`exitCode`, `timedOut`), но **не отменяют** коммит и повторную проверку: watcher сам делает `git add -A`, и если наблюдаемые файлы изменились, коммитит `fix(auto): <episodeId> <failedStep>` в ветку исправления и в её worktree. Команда без изменений даёт `repair.finished` с `outcome=no-change`: worktree и пустая ветка удаляются, но повторная проверка всё равно выполняется.
7. Watcher сам повторяет те же шаги с рабочим каталогом worktree и пишет `verification.completed` с `check=after-repair`. Успех закрывает эпизод `episode.closed` `outcome=succeeded` (`attemptsUsed=1`); повторный сбой или сбой git — `outcome=repair-exhausted` (`attemptsUsed=1`) и одна строка stderr `REPAIR EXHAUSTED episode=<id> branch=<branch> step=<kind>`, продублированная в `message` эпизода.
8. Ветка `fix/auto-…` и её коммит **остаются только в отдельной ветке для ревью** по правилу D-14 этапа 1. Слияния, push и коммита в текущую ветку/main нет; основное рабочее дерево, его `HEAD`, ветка, `git status` и наблюдаемые файлы не меняются. После успешной/неуспешной повторной проверки worktree удаляется (`git worktree remove --force`), ветка сохраняется. При сбое создания worktree/коммита/получения HEAD `repair.finished.outcome=failed`, попытка израсходована, повторной команды и проверки нет; незакоммиченный worktree не удаляется и его путь указывается в сообщении.
9. На один эпизод — максимум одна попытка. После `repair-exhausted` повторные события и запись тех же байтов не вызывают ни проверку, ни команду. Только новая внешняя правка с другим содержимым открывает новый эпизод с новым `episodeId` и новым бюджетом в одну попытку.

Команда исправления работает с правами текущего пользователя, не получает дополнительных секретов и настраивается только доверенным оркестратором (локальная конфигурация). Watcher не проверяет и не изолирует команду сильнее, чем отдельный worktree и таймаут.

## Журнал `journal.jsonl`

Файл `<stateDirectory>/journal.jsonl` (по умолчанию `artifacts/watcher/journal.jsonl`) — UTF-8 без BOM, одна JSON-строка на событие; каждая строка сбрасывается на диск (`Flush(flushToDisk: true)`), файл только дописывается. Время `at` — UTC ISO 8601. События:

| `event` | Поля |
|---|---|
| `watcher.started` | `at`, `pid`, `root` |
| `configuration.error` | `at`, `episodeId`, `step`, `executable`, `message` |
| `episode.opened` | `at`, `episodeId`, `fingerprint` |
| `verification.completed` | `at`, `episodeId`, `check` (`initial`/`after-repair`), `passed`, `failedStep`, `failureKind`, `steps` |
| `repair.started` | `at`, `episodeId`, `branch`, `worktree`, `timeoutSeconds` |
| `repair.finished` | `at`, `episodeId`, `outcome` (`committed`/`no-change`/`failed`), `branch`, `commit`, `exitCode`, `timedOut`, `message` |
| `episode.closed` | `at`, `episodeId`, `outcome` (`succeeded`/`verification-failed`/`repair-exhausted`/`superseded`), `attemptsUsed`, `message` |

Каждый элемент `steps` в `verification.completed`: `kind`, `started`, `exitCode`, `timedOut`, `durationMs`, `outputTail`, `stdoutTail`, `stderrTail` (хвосты ограничены: каждое из этих полей — не более 8192 байт UTF-8). `episodeId` — 12 шестнадцатеричных символов. `repair.started` пишется после сохранения состояния `repairing` и до запуска команды. Для успеха в stdout печатается `VERIFICATION PASSED episode=<id>`; при провале без исправления в stderr — `VERIFICATION FAILED episode=<id> step=<kind>`; при исчерпании попытки — `REPAIR EXHAUSTED episode=<id> branch=<branch> step=<kind>`.

Как читать хвост журнала:

```powershell
Get-Content artifacts/watcher/journal.jsonl -Tail 20
Get-Content artifacts/watcher/journal.jsonl | ForEach-Object { $_ | ConvertFrom-Json } |
  Where-Object event -eq 'episode.closed' | Select-Object -Last 5 at, episodeId, outcome, attemptsUsed, message
```

Каждая строка самодостаточна; события одного эпизода связываются по `episodeId`. Для результата достаточно последнего `episode.closed` и предшествующего ему `verification.completed`/`repair.finished` с тем же `episodeId`.

## Состояние `state.json` и lock

`<stateDirectory>/state.json` — версия 1:

```json
{
  "version": 1,
  "root": "C:\\Projects\\GitHub\\FloatingWatch",
  "lastFingerprint": "<sha256 наблюдаемого снимка или null>",
  "episode": {
    "id": "<12-hex>",
    "fingerprint": "<sha256>",
    "status": "repair-exhausted",
    "attemptsUsed": 1,
    "repairBranch": "fix/auto-<UTC>-<id>",
    "repairCommit": "<40-hex или null>"
  }
}
```

`episode` может быть `null`. Статусы: `verifying`, `repairing`, `succeeded`, `repair-exhausted`, `verification-failed`. `attemptsUsed` — только 0 или 1. Неизвестное поле, неверная версия/тип/статус, чужой `root`, пустой id или отсутствующее обязательное поле приводят к `STATE ERROR: <текст>` и коду 2; файл при этом не перезаписывается, шаги и команды не запускаются.

Запись атомарная: уникальный временный файл `.state-<guid>.tmp` рядом с целевым, UTF-8 без BOM, `Flush(flushToDisk: true)`, закрытие, затем `File.Move(temp, state.json, overwrite: true)`; при любой ошибке временный файл удаляется, прежнее содержимое сохраняется. Состояние сохраняется до побочного действия: `verifying` с `attemptsUsed=0` — до `episode.opened` и проверки; `repairing` с `attemptsUsed=1` и `repairBranch` — до `repair.started` и команды; `succeeded`/`verification-failed`/`repair-exhausted` — до `episode.closed`.

Порядок запуска: каталог состояния создаётся (`Directory.CreateDirectory`), затем захватывается `<stateDirectory>/watcher.lock` с `FileMode.OpenOrCreate`, `FileAccess.ReadWrite`, `FileShare.None`, и только владелец блокировки читает `Exists`/`Load` из `state.json` и создаёт цикл. Блокировка удерживается до конца работы процесса. Второй watcher на тот же `stateDirectory` печатает `WATCHER ALREADY RUNNING`, завершается кодом 2 и не меняет `state.json` и `journal.jsonl`; первый продолжает работу. При повреждённом `state.json` lock-файл может уже существовать (он создан до чтения состояния), но после выхода с кодом 2 освобождается, и следующий захват/запуск проходит. После штатного или аварийного завершения первого процесса ОС освобождает handle, и следующий запуск возможен (сам файл lock может оставаться на диске).

Восстановление при старте:

- файла `state.json` нет — текущий отпечаток сохраняется как baseline (`lastFingerprint`, `episode=null`) без проверки;
- `lastFingerprint` отличается от текущего снимка — незавершённый эпизод закрывается `episode.closed` с `outcome=superseded`, затем открывается и проверяется новый эпизод с одной попыткой (правка, сделанная пока watcher не работал);
- отпечаток совпал и статус терминальный (`succeeded`, `repair-exhausted`, `verification-failed`) — ничего не запускается, повторных `episode.closed` и строк об ошибке нет;
- `verifying` — проверка текущего снимка возобновляется без расхода попытки; её провал затем может использовать обычную одну попытку, если `repair.command` задан;
- `repairing` — команда и git-координатор повторно не вызываются; статус сохраняется как `repair-exhausted` с `attemptsUsed=1` и прежними `repairBranch`/`repairCommit`, в журнал пишется одно `episode.closed` с `outcome=repair-exhausted` и сообщением о прерванной попытке, в stderr — одна строка `REPAIR EXHAUSTED`.
- если при вычислении снимка наблюдаемый файл или каталог временно нельзя прочитать (`IOException`, `UnauthorizedAccessException`, `NotSupportedException`), снимок считается неполным: отпечаток не вычисляется, `state.json` не перезаписывается, `lastFingerprint` не меняется, эпизод не открывается и шаги не запускаются. Watcher повторяет попытку с интервалом не реже окна debounce (с отменой по SIGINT/токену); при старте без `state.json` baseline и `watcher.started` пишутся только после первого полного снимка. После восстановления доступа полный снимок сравнивается с последним известным: те же байты не дают эпизода, изменение содержимого открывает ровно один новый эпизод. Хэш каждого файла считается отдельным `IncrementalHash` и попадает в общий отпечаток только после полного успешного чтения; неполный снимок в `RepairCoordinator` даёт `Failed` с сообщением, команда и коммит не выполняются (до попытки эпизод становится `repair-exhausted` с `attemptsUsed=1`).

## Фактические результаты этапа 04

Проверка выполнена 2026-12-22 из чистого снимка `git archive HEAD` (HEAD `d1d8a92`, до добавления этого раздела) в каталоге `C:\Users\User\AppData\Local\Temp\FloatingWatch-CleanSnapshot-04-04-41567a0f7af94b07b855f670d519b57c`. Использовался `C:\Users\User\.dotnet-sdk-11.0.100\dotnet.exe`; `dotnet --version` вывел `11.0.100`.

| Команда (из корня снимка) | Результат |
|---|---|
| `dotnet restore FloatingWatch.slnx --locked-mode --source https://api.nuget.org/v3/index.json` | код 0; восстановлены 4 проекта |
| `dotnet build FloatingWatch.slnx --no-restore -warnaserror` | код 0; 0 предупреждений, 0 ошибок |
| `dotnet test --solution FloatingWatch.slnx --no-build --no-restore --output Detailed` | код 0; `total: 150`, `failed: 0`, `succeeded: 150`, `skipped: 0`, `duration: 2m 33s 127ms` |
| `dotnet publish src/FloatingWatch.Watcher/FloatingWatch.Watcher.csproj -c Debug --no-restore -o artifacts/watcher/host` | код 0; `artifacts\watcher\host\FloatingWatch.Watcher.exe` существует |

В чистом прогоне присутствовали и прошли все группы тестов watcher: `WatcherProcessTests` (например, `WatcherVerifiesSingleCodeEditOnceAndReportsResult`, `EpisodeAndAttemptSurviveRestart`, `InterruptedRepairReportsStableFailureOnce`), `WatcherRepairTests` (`FailedVerificationRepairsInSeparateBranchAndRetestSucceeds`), `WatcherEpisodeStateTests` (`StateStoreRoundTripsAndWritesAtomically`), `WatcherChangeDetectionTests` (`WatchFilterAcceptsOnlyConfiguredSourcePaths`), `WatcherConfigurationTests` (`DefaultConfigSynthesizesLockedRestoreBuildAndTest`), `WatcherVerificationTests` (`PositiveMSTestSummaryIsSuccess`, `ZeroDiscoveredTestsFailAsNoTestsAndUseSingleAttempt`, `VerificationTimeoutKillsProcessTree`, `MissingStepExecutableStopsWithConfigurationError`). Пропусков нет.

Ручной smoke-запуск опубликованного exe: `C:\Users\User\AppData\Local\Temp\FloatingWatch-CleanSnapshot-04-04-41567a0f7af94b07b855f670d519b57c\artifacts\watcher\host\FloatingWatch.Watcher.exe watch --config watcher.json` в отдельном временном git-репозитории `C:\Users\User\AppData\Local\Temp\FloatingWatch-Smoke04-04-e7950c55ec104f91a4f91e29a139a0f3`. Заглушки шагов — `.cmd`-скрипты (не настоящий dotnet): restore/build завершались кодом 0, test печатал многострочный `Test run summary: Failed!` (`total: 1`, `failed: 1`, `succeeded: 0`, `skipped: 0`) и возвращал 1. Заглушка команды исправления меняла `src/Sample.cs` в отдельном worktree на содержимое без исправления и выходила с кодом 0.

- Временный репозиторий: начальный коммит `main` — `366b115fd21f9c149784ebbe8a318b0a00e249de`; после запуска watcher внешняя правка `src/Sample.cs` (`Value = 42`) осталась на месте, `HEAD`/ветка `main` не изменились, `git status --porcelain` до и после одинаков — ` M src/Sample.cs`.
- Заглушка repair вызвана ровно один раз; маркер шагов содержит `restore`, `build`, `test` дважды (начальная и повторная проверка); в журнале два `verification.completed`: `check=initial` и `check=after-repair`, оба `passed=false`, `failedStep=test`, `failureKind=exit-code`.
- `repair.finished`: `outcome=committed`, `exitCode=0`, `timedOut=false`; ветка `fix/auto-20261222-111232-43ef538d4715`, коммит `c78076b4b7e579ee3aed0444da579cbeb4e05fe9`. Ветка существует только во временном репозитории; `git rev-list --count main..fix/auto-…` = 1, `git merge-base --is-ancestor fix/auto-… main` вернул 1; `git worktree list` содержит только основной worktree.
- `episode.closed`: `outcome=repair-exhausted`, `attemptsUsed=1`, сообщение `REPAIR EXHAUSTED episode=43ef538d4715 branch=fix/auto-20261222-111232-43ef538d4715 step=test`; в stderr ровно одна строка с тем же текстом, stdout пуст.
- Watcher был остановлен после получения `episode.closed`; после остановки процессов `FloatingWatch.Watcher` не осталось. Основное рабочее дерево FloatingWatch smoke-запуск не изменял (его временные каталоги остаются под `%TEMP%` для просмотра).

Пример строки журнала из smoke-запуска:

```jsonl
{"event":"episode.closed","at":"2026-12-22T11:12:32.7747330Z","episodeId":"43ef538d4715","outcome":"repair-exhausted","attemptsUsed":1,"message":"REPAIR EXHAUSTED episode=43ef538d4715 branch=fix/auto-20261222-111232-43ef538d4715 step=test"}
```

Человеческая проверка из плана (прочитать этот документ, пример журнала и временный репозиторий, принять решение о ревью ветки исправления) не выполнялась — она остаётся человеку.

## После исправлений WR-01–WR-04

Проверка выполнена 2026-12-22 на коде HEAD `f6c7ec90bebaf6d195247b3e4b610c046dce6071` (обновление этого документа в проверке не участвует). Использовался закреплённый SDK `C:\Users\User\.dotnet-sdk-11.0.100\dotnet.exe`; `dotnet --version` вывел `11.0.100`. Команды выполнялись из корня репозитория.

| Команда | Результат |
|---|---|
| `dotnet restore FloatingWatch.slnx --locked-mode --source https://api.nuget.org/v3/index.json` | код 0; восстановлены все 4 проекта |
| `dotnet build FloatingWatch.slnx --no-restore -warnaserror` | код 0; 0 предупреждений, 0 ошибок |
| `dotnet test --solution FloatingWatch.slnx --no-build --no-restore --output Detailed` | код 0; `total: 157`, `failed: 0`, `succeeded: 157`, `skipped: 0`, `duration: 3m 39s 364ms` |

Полный прогон включал регрессии WR-01–WR-04, и все они прошли: `LateSecondWatcherReadsTerminalStateOnlyAfterAcquiringLock`, `SnapshotFingerprintIsIncompleteWhenWatchedFileCannotBeRead`, `RepairCoordinatorRefusesIncompleteSnapshotWithoutRunningCommand`, `ExclusiveWatchedFileReadFailureDoesNotOpenEpisodeUntilContentChanges`, `DirectoryCreatedAfterStartIsWatchedRecursively`, `LongOutputWithoutNewlinesIsBoundedInBytesAndBothStreamsDrain`, `BoundedOutputTailKeepsOnlyByteLimit`, а также прежние `WatcherProcessTests`, `WatcherVerificationTests`, `WatcherRepairTests`, `WatcherEpisodeStateTests`, `WatcherChangeDetectionTests` и `WatcherConfigurationTests`. Пропусков нет.
