# Phase 4: Фоновая проверка изменений — карта паттернов

**Mapped:** 2026-12-22
**Основание:** `04-CONTEXT.md`; `RESEARCH.md` для этапа 4 не создавался (исследование пропущено). Дополнительно проверены фактические файлы репозитория, существующие исходники и тесты.
**Область:** AUTO-01 и AUTO-02. Новый watcher/CLI живёт вне WPF-приложения; поведение часов, SAVE-04, RUN-01, сравнение запусков и README в этап не входят.

> Имена новых файлов и проектов ниже — возможные места реализации, а не зафиксированный контракт. `04-CONTEXT.md` оставляет планировщику выбор структуры, способа запуска, контракта команды исправления и формата отчёта.

## Классификация областей

| Возможная область (имя не зафиксировано) | Роль | Поток данных | Ближайший tracked-аналог | Качество |
|---|---|---|---|---|
| Новый исполняемый проект watcher, например `src/FloatingWatch.Watcher/` или `tools/FloatingWatch.Watcher/` | composition root / CLI | аргументы и конфигурация → создание зависимостей → цикл наблюдения → результат для оркестратора | `src/FloatingWatch.Core/FloatingWatch.Core.csproj`; `src/FloatingWatch.Core/ClockTime.cs`; запуск WPF в `src/FloatingWatch/App.xaml` | partial: есть минимальный не-WPF проект и ручная инъекция зависимостей, но нет CLI или фоновой службы |
| Ядро watcher: наблюдение, debounce, эпизод, лимит исправлений | domain / event-driven service | событие файловой системы → нормализованная правка → эпизод → проверка → попытка исправления → итог | `src/FloatingWatch/SettingsSaveCoordinator.cs`; инъекция времени в `src/FloatingWatch.Core/ClockTime.cs` | partial: есть только coalescing и версионирование операций, но нет `FileSystemWatcher`, debounce и модели эпизода |
| Долговременное состояние watcher и журнал эпизодов | repository / state | загрузка состояния → переход → атомарная запись → восстановление после перезапуска | `src/FloatingWatch.Core/SettingsStore.cs`; модель `src/FloatingWatch.Core/WatchSettings.cs` | partial: пригоден как образец атомарной записи, но жизненный цикл и схема другие |
| Запуск сборки, тестов и внешней команды исправления | infrastructure / process adapter | спецификация команды → дочерний процесс → код выхода, stdout/stderr → результат проверки или исправления | `tests/FloatingWatch.Tests/SettingsProcessTests.cs` (только тестовый запуск готового exe) | none для production; partial для техники запуска процесса |
| Изоляция исправления в Git | infrastructure / VCS adapter | запрос на исправление → отдельная ветка/worktree → коммит → ветка для ревью | отсутствует | none |
| Конфигурация watcher и внешней команды | configuration model / validation | файл или аргументы → проверенные параметры → зависимости watcher | `src/FloatingWatch.Core/SettingsStore.cs`, `WatchSettings.cs` (только как пример JSON и валидации); `.planning/config.json` не является runtime-конфигурацией; `global.json` задаёт только SDK | none для конфигурации watcher |
| Отчёт, журнал и уведомление оркестратора | output adapter / reporting | результат проверки и перехода эпизода → читаемая запись/артефакт/уведомление | отсутствует; `docs/handoffs/*.md` — ручные отчёты, а не runtime-журнал | none |
| Модульные и сценарные тесты watcher | tests | временное дерево, управляемое время и заглушка команды → наблюдаемые переходы и вызовы | `ClockTimeTests.cs`, `SettingsStoreTests.cs`, `SettingsProcessTests.cs` | role-match; сценарный процессный тест — partial |
| `tests/FloatingWatch.Tests/FloatingWatch.Tests.csproj` | test project wiring | ссылки на проекты → компиляция и обнаружение тестов | сам файл; `src/FloatingWatch/FloatingWatch.csproj` | exact для существующей схемы; решение о новом тестовом проекте не зафиксировано |
| `FloatingWatch.slnx` | solution/build entry | перечисление проектов → restore/build/test | сам файл | exact для включения нового проекта в штатную сборку |
| `docs/BUILD.md` | build documentation | команды запуска и проверки для участника/оркестратора | сам файл | exact, если планировщик решит документировать watcher здесь; README отложен до этапа 5 |
| `.gitignore` | repository hygiene | исключение артефактов и состояния из Git | сам файл | partial: общие правила сборки и журналов есть, путей watcher ещё нет |

## Существующие точки опоры

### Отдельный не-WPF проект и ручная инъекция зависимостей

