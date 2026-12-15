---
phase: 02-nastroyka-chasov-na-ekrane
reviewed: 2026-12-15T18:07:55Z
depth: standard
files_reviewed: 10
files_reviewed_list:
  - src/FloatingWatch.Core/ClockTime.cs
  - src/FloatingWatch/MainWindow.xaml
  - src/FloatingWatch/MainWindow.xaml.cs
  - src/FloatingWatch/SettingsWindow.xaml
  - src/FloatingWatch/SettingsWindow.xaml.cs
  - src/FloatingWatch/WindowInputHost.cs
  - tests/FloatingWatch.Tests/ClockTimeTests.cs
  - tests/FloatingWatch.Tests/ClockWindowTests.cs
  - tests/FloatingWatch.Tests/SettingsWindowTests.cs
  - tests/FloatingWatch.Tests/WindowPlacementTests.cs
findings:
  critical: 0
  warning: 1
  info: 0
  total: 1
status: issues_found
---

# Фаза 2. Ревью кода

## Summary

Проверены изменения `4bb4f0c..17d51b7` в Core, WPF и тестах. Блокирующих дефектов не выявлено. Риск при переносе между экранами установлен расчётом. На физических мониторах этот сценарий в ходе ревью не проверялся.

## Narrative Findings (AI reviewer)

## Warnings

### WR-01: WARNING — Повторная смена DPI при перетаскивании может остаться без обработки

**File:** `src/FloatingWatch/WindowInputHost.cs:580-592,604-633`
**Issue:** При пересчёте из диспетчера флаг `_dpiPending` остаётся установленным до выхода из `ApplyRequestedSize`. Если `SetBounds` снова вызывает `WM_DPICHANGED`, метод `QueueDpiUpdate` теряет запрос. Такой переход возможен при границе x=0, слева 100%, справа 200%. Для пресета 360 × 152, захвата на 700-м пикселе и курсора x=250 окно шириной 720 занимает [−450, 270) преимущественно слева. После уменьшения до 360 смещение ограничивается 359, и окно [−109, 251) оказывается преимущественно справа. При следующем движении восстановление смещения 700 снова переносит большую часть окна влево. Возможны скачки размера и точки захвата.

**Fix:** Выбирать устойчивую позицию при смене масштаба, ограничивая восстановление исходного смещения до момента, когда оно сохраняет целевой монитор. Отмечать повторное событие во время пересчёта и сверять фактический DPI после установки границ. Добавить тест на указанные координаты с движением в обе стороны и проверкой устойчивости при неизменном курсоре.
