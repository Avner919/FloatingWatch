# FloatingWatch · Сборка и проверка на Windows 11

## Подготовка снимка

Используйте снимок и полные SHA ролей из [заключения WPF](handoffs/01/wpf.md). Выполняйте команды из корня снимка с `FloatingWatch.slnx` и `global.json`. Для сборки нужен .NET SDK 11.0.100 с поддержкой Windows Desktop. Для первой загрузки пакетов нужен доступ к источнику NuGet.

Проверьте, что в снимке присутствуют встроенный `src/FloatingWatch/Fonts/Comforter-Regular.ttf`, лицензия OFL и закреплённые файлы зависимостей. Сверьте происхождение шрифта и контрольную сумму с данными исходной сборки. Устанавливать Comforter в Windows не требуется.

## Сборка и тесты

```powershell
dotnet --version
dotnet restore FloatingWatch.slnx --locked-mode
dotnet build FloatingWatch.slnx --no-restore -warnaserror
dotnet test --solution FloatingWatch.slnx --no-build --no-restore --output Detailed
```

После каждой команды проверьте код завершения. При ошибке остановите проверку снимка и сохраните вывод. В подробном отчёте должны присутствовать тесты времени, `ClockWindowTests`, `WindowPlacementTests` и `SettingsWindowTests`. Отдельно проверьте отсутствие пропусков и зависаний STA. Для оконных сценариев используйте интерактивный рабочий стол Windows 11.

Для проверки публикации выполните следующую команду.

```powershell
dotnet publish src/FloatingWatch/FloatingWatch.csproj -c Release --no-restore -o .artifacts/publish
```

Проверьте наличие лицензии OFL в комплекте поставки. Шрифт загружается из ресурса приложения.

## Запуск

```powershell
dotnet run --project src/FloatingWatch/FloatingWatch.csproj --no-build
```

Для проверки опубликованной версии после закрытия первой копии запустите `.artifacts\publish\FloatingWatch.exe`.

## Запуск одного экземпляра (RUN-01)

В одном сеансе пользователя Windows может работать только одна копия часов. Первая копия показывает часы как обычно. Повторный запуск `FloatingWatch.exe` в том же сеансе того же пользователя (включая одновременный старт двух процессов) тихо завершается с кодом 0: вторая копия не создаёт окон, диалогов и сообщений, ничего не пишет в stdout/stderr, не читает и не пишет `%APPDATA%\WinWatch\settings.json`, ничего не меняет в первой копии (окно, позиция, размер, настройки) и не активирует её.

