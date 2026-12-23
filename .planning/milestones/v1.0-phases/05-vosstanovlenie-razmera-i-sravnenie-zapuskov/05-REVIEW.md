---
phase: 05-vosstanovlenie-razmera-i-sravnenie-zapuskov
reviewed: 2026-12-22T18:20:00Z
depth: standard
files_reviewed: 23
files_reviewed_list:
  - src/FloatingWatch.Core/SettingsStore.cs
  - src/FloatingWatch.Core/WatchSettings.cs
  - src/FloatingWatch.Watcher/ProcessCommand.cs
  - src/FloatingWatch.Watcher/Program.cs
  - src/FloatingWatch.Watcher/RepairCoordinator.cs
  - src/FloatingWatch.Watcher/WatchScope.cs
  - src/FloatingWatch.Watcher/WatcherLoop.cs
  - src/FloatingWatch/App.xaml
  - src/FloatingWatch/App.xaml.cs
  - src/FloatingWatch/MainWindow.xaml.cs
  - src/FloatingWatch/SingleInstanceLock.cs
  - tests/FloatingWatch.Tests/SettingsProcessTests.cs
  - tests/FloatingWatch.Tests/SettingsSizeTests.cs
  - tests/FloatingWatch.Tests/SettingsStoreTests.cs
  - tests/FloatingWatch.Tests/SettingsWindowTests.cs
  - tests/FloatingWatch.Tests/SingleInstanceProcessTests.cs
  - tests/FloatingWatch.Tests/SingleInstanceTests.cs
  - tests/FloatingWatch.Tests/WatcherChangeDetectionTests.cs
  - tests/FloatingWatch.Tests/WatcherEpisodeStateTests.cs
  - tests/FloatingWatch.Tests/WatcherProcessTests.cs
  - tests/FloatingWatch.Tests/WatcherRepairTests.cs
  - tests/FloatingWatch.Tests/WatcherVerificationTests.cs
  - docs/WATCHER.md
findings:
  critical: 0
  warning: 2
  info: 1
  total: 3
status: issues_found
---

# Фаза 5. Ревью кода

**Reviewed:** 2026-12-22T18:20:00Z
**Depth:** standard
**Files Reviewed:** 23
**Status:** issues_found

## Summary

Независимое статическое ревью изменений этапа 05 в диапазоне `d6ee27e~1..9643af61742723e404e44d169f6fd8177f65e9a4` (HEAD) на стандартной глубине. Проверены 11 изменённых файлов исходников (watcher WR-01–WR-04, SAVE-04 в Core и WPF, RUN-01: `App` и `SingleInstanceLock`), 11 связанных тестовых файлов и обновлённый `docs/WATCHER.md`; также прочитаны вызываемые неизменённые файлы (`SettingsWindow`, `WindowPlacement`, `WindowInputHost`, `SettingsSaveCoordinator`, `EpisodeStateStore`, `WatcherConfiguration`). Данные замеров, README и `docs/BUILD.md` в объём code review не входили. Критических дефектов нет. Найдено два предупреждения в новых ветках пересборки подписок и повторного снимка watcher (WR-01, WR-02) и одно информационное наблюдение о смене раскладки отпечатка (IN-01). В реализациях SAVE-04 и RUN-01 дефектов не найдено: валидация пары DIP в Core согласована с зажимом `[1, 4096]` в WPF, уменьшенный размер попадает в общий снимок и сохраняется (D-01–D-04), блокировка второго экземпляра привязана к сеансу и пользователю и берётся до создания окна и чтения настроек (D-14–D-16).

Дополнительно ревьюер выполнил `dotnet build FloatingWatch.slnx --no-restore -warnaserror` на HEAD: 0 предупреждений, 0 ошибок. Полный набор тестов ревью не перезапускало (это не повторный замер); по сохранённым артефактам этапа последние прогоны зелёные (214/214). Code review носит рекомендательный характер; изменения продукта и тестов ревью не вносило.

## Narrative Findings (AI reviewer)

### WR-01: Ошибка пересборки подписок теряет старые watcher-ы и оставляет частично созданный набор

**File:** `src/FloatingWatch.Watcher/WatcherLoop.cs:202-243`

**Issue:** `ReplaceSubscriptionsCore` сначала безусловно подменяет состояние (`previous = _watchers; _watchers = []; _watchedDirectories.Clear()`, строки 204-206) и только затем создаёт новые `FileSystemWatcher` и включает `EnableRaisingEvents` (строки 224-240). Если создание или включение наблюдателя бросает исключение (каталог исчез между `Directory.Exists`/`File.Exists` в `ResolveSubscription` и конструктором, `FindNearestExistingDirectory` вернул несуществующий `fullRoot`, нехватка ресурсов), метод выходит до `return previous` (строка 242). `RequestResubscribe` глотает это исключение (строки 387-390), а прежние watcher-ы из `previous` уже потеряны: их никто не отключает и не освобождает, обработчики у них остаются подписаны. Одновременно `_watchers`/`_watchedDirectories` содержат только часть нового набора. Следующая удачная пересборка освободит лишь эту часть, поэтому старые watcher-ы протекают, шлют события параллельно новым, а `IsSubscribedDirectoryOrAncestor` сверяется с набором, не совпадающим с фактически живыми подписками. При повторяющихся ошибках пересборки число живых `FileSystemWatcher` растёт без ограничения.

