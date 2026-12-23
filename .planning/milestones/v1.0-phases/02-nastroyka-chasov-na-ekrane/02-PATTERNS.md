# Фаза 02: Настройка часов на экране — карта шаблонов

**Дата:** 2026-12-15
**Проанализировано** 7 файлов исходного кода с существующими аналогами.

## Классификация файлов

| Файл | Роль | Поток | Аналог | Качество |
|---|---|---|---|---|
| `src/FloatingWatch.Core/ClockTime.cs` | Core | TimeProvider → строка | текущий `ReadLocalTime()` | exact |
| `src/FloatingWatch/MainWindow.xaml` | component | event-driven | текущий `MainWindow.xaml` | exact |
| `src/FloatingWatch/MainWindow.xaml.cs` | component/controller | event-driven, request-response | текущий `MainWindow.xaml.cs` | exact |
| `src/FloatingWatch/SettingsWindow.xaml` | component | event-driven | текущий `SettingsWindow.xaml` | exact |
| `src/FloatingWatch/SettingsWindow.xaml.cs` | component/service | transform, event-driven | текущий `SettingsWindow.xaml.cs` | exact |
| `src/FloatingWatch/WindowInputHost.cs` | utility/native adapter | event-driven | текущий `WindowInputHost.cs` | exact |
| `tests/FloatingWatch.Tests/SettingsWindowTests.cs` | test | event-driven, transform | текущий `SettingsWindowTests.cs` | exact |

## Назначение шаблонов

### ClockTime.cs

Сохранить `_timeProvider.GetLocalNow().ToString("HH:mm", CultureInfo.InvariantCulture)` для вызова без параметров. В перегрузке для 12 часов использовать формат `hh:mm` без AM/PM с тем же источником времени и культурой.

### `MainWindow.xaml` / `MainWindow.xaml.cs` (оформление, формат, размер, Topmost)

Сохранять пять `Path`-ячеек и прозрачное окно из XAML: стиль `Path` задаёт `Fill`, `Stroke`, `StrokeThickness`, а `Grid` сохраняет площади захвата и промежуток двоеточия (XAML, строки 12–29). Все изменения темы и общей opacity должны применяться к `_cells`, не к меню.

Для обновления времени копировать инкрементальный шаблон `RefreshTime` (`MainWindow.xaml.cs:222–243`): читать `_clock.ReadLocalTime()`, пропускать неизменившиеся строки/символы, обновлять `Data` и `Tag`. Формат 12 часов должен быть частью источника отображаемой строки, чтобы таймер и `OnResume` (`:184–186`) использовали тот же путь.

Для масштабирования использовать существующий расчёт геометрии (`MainWindow.xaml.cs:245–273`): общий `scaleY` от `Height`, ограничение `scaleX` шириной ячейки, `MatrixTransform`, затем `Freeze`. При изменении размера вызвать тот же пересчёт, не менять фиксированную раскладку.

Изменение настроек должно сохранять модальность и блокировку ввода: `ShowSettings` закрывает меню, отключает `_clockMenu`, `ContextMenuService` и второй HWND (`MainWindow.xaml.cs:140–180`), а `finally` всегда восстанавливает состояние. DPI размещения брать через `WindowPlacement.GetScale`, размер/позицию передавать в физических пикселях через `SourceInitialized` и `Loaded` (`:155–173`).

### `SettingsWindow.xaml` / `SettingsWindow.xaml.cs` (живые контролы)

Сохранять системные цвета окна (`Background`/`Foreground` через `SystemColors`, XAML, строки 5–8) и существующие имена automation controls. Удалить только disabled/explanation состояние; обработчики `SelectionChanged`, `ValueChanged` и `Checked`/`Unchecked` должны сразу вызывать методы главного окна. Ползунок оставить `Minimum="20" Maximum="100"`, добавить отображение процента рядом.

Размещение диалога не переписывать: `PlaceSettings` валидирует `scale` и границы (`SettingsWindow.xaml.cs:13–23`), считает физический размер `320×260` и gap (`:25–31`), выбирает свободную сторону и ограничивает размер (`:33–81`). Этот код — аналог для DPI/модального окна, включая отрицательные координаты монитора.

### `WindowInputHost.cs` (два HWND, DPI)

Вся синхронизация второго HWND должна идти через `Synchronize` (`WindowInputHost.cs:110–124`): читать физические bounds основного HWND, вызывать `SetBounds` только при отличии, затем синхронизировать видимость. При `WM_DPICHANGED` не вычислять размеры вручную до WPF: поставить обновление в очередь (`:142–160`), а в `HostProc` считать визуальный HWND авторитетным (`:189–190` и далее). При изменении `Topmost`/размера обновлять оба окна через этот же путь.

### Тесты

Использовать `[STATestMethod]`, `MutableTimeProvider`, `try/finally` с `window.Close()` и `GlyphPath[]` по именам из `SettingsWindowTests.cs:14–17, 93–105`. Для живого применения расширить модальный сценарий `SettingsMenuKeepsClockRunningAndRestoresCommandsAfterBothClosePaths` (`SettingsWindowTests.cs:107–153`): открыть диалог через Dispatcher, изменить контрол, проверить `Path.Fill/Stroke/Opacity`, дождаться смены минуты и убедиться, что значения не сбросились. Для DPI/размещения сохранять DataRow-проверки `PlaceSettings` (`:19–91`).

Формат времени и границы суток проверять по аналогу `ClockWindowTests.cs:70–105`: provider jump, сравнение `Tag`, bounds и неизменившиеся ячейки; добавить 12-часовые случаи 00:00/12:00/21:05. Для окна применять `[assembly: DoNotParallelize]` (`ClockWindowTests.cs:9`) и STATest-поток.

## Общие шаблоны

- **Два HWND:** визуальное окно — источник физических bounds; `WindowInputHost.Synchronize` зеркалит их во вводной host HWND. Не менять один HWND отдельно.
- **Модальность:** `ShowDialog` плюс отключение меню/host до входа и безусловное восстановление в `finally`.
- **DPI:** логические размеры WPF делить на scale, но после создания HWND применять физические `Rect` через `WindowPlacement.SetBounds`.
- **Оформление:** тема/opacity относятся только к пяти `Path`; системные ресурсы Settings и ContextMenu не затрагивать.
- **Тесты:** WPF assertions в STA, закрытие окон в `finally`, время через инъецируемый `TimeProvider`, без ожидания реального таймера.

## Нет аналога

Новых ролей без аналога нет. Для конкретного связывания контролов с состоянием темы/формата/размера готового кода нет — планировщик должен расширить `MainWindow`/`SettingsWindow` по указанным exact-аналогам.

## Метаданные

Проверены `src/FloatingWatch`, `tests/FloatingWatch.Tests`, `.planning/REQUIREMENTS.md`; каждый названный исходный аналог подтверждён `git ls-files`.