`src/FloatingWatch.Core/FloatingWatch.Core.csproj:1-7` — минимальный SDK-проект без WPF:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net11.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>
</Project>
```

`src/FloatingWatch.Core/ClockTime.cs:6-18` показывает принятую в репозитории ручную инъекцию вместо контейнера DI:

```csharp
private readonly TimeProvider _timeProvider;

public ClockTime(TimeProvider timeProvider)
{
    ArgumentNullException.ThrowIfNull(timeProvider);
    _timeProvider = timeProvider;
}
```

`src/FloatingWatch/App.xaml:1-5` запускает только WPF-окно через `StartupUri="MainWindow.xaml"`. Это не точка подключения watcher. Для нового исполнителя ближайшая структурная опора — отдельный SDK-проект, зависимые сервисы которого передаются явно. Часы, их `MainWindow` и `App.xaml` менять для фоновой проверки не требуется.

`src/FloatingWatch/MainWindow.xaml.cs:84-104` дополнительно показывает разделение production-сборки и тестового конструктора: путь к настройкам создаётся в `CreateSettingsStore()`, а `TimeProvider` и `ISettingsStore` можно заменить. Тот же приём применим к часам, путям, Git и исполнителю команд watcher; готовой абстракции для последних нет.

### Объединение запросов и последовательная обработка

`src/FloatingWatch/SettingsSaveCoordinator.cs:45-69,92-150` — не watcher, а координатор сохранения настроек, однако в нём есть близкий по задаче приём: запросы схлопываются до последнего снимка, а запись не запускается повторно, пока предыдущая не завершилась:

```csharp
_latest = snapshot;
_version = version;
_changed |= changed;
_requested = true;
if (PendingSave.IsCompleted)
{
    ...
    PendingSave = _dispatcher.InvokeAsync<Task>(DrainAsync).Task.Unwrap();
}
```

```csharp
while (_requested && _latest is not null)
{
    _requested = false;
    ... await _store.SaveAsync(snapshot); ...
}
```

Это подтверждает, что в проекте уже разделяют постановку запроса, фактическую работу и учитывают незавершённую операцию. Переносить код напрямую нельзя: здесь нет файловых событий, временного окна тишины, различия внешней и собственной правки, эпизода, лимита и устойчивого сбоя. Для детерминированного debounce/timeout ближайшая опора — уже используемый `TimeProvider`; `ClockTimeTests.cs:16-19` и `ClockWindowTests.cs:241+` показывают его подмену в тестах.

### Атомарная запись состояния

`src/FloatingWatch.Core/SettingsStore.cs:9-17,152-238` даёт образец сериализованного доступа и безопасной записи: отдельный временный файл рядом с целевым, сброс на диск, замена и удаление временного файла в `finally`:

```csharp
string temporaryPath = Path.Combine(directory, $".{Guid.NewGuid():N}.tmp");
...
using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
{
    ...
    stream.Flush(flushToDisk: true);
}
...
File.Replace(temporaryPath, _settingsPath, null);
...
finally
{
    if (ownsTemporaryFile)
        File.Delete(temporaryPath);
}
```

`SettingsStoreTests.cs:153-228` проверяет блокировку, коллизию первой записи, сохранность старых байтов и очистку временного файла при сбое. Это полезные сценарии для собственного хранилища состояния watcher, но не готовое решение: D-03 требует, чтобы перезапуск процесса не сбрасывал лимит эпизода, тогда как `SettingsStore` — хранилище пользовательских настроек часов. Расширять `WatchSettings` или менять путь `%APPDATA%\WinWatch\settings.json` ради служебного состояния нельзя: это изменило бы контракт фазы 3 и поведение часов.

## Проверка изменений и сборка

Единственная существующая процедура сборки описана в `docs/BUILD.md:9-18`:

```powershell
dotnet --version
dotnet restore FloatingWatch.slnx --locked-mode
dotnet build FloatingWatch.slnx --no-restore -warnaserror
dotnet test --solution FloatingWatch.slnx --no-build --no-restore --output Detailed
```

Для фоновой проверки важны три факта из окружения:

- `global.json:1-9` закрепляет SDK `11.0.100` с `rollForward: disable` и runner `Microsoft.Testing.Platform`.
- По `04-CONTEXT.md`, `dotnet` из `Program Files` сообщает версию `11.0.101` и для проекта не подходит. Рабочий SDK установлен в `C:\Users\User\.dotnet-sdk-11.0.100`; `C:\Users\User\.dotnet-sdk-11.0.100\dotnet.exe --version` в этом дереве выводит `11.0.100`. Наблюдатель и команды, которые он запускает, должны использовать этот SDK явно либо настраивать окружение так, чтобы выбирался именно он.
- Полный прогон занимает около 30 секунд и содержит STA/WPF-сценарии и запуск реального дочернего exe. Поэтому проверка watcher должна идти последовательно: один запуск сборки/тестов на эпизод, без параллельного тестового прогона того же дерева. В собственной проверке watcher должен собрать изменённый код, а `--no-build` имеет смысл только для тестов уже выполненной свежей сборки.

Команда проверки из `docs/BUILD.md` использует `--no-restore`; это не готовый протокол фоновой проверки. Вопрос о необходимости restore и о трактовке падения сборки или отсутствия обнаруженных тестов в `04-CONTEXT.md` оставлен планировщику. Готового скрипта сборки, обёртки над `dotnet` или CI в дереве нет.

## Дочерние процессы и зависший исполнитель

В production-коде репозитория нет `Process.Start`. Единственный пример — `tests/FloatingWatch.Tests/SettingsProcessTests.cs:86-100`:

```csharp
var startInfo = new ProcessStartInfo(exePath)
{
    UseShellExecute = false,
    WorkingDirectory = Path.GetDirectoryName(exePath)!
};
startInfo.Environment["APPDATA"] = profile;
process = Process.Start(startInfo)
    ?? throw new InvalidOperationException($"{name}: the built clock did not start.");
