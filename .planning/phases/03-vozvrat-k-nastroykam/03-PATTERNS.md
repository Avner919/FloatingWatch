# Phase 3: Возврат к настройкам — карта паттернов

**Mapped:** 2026-12-15
**Файлы из области:** SAVE-01–03; размер намеренно не сохраняется (SAVE-04 — фаза 5).

## Классификация файлов

| Новый/изменяемый файл | Роль | Поток данных | Ближайший tracked-аналог | Качество |
|---|---|---|---|---|
| `src/FloatingWatch.Core/WatchSettings.cs` | model/validation | transform | `src/FloatingWatch.Core/ClockTime.cs` | role-match |
| `src/FloatingWatch.Core/SettingsStore.cs` | service/config | file-I/O | `src/FloatingWatch.Core/ClockTime.cs` (инъекция зависимостей) | partial |
| `src/FloatingWatch/App.xaml.cs` | startup/config | request-response | `src/FloatingWatch/MainWindow.xaml.cs` ctor/lifecycle | role-match |
| `src/FloatingWatch/MainWindow.xaml.cs` | controller/view | event-driven + file-I/O | сам файл, `WindowInputHost.cs` | exact |
| `src/FloatingWatch/WindowPlacement.cs` | utility | transform | сам файл | exact |
| `src/FloatingWatch/WindowInputHost.cs` | controller/native I/O | event-driven | сам файл | exact |
| `src/FloatingWatch/SettingsWindow.xaml(.cs)` | component | request-response | сам файл | exact |
| `tests/FloatingWatch.Tests/SettingsStoreTests.cs` | test | file-I/O | `SettingsWindowTests.cs` | role-match |
| `tests/FloatingWatch.Tests/WindowPlacementTests.cs` | test | transform | сам файл | exact |
| `tests/FloatingWatch.Tests/SettingsWindowTests.cs` | test | event-driven | сам файл | exact |

## Назначения паттернов

### Core-модель и хранилище

**Аналог:** `src/FloatingWatch.Core/ClockTime.cs:1-18`.

```csharp
private readonly TimeProvider _timeProvider;
public ClockTime(TimeProvider timeProvider)
{
    ArgumentNullException.ThrowIfNull(timeProvider);
    _timeProvider = timeProvider;
}
```

Новые модель/хранилище держать без WPF, с явной инъекцией пути/файловой абстракции для тестов. Сериализация — `System.Text.Json`; валидировать поля независимо, неизвестные значения темы/формата заменять defaults, opacity проверять диапазоном до округления. Ошибки чтения/JSON не должны пробрасываться в запуск: вернуть проверенные defaults и признак необходимости repair-write. Путь production: `%APPDATA%\\WinWatch\\settings.json`; не использовать имя FloatingWatch.

### `MainWindow.xaml.cs` — применение и сохранение состояния

**Аналог:** `src/FloatingWatch/MainWindow.xaml.cs:151-182`.

```csharp
IsSettingsOpen = true;
try { /* disable menu/input; new SettingsWindow(this).ShowDialog() */ }
finally
{
    ActiveSettings = null;
    IsSettingsOpen = false;
    _inputHost?.SetEnabled(true);
    _clockMenu.IsEnabled = true;
    _inputHost?.SynchronizeTopmost();
    _inputHost?.Synchronize();
}
```

Загрузить настройки до первого показа окна, применяя существующие `SetTheme` (251–258), `SetDigitOpacity` (261–264), `SetTimeFormat` (266–270), `SetAlwaysOnTop` (245–249); не вызывать их так, чтобы UI-события повторно писали состояние. Сохранение — единый dirty/последний снимок при Close/× Settings, завершении drag и Exit; дождаться текущей записи. `ExitMenuItem` сейчас закрывает только если `!IsSettingsOpen` (74–82) — использовать этот seam для финальной попытки без нового уведомления.

### Позиция, мониторы, DPI

**Аналоги:** `src/FloatingWatch/WindowPlacement.cs:16-38,40-52,69-77`; `src/FloatingWatch/WindowInputHost.cs:210-238,241-272,604-610,612-633`.

```csharp
Rect desired = WindowPlacement.ClampToWorkArea(new Rect(current.Location, size), work);
if (desired != current) WindowPlacement.SetBounds(_clock, desired);
Synchronize();
```

Расширять `WindowPlacement` чистыми функциями: выбрать ближайший доступный `work area`, сохранить размер при `work.Contains`, иначе вызвать существующий `FitClockSize`; после коррекции сохранять фактические физические bounds. В drag использовать `_pointerOffset` и `AtPointer` (604–610), чтобы сохранять относительную точку захвата; `EndDrag` (210–238) — единственный момент записи. `QueueDpiUpdate` (612–633) остаётся отложенным и идемпотентным; после изменения DPI/экрана синхронизировать visual HWND и input host, затем один раз запланировать сохранение.

### Settings dialog, предупреждение и выходы

**Аналог:** `src/FloatingWatch/SettingsWindow.xaml.cs:12-61,140`; `src/FloatingWatch/SettingsWindow.xaml:61-63`.

```csharp
private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();
```

Сохранение должно быть общим для Close button и `×` (обработчик `Closing`/owner finally), а не только `CloseButton_Click`. Добавить неперехватывающее предупреждение рядом с часами на 5 секунд и постоянный индикатор ошибки в Settings; первый сбой уведомлять один раз, до успеха не дублировать. Escape/`IsCancel=True` закрывает dialog тем же путем; при отключении монитора закрыть dialog, сохранить значения, затем перенести clock.

## Shared Patterns

### Инъекция и тестируемость

`ClockTime` показывает guard конструктора и TimeProvider injection (`ClockTime.cs:7-12`). Хранилище инъецировать через временный каталог/путь и clock через существующий `MainWindow(TimeProvider)`; файловые тесты не трогают профиль пользователя.

### STA/WPF и модальность

`SettingsWindowTests.cs:96-110,652-785` создаёт окна в STA, проверяет `ShowDialog`, Owner, `ComponentDispatcher.IsThreadModal`, закрытие кнопкой и `dialog.Close()`, а затем восстановление enabled/menu в `MainWindow.ShowSettings` finally. Новые keyboard/modal сценарии добавить в этот helper, не дублируя обход окон.

### DPI/геометрия

`WindowPlacementTests.cs:13-57,68-109` использует `Rect`, отрицательные координаты и DataRow; `SettingsWindowTests.cs:472-505` проверяет физические bounds через `WindowInteropHelper`, `VisualTreeHelper.GetDpi`, отсутствие пересечения и полное вхождение в work area. Сохранение позиции проверять в DIP и физических bounds на DPI 100%/200%, включая дальний угол и отключённый монитор.

## Нет аналога

`WatchSettings`/`SettingsStore`, atomic/безопасная запись, repair-write, dirty generation и retry policy отсутствуют. Нет аналога уведомления save failure, восстановления недоступного монитора и автоматического закрытия Settings при `WM_DISPLAYCHANGE`; planner должен опереться на решения D-05–D-16 из CONTEXT.md. Размер/`ClockSizeIndex` исключить.

## Metadata

**Проверенный scope:** `src/FloatingWatch.Core`, `src/FloatingWatch`, `tests/FloatingWatch.Tests`. Все названные аналоги подтверждены `git ls-files`; mirror/runtime paths не использованы.
