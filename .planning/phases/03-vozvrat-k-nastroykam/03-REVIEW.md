---
phase: 03-vozvrat-k-nastroykam
reviewed: 2026-12-22T09:34:00Z
depth: standard
files_reviewed: 13
files_reviewed_list:
  - src/FloatingWatch.Core/SettingsStore.cs
  - src/FloatingWatch.Core/WatchSettings.cs
  - src/FloatingWatch/MainWindow.xaml.cs
  - src/FloatingWatch/SaveFailureNotice.cs
  - src/FloatingWatch/SettingsSaveCoordinator.cs
  - src/FloatingWatch/SettingsWindow.xaml
  - src/FloatingWatch/SettingsWindow.xaml.cs
  - src/FloatingWatch/WindowInputHost.cs
  - src/FloatingWatch/WindowPlacement.cs
  - tests/FloatingWatch.Tests/SettingsProcessTests.cs
  - tests/FloatingWatch.Tests/SettingsStoreTests.cs
  - tests/FloatingWatch.Tests/SettingsWindowTests.cs
  - tests/FloatingWatch.Tests/WindowPlacementTests.cs
findings:
  critical: 0
  warning: 5
  info: 0
  total: 5
status: issues_found
---

# Фаза 3. Ревью кода

## Summary

Независимый статический обзор диффа `793f77c..4a2ebd3` (13 файлов, 2718 добавленных строк) не нашёл блокирующих дефектов. Пять находок уровня warning перечислены ниже; ни одна не воспроизведена во время запуска. Оркестратор проверил WR-01 эмпирическим запуском и отклонил как ложное срабатывание; WR-02–WR-05 остаются открытыми предупреждениями для последующей работы. Разбор — в [03-REVIEW-DISPOSITION.md](03-REVIEW-DISPOSITION.md).

## Findings

### WR-01 — Стартовое исправление при полной привязке якобы пропускается

**Файл:** `src/FloatingWatch/MainWindow.xaml.cs:272-279`. **Статус:** отклонено (не дефект).

Предполагалось, что `first` будет ложным, если в файле уже есть полная привязка. На деле `_initialPlacement` инициализируется `WatchSettings.Default.Placement` (null) и присваивается только в `RememberPlacement` при первом `UpdateDisplay`; в конструкторе и до `OnSourceInitialized` привязка из `_committed` в него не копируется. Поэтому первый проход всегда имеет `first == true`, и условие `first && _readStatus is RepairRequired` вызывает `RequestSave`. Эмпирическая проверка на 04-main: файл с валидной привязкой, `theme: "Unknown"`, `digitOpacity: 33` после запуска перезаписан на `Light`, 35, `12-hour`, `false` с той же привязкой.

### WR-02 — Один неисправный монитор обрывает перечисление

**Файл:** `src/FloatingWatch/WindowPlacement.cs:40-44,59-62`.

`ReadMonitor` возвращает `false` при ошибке `GetMonitorInfoW`, `GetDpiForMonitor` или нулевом DPI. Для `EnumDisplayMonitors` возврат `FALSE` останавливает перечисление, поэтому валидные мониторы после проблемного теряются и `GetMonitors` бросает исключение. Во время горячего подключения или при проблемном драйвере часы не переносятся и не сохраняют привязку до следующего события. Исправление: возвращать `true`, пропуская плохой монитор, и бросать исключение только если после обхода список пуст.

### WR-03 — Аварийное завершение перетаскивания не сохраняет итог

**Файл:** `src/FloatingWatch/WindowInputHost.cs:496-501,546-550,676-695,653-674`.

Только `WM_LBUTTONUP` выставляет `_releasedPointer` и доходит до `UpdateDrag`/`CommitClockPlacement`. При потере захвата (`WM_CAPTURECHANGED`, `WM_CANCELMODE`, движение без `MK_LBUTTON`) вызывается `EndDrag(true)`: окно ограничивается рабочей областью через `ApplyRequestedSize`, но запись не планируется, поэтому ограниченная позиция не сохраняется и отложенный повтор после ошибки записи не происходит. Исправление: после аварийного завершения выполнить тот же финальный clamp и commit (с учётом стабилизации DPI), не считая это повторным отпусканием.

### WR-04 — Удаление файла во время работы не восстанавливает запись

**Файл:** `src/FloatingWatch.Core/SettingsStore.cs:209-228`, `SettingsSaveCoordinator.cs:99,121-123,141-149`.

После успешной загрузки `_status` равен Valid/RepairRequired. Если файл удалён во время работы, `File.Replace` бросает `FileNotFoundException`; координатор не переводит хранилище в Unavailable и не перечитывает состояние, поэтому каждая повторная попытка снова вызывает `File.Replace` для отсутствующей цели. Аналогично после конфликта с другим писателем повтор может записать устаревший снимок без слияния. Исправление: при неоднозначной ошибке замены (как минимум FileNotFound/DirectoryNotFound) перевести хранилище в состояние, требующее перезагрузки и слияния, и при Missing использовать Move.

### WR-05 — Узкая гонка при изменении размера и внешнем закрытии с открытым Settings

**Файл:** `src/FloatingWatch/MainWindow.xaml.cs:296-305,424-431,489-499,677-681`.

`SetClockSize` через `CaptureCurrentPlacement` меняет `_committed.Placement` и `_unsaved`, но не увеличивает версию и не вызывает `RequestSave`, пока открыт Settings. Если старая запись с текущей версией завершится после изменения размера, `OnSaved(version)` очистит `_unsaved`, включая новую привязку. При последующем внешнем закрытии главного окна с открытым Settings `OnClosing` не запросит снимок из-за `_unsaved == None` и не снимет позицию заново, поэтому привязка после изменения размера может потеряться. Обычное закрытие диалога маскирует гонку, так как вызывает `CommitPreferences`. Исправление: увеличивать версию при каждом изменении `_committed.Placement`, включая `SetClockSize`, и/или запрашивать снимок в `OnClosing` при отличии `_committed` от последнего сохранённого.