```

Он запускает именно собранный exe часов в изолированном профиле. В том же helper (`:22-23,126-170,221-240`) есть ожидание с ограничением времени, опрос состояния, проверка раннего завершения процесса и обязательное завершение/освобождение процесса и временного дерева в `finally`. Это хорошая опора для сценарных тестов нового CLI и заглушки команды исправления, но не реализация production-адаптера: у него нет таймаута внешней команды, фиксации stdout/stderr, политики отмены, идентификации собственной правки или решения о коде выхода.

`04-CONTEXT.md` (D-01) требует внешнюю команду исправления из конфигурации; её контракт, аргументы либо переменные окружения и таймаут не зафиксированы. Готового протокола или скрипта-образца для такой команды нет.

## Ветки, worktree и собственные правки

Автоматизации Git в production-коде нет. В дереве нет готового adapter для создания ветки/worktree, коммита, определения собственных изменений или проверки чистоты рабочего дерева. Ближайшее правило — не код, а решение D-02 из `04-CONTEXT.md` и `01-CONTEXT.md:39` (D-14): интеграция результата требует явного одобрения пользователя, даже в режиме YOLO.

Следовательно, план должен явно спроектировать:

- отдельную ветку исправления и способ не коммитить её в текущую ветку и не сливать автоматически;
- техническую изоляцию, если выбран отдельный worktree;
- признак, по которому watcher отличает собственную правку от новой внешней: только внешняя правка после исчерпания бюджета открывает новый эпизод;
- сохранение признака эпизода/лимита между запусками, поскольку сам перезапуск watcher бюджет не сбрасывает.

Ни один из этих механизмов нельзя «позаимствовать» из `SettingsSaveCoordinator` или тестового helper: там нет Git и эпизодов.

## Конфигурация, отчёт и уведомление

Отдельного конфигурационного файла, загрузчика настроек watcher, логгера или отчётного артефакта нет. Существующие близкие форматы имеют другое назначение:

- `SettingsStore` и `WatchSettings` — JSON-настройки самих часов с repair-семантикой; это не конфигурация фоновой службы.
- `.planning/config.json` — настройки GSD-процесса (`workflow`, `git`, `ship`), а не runtime-конфигурация продукта. `04-CONTEXT.md` допускает хранить там команду исправления, но готового чтения этого файла приложением нет.
- `docs/BUILD.md` и `docs/handoffs/*/*.md` — человекочитаемая документация и отчёты ролей, а не структурированный журнал исполнения.
- `.gitignore:10-57` уже исключает каталоги сборки и типовые журналы/результаты тестов, но не содержит путей состояния или отчётов watcher. Если артефакты будут создаваться внутри наблюдаемого рабочего дерева, их нужно исключить из наблюдения и решить вопрос их хранения в Git.

Контракт отчёта и канал уведомления оркестратора — открытый выбор планировщика. Из кода следует только ограничение: запись отчёта не должна выглядеть как внешняя правка кода и провоцировать новый эпизод. Подробнее это отмечено в `.planning/research/PITFALLS.md:19-20`.

## Паттерны тестирования watcher

`tests/FloatingWatch.Tests/FloatingWatch.Tests.csproj:1-14` использует `MSTest.Sdk/4.5.3`, `net11.0-windows`, `UseWPF=true`, lock-файл и ссылки на Core/WPF. Тесты применяют `[TestMethod]`, `[DataRow]`, `Assert.*`; например, `ClockTimeTests.cs:10-21` и `SettingsStoreTests.cs:40-56,153-228`.

Для файловых тестов уже принят временный каталог на сценарий (`SettingsStoreTests.cs:11-20`):

```csharp
internal sealed class TemporarySettingsProfile : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("FloatingWatch-");
    internal string SettingsPath => Path.Combine(_directory.FullName, "settings.json");
    ...
    public void Dispose() => _directory.Delete(recursive: true);
}
```

В тестах watcher временное дерево должно играть роль наблюдаемого репозитория и рабочего дерева, а внешняя команда исправления — быть детерминированной заглушкой. Сценарий из `04-CONTEXT.md`: внешняя правка → один прогон сборки/тестов; падение → один вызов заглушки и коммит только в отдельную ветку → повторная проверка; повторное падение → отсутствие новых попыток до новой внешней правки; собственная правка и повторные события не открывают новый эпизод.

**Обязательный контекст параллелизма.** В `tests/FloatingWatch.Tests/ClockWindowTests.cs:9` стоит атрибут уровня сборки `[assembly: DoNotParallelize]`; `SettingsProcessTests.cs:14-16` дополнительно помечен `[DoNotParallelize]`. Это относится ко всей существующей тестовой сборке: её WPF/STA тесты и запуск реального exe не идут параллельно. Если тесты watcher добавить в этот проект, они унаследуют последовательный режим. Отдельный тестовый проект такого атрибута не унаследует, а его сценарии всё равно должны быть согласованы с уже идущим тестовым прогоном того же дерева. Сценарный тест, который запускает background watcher против настоящего репозитория, может рекурсивно запустить тот же `dotnet test`; изоляция во временном дереве и заглушки здесь не просто удобство, а необходимое условие воспроизводимости.

## Wiring проекта и решения, которых нет в коде

- `FloatingWatch.slnx:1-9` сейчас перечисляет только Core, WPF и существующий тестовый проект. При добавлении нового проекта его нужно осознанно включить в solution либо в цепочку ссылок, иначе штатные `restore/build/test --solution FloatingWatch.slnx` его не увидят. Для отдельного исполняемого проекта без тестового adapter это также влияет на то, что именно обнаружит `dotnet test`.
- `FloatingWatch.Tests.csproj:10-13` сейчас ссылается на Core и WPF. Если ядро watcher будет отдельной библиотекой, тестам понадобится явная ссылка на неё; если логика останется внутри нового exe, это решение нужно зафиксировать в плане.
- Нет `Directory.Build.props`, `Directory.Build.targets`, `NuGet.config`, `.github` или общего lock-файла решения. Локальная конфигурация каждого `.csproj` — существующий образец; не следует предполагать централизованные пакеты или CI, которых нет.

Паттерны не отвечают на вопросы, оставленные в `04-CONTEXT.md` на усмотрение планирования: какие каталоги и расширения наблюдать, как объединять серию записей, когда изменения пришли во время проверки, каков контракт внешней команды, как сообщать результат, считать ли поводом для попытки падение сборки или отсутствие тестов и как технически изолировать исправление. Это открытые решения плана, а не скрытые соглашения кодовой базы.

## Нет аналога

В отслеживаемом коде отсутствуют: watcher или служба наблюдения, `FileSystemWatcher`, debounce/очередь эпизодов, модель лимита с устойчивым состоянием, production-запуск дочерних процессов, внешняя команда исправления, Git-интеграция, различение собственных и внешних правок, логгер/отчётность/уведомитель, CLI-конфигурация watcher, отдельный проект фоновой проверки, скрипты запуска и CI. Эти части надо проектировать с нуля по D-01–D-03 и требованиям AUTO-01/AUTO-02.

## Metadata

**Проверенный scope:** tracked-файлы репозитория (`git ls-files`), `src/FloatingWatch.Core`, `src/FloatingWatch`, `tests/FloatingWatch.Tests`, `FloatingWatch.slnx`, `global.json`, `.planning/config.json`, `.planning/research/{ARCHITECTURE,PITFALLS,STACK}.md`. Команда `git status --short` до создания артефакта была пустой. Исходники и тесты не изменялись.

**Проверки окружения:** `C:\Users\User\.dotnet-sdk-11.0.100\dotnet.exe` существует и возвращает `11.0.100`; корневых `Directory.Build.props`, `Directory.Build.targets`, `NuGet.config` и `.github` нет.