**Fix:** Собирать новый набор watcher-ов в локальный список и добавлять его в `_watchers`/`_watchedDirectories` только после успешного создания всех наблюдателей; при исключении освобождать уже созданные новые watcher-ы и оставлять старый набор и его каталоги нетронутыми. Возвращать `previous` и вызывать `DisposeWatchers(previous)` только после успешной подмены; при неудаче прежние подписки должны продолжать работать.

### WR-02: Повтор неполного снимка возвращает отпечаток, не проверив новое окно тишины

**File:** `src/FloatingWatch.Watcher/WatcherLoop.cs:419-460`

**Issue:** Штатный цикл `WaitForQuietFingerprintAsync` ждёт тишины и вызывает `_debouncer.TryComplete(now)` (строка 428), после чего выходит из первого цикла. Второй, новый цикл (строки 450-459) при `IsComplete == false` спит `_incompleteSnapshotRetryDelay` и снова считает снимок, а при `IsComplete == true` сразу возвращает отпечаток, не проверяя `_debouncer`/`_signal`. События, пришедшие во время повторов (например, файл стал нечитаем из-за записи, а в это время меняются другие наблюдаемые файлы), только взводят `_debouncer` и освобождают семафор; этот цикл их игнорирует. Поэтому полный снимок может быть принят сразу после свежего события, до истечения окна debounce, и это может быть промежуточное состояние файла, который ещё записывается. Далее `RunEpisodeAsync` откроет эпизод и запустит проверку (а при её провале — единственную попытку repair) на нестабильном снимке. Штатный путь имеет лишь узкое окно между `TryComplete` и `Compute`; цикл повтора оставляет его открытым на всё время повторов.

**Fix:** Не возвращать результат из цикла повтора без проверки тишины заново. После получения полного снимка проверять `_debouncer` под `_gate`: если есть ожидающие события — снова ждать `TryComplete`/`RemainingUntilQuiet` (или `_signal`) и только затем считать и возвращать отпечаток. Ожидание повтора и ожидание тишины должны быть одним циклом, где события во время повторов сбрасывают окно тишины.

### IN-01: Смена раскладки SHA-256-отпечатка не отмечена в версии состояния watcher

**File:** `src/FloatingWatch.Watcher/WatchScope.cs:256-294`

**Issue:** В WR-02 общий хеш перестал получать относительный путь, длину и содержимое файла и получает только `IncrementalHash.GetHashAndReset()` каждого файла (строки 264-284). Для того же содержимого отпечаток теперь другой, чем в предыдущей версии, а `state.json` остаётся версии 1 без признака алгоритма (`EpisodeStateStore.cs:126-131` проверяет только `version == 1`). Существующий `state.json` со старым `lastFingerprint` после обновления будет принят, при старте `ProcessStartupAsync` (`WatcherLoop.cs:122-133`) сравнит его с новым отпечатком, увидит различие и откроет один лишний эпизод проверки на неизменившемся дереве; если проверка не пройдёт, будет потрачена попытка repair. Это однократное последствие обновления, не потеря данных.

**Fix:** Ввести миграцию состояния: хранить признак версии алгоритма отпечатка (или новую версию `state.json`) и при чтении старого состояния сбрасывать только `lastFingerprint`/эпизод как baseline без запуска проверки либо явно документировать необходимость удалить `state.json` при обновлении. Не отклонять старое состояние с `EpisodeStateException` — существующий `EpisodeStateStore.Load` считает любую версию кроме 1 ошибкой.

## Оценка тестов

Покрытие SAVE-04 и RUN-01 сильное: границы и дробные DIP, сброс пары при отсутствии/невалидности половины, round-trip, fit без роста на большом экране, синхронизация SizeControl при live fit, восстановление после Exit, сценарии занятого settings-файла, одновременного запуска, Kill→повторный запуск и молчаливого выхода второго экземпляра с кодом 0. Регрессии WR-01/WR-02/WR-04 детерминированы (блокировка до `Exists`/`Load`, неполный снимок, байтовые хвосты). Тестовые ожидания ограничены таймаутами, процессные классы помечены `[DoNotParallelize]`.

Не покрыты новыми тестами ветки WR-03, относящиеся к пересборке подписок: `FileSystemWatcher.Error`, исчезновение подписанного каталога/предка и повторные пересборки (в диффе есть только `DirectoryCreatedAfterStartIsWatchedRecursively`). Поэтому именно там и найдены WR-01/WR-02; для них нужны регрессии. Также нет теста миграции состояния из IN-01. Ручные сценарии (другой монитор/смена DPI, другой сеанс или пользователь) уже отмечены как непроверенные в `05-VALIDATION.md` и не дублируются здесь как findings.

---

_Reviewed: 2026-12-22T18:20:00Z_
_Reviewer: gsd-code-reviewer_
_Depth: standard_