Блокировка — именованный мьютекс `Local\FloatingWatch.Instance.<sessionId>.<SID>` в локальном пространстве имён. Идентификатор сеанса берётся у текущего процесса, SID — у текущего пользователя Windows. Поэтому другой сеанс или другой пользователь может запустить свои часы; машинно-глобальной (`Global\`) блокировки нет. Проверка выполняется в `App.OnStartup` до создания `MainWindow` и до обращения к настройкам; `StartupUri` из `App.xaml` удалён.

Штатное закрытие окна или `Exit` освобождает мьютекс в `App.OnExit`, после чего следующая копия сразу запускается без задержки и ручного сброса. При аварийном завершении (в том числе `Kill`) ОС закрывает handle и имя исчезает; следующий запуск также разрешён. Временных lock-файлов в `%APPDATA%` нет.

Переменная окружения `FLOATINGWATCH_TEST_INSTANCE_SCOPE` читается только в Debug-сборке и только для изоляции автоматических тестов (допустимы латинские буквы, цифры и дефис, не длиннее 64 символов; неверное значение игнорируется). Release-сборка эту переменную не читает, и обойти запрет ею нельзя; суффикс не принимается из аргументов командной строки.

Публикация Release:

```powershell
dotnet publish src/FloatingWatch/FloatingWatch.csproj -c Release --no-restore -o .artifacts/publish
```

Ручной чек-лист (используйте временный `APPDATA`, чтобы не менять профиль пользователя; для изоляции тестов в Debug-сборке можно задать уникальный `FLOATINGWATCH_TEST_INSTANCE_SCOPE`):

- [ ] Запустите первую копию: появляются часы, `%APPDATA%\WinWatch\settings.json` создаётся/читается как обычно.
- [ ] Запустите вторую копию в том же сеансе с тем же `APPDATA`: процесс завершается с кодом 0 за доли секунды, не показывает окон/диалогов/сообщений, stdout и stderr пусты, файл настроек побайтно тот же, первая копия и её границы не изменились.
- [ ] Запустите две копии почти одновременно: выживает ровно одна, у неё единственная пара окон часов, вторая завершается кодом 0 без окон.
- [ ] Закройте первую копию штатно (`Exit`/закрытие окна) и сразу запустите новую — окна часов появляются без задержки и ручного сброса.
- [ ] Запустите копию, завершите её аварийно (`Stop-Process -Id <pid> -Force` / `Kill`) и сразу запустите новую — окна появляются без задержки.
- [ ] (Для ручной проверки Release-защиты) Соберите Release, запустите первую копию, затем вторую с другим значением `FLOATINGWATCH_TEST_INSTANCE_SCOPE`: в Release вторая всё равно выходит с кодом 0 без окон.
- [ ] Другой сеанс/пользователь Windows (если доступен) запускает свои часы независимо; автоматически это не проверяется (см. ниже).

RUN-01 реализован после завершения обоих замеров SAVE-04 и их интеграции по 05-06; в сравнение запусков и в числа замеров он не входит (D-17). Файлы `docs/benchmarks/05/**`, `comparison.json` и `run.json` этим планом не изменялись.

## Фоновая проверка изменений

Фоновый watcher и его контракт описаны в [docs/WATCHER.md](WATCHER.md). Публикация и запуск из копии вне выходного каталога решаемой сборки:

```powershell
dotnet publish src/FloatingWatch.Watcher/FloatingWatch.Watcher.csproj -c Debug --no-restore -o artifacts/watcher/host
artifacts\watcher\host\FloatingWatch.Watcher.exe watch --config watcher.json
```

Запущенный exe нельзя перезаписать: проверка пересобирает решение, включая watcher, поэтому запускайте его из `artifacts\watcher\host`, а не из `src\FloatingWatch.Watcher\bin`. После изменения исходников watcher опубликуйте его заново и перезапустите вручную. Подробности о конфигурации, журнале, состоянии и команде исправления — в [docs/WATCHER.md](WATCHER.md).

## Фактические результаты

Результаты сборки, тестов и проверок рабочего стола для каждого SHA фиксирует оркестратор в [заключении WPF](handoffs/01/wpf.md). Этот документ описывает процедуру. Сборка и интерактивные проверки патча в рамках роли WPF не запускались.

## Ожидает самостоятельной оценки

Для проверки масштаба используйте основной монитор с масштабом 100%. Для проверки переноса подключите второй монитор с другим масштабом, например 125% или 150%, и расположите его слева от основного в настройках Windows. Если оборудование или режим сна недоступны, отметьте соответствующий пункт как непроверенный.

- [ ] Запустите приложение в системе без установленного Comforter. Сразу отображается местное время `HH:mm` без секунд. Четыре чёрные цифры и двоеточие имеют светлый контур. На светлых и тёмных обоях видны сами обои между глифами.
- [ ] При 100% окно занимает 180 × 76 физических пикселей. От верхней и правой границ рабочей области основного экрана остаётся по 24 пикселя. Рамки нет.
- [ ] Сравните показания до и после перехода 11:59 → 12:00. Ячейки цифр и двоеточие остаются на месте. Для воспроизводимой проверки времени используйте также тесты с управляемым `TimeProvider`.
- [ ] Переведите компьютер в сон минимум до следующей минуты. После пробуждения показания совпадают с местным временем Windows.
- [ ] Откройте обычное окно поверх рабочего стола. Часы остаются видимыми. На панели задач и в Alt+Tab отсутствуют обе части окна часов.
- [ ] Начните перетаскивание за цифру, затем за пустой промежуток и прозрачный край. Во всех случаях окно следует за указателем без начального скачка. Вне прямоугольника часов щелчок получает расположенное под ним приложение.
- [ ] При инструментальной проверке сравните `GetWindowRect` обоих HWND. Их границы совпадают. В пустом участке `WindowFromPoint` возвращает один из этих HWND. Внешний вид фона на этом участке совпадает с фоном до запуска часов.
- [ ] Перетащите часы между экранами с разным DPI в обе стороны. При движении можно пересекать границы. После отпускания у каждого края и угла часы полностью попадают в ближайшую рабочую область. При отпускании внутри неё дополнительного сдвига нет.
- [ ] Прервите перетаскивание переключением на другое приложение. После потери захвата движение мыши без нажатой кнопки не перемещает часы.
- [ ] Нажмите правую кнопку на цифре и на прозрачном участке. После отпускания у указателя появляется одно меню с двумя пунктами `Settings…` и `Exit`.
- [ ] Откройте `Settings…` у каждой границы экрана. Окно располагается рядом с часами, оба окна видны. При недостатке места содержимое настроек доступно через прокрутку.
- [ ] В окне `Settings` отключены `Theme`, `Digit opacity`, `Size`, `Always on top`, `Time format`. Видно пояснение `These settings are unavailable in this release.` Кнопка `Close` активна.
- [ ] Оставьте настройки открытыми до смены минуты. Время обновляется. Перетаскивание часов и повторное открытие меню заблокированы.
- [ ] Закройте настройки через `Close`, повторно откройте и закройте системной кнопкой ×. После каждого закрытия снова работают перетаскивание и меню.
- [ ] Выберите `Exit`. Часы исчезают, процесс завершается, и расположенное под ними окно снова принимает ввод по всей площади.

## Решение по WPF

Сверьте полный SHA кандидата с заключением. Ответьте «Одобряю WPF» с полным SHA или «Отклоняю WPF» с полным SHA и замечаниями. Для замечаний укажите масштаб экрана, положение часов и шаги воспроизведения. История решений хранится отдельно для каждого кандидата.

## Фактические результаты RUN-01

Проверка выполнена 2026-12-22. Проверяемый код — `ae8f9281f791214a42ce93531a71731543dbbc88` (HEAD до коммита этой документации). Закреплённый SDK: `C:\Users\User\.dotnet-sdk-11.0.100\dotnet.exe`, `dotnet --version` → `11.0.100`.

Чистый снимок: `git archive HEAD` (zip sha256 `E96B7136…0746`) распакован в новый пустой каталог `C:\Users\User\AppData\Local\Temp\fw05-benchmark\baseline\run-01-final`; все команды выполнялись из его корня.

| Команда | Результат |
|---|---|
| `dotnet --version` | код 0; `11.0.100` |
| `dotnet restore FloatingWatch.slnx --locked-mode --source https://api.nuget.org/v3/index.json` | код 0; восстановлены 4 проекта |
| `dotnet build FloatingWatch.slnx --no-restore -warnaserror` | код 0; 0 предупреждений, 0 ошибок |
| `dotnet test --solution FloatingWatch.slnx --no-build --no-restore --output Detailed` | код 0; `total: 214`, `failed: 0`, `succeeded: 214`, `skipped: 0`, `duration: 3m 17s 789ms` |
| `dotnet publish src/FloatingWatch/FloatingWatch.csproj -c Release --no-restore -o .artifacts/publish` | код 0; `.artifacts\publish\FloatingWatch.exe` (74 240 байт, sha256 `BDB14AE4…F344`) |

Пропусков нет. В полном прогоне прошли все 13 SingleInstance-тестов: процессные `SecondInstanceExitsQuietlyWithoutTouchingFirstOrSettings`, `SecondInstanceCannotSeeOrChangeFirstInstanceWindowState`, `SecondInstanceExitsQuietlyWhileFirstSettingsFileIsExclusivelyLocked`, `SimultaneousLaunchesLeaveExactlyOneInstance`, `CrashReleasesLockImmediately`; юнит-тесты `BuildNameUsesLocalNamespaceAndExplicitSessionAndUserScope`, `BuildNameIsStableForSameScopeAndDiffersForSessionOrUser`, `BuildNameWithExplicitScopeDoesNotDependOnEnvironment`, `CurrentNameUsesCurrentSessionUserSidAndDebugTestScope`, `UnsafeOrOversizedDebugTestScopeIsIgnored`, `TryAcquireRejectsSecondOwnerUntilDisposedAndAllowsReacquire`, `DistinctSessionOrUserNamesAreIndependent`, `LockPrimitiveDoesNotCreateFilesOrSettings`. Регрессии SAVE-04 из интегрированного победителя прошли в том же прогоне, в том числе `ExitAndRelaunchRestoreBothSavedDimensionsAtSameDpi`, `TooLargeSavedSizeIsFittedPersistedAndDoesNotGrowOnLargerScreen`, `ExtremeAspectSizeFitsToPersistableDipAndSurvivesRelaunch`, `ClosingClockWithOpenSettingsPersistsSelectedSize` и `RestoredNonPresetSizeIsExactAndSizeControlHasNoFalseSelection`.

Release smoke (тот же чистый снимок, опубликованный `.artifacts\publish\FloatingWatch.exe`, временный `APPDATA`): первая копия открыла часы (PID 6828, окна `0x13D070C`/`0x1A5070E`, rect `1844,24,2024,100`). Вторая копия с другим значением `FLOATINGWATCH_TEST_INSTANCE_SCOPE` (`release-scope-b` против `release-scope-a`) в том же сеансе завершилась кодом 0 (PID 21452), stdout длины 0, stderr длины 0, видимых окон 0; первая осталась жива, её окна и байты `settings.json` не изменились. После `CloseMainWindow` первая завершилась кодом 0, следующая копия сразу открыла окна. Тот же smoke на Release-публикации из рабочего дерева (исходники `ae8f928`) дал те же результаты: вторая PID 23900 завершилась кодом 0 с пустыми stdout/stderr и без окон, первая PID 8608 осталась жива, настройки не изменились, после закрытия запуск прошёл.

Не проверено автоматически: реальный запуск из другого сеанса Windows или под другим пользователем — в этом окружении он недоступен. Различие имён по `sessionId` и SID и отсутствие `Global\` доказаны юнит-тестами; боевое имя использует `Process.GetCurrentProcess().SessionId` и SID из `WindowsIdentity.GetCurrent().User`. Тестами и smoke подтверждены повторный и одновременный запуск, эксклюзивно занятый `settings.json`, неизменность первой копии и её настроек, запуск после `Exit`, закрытия окна и `Kill`, а также игнорирование тестовой переменной в Release.
