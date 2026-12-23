---
phase: 01-rabochie-chasy
reviewed: 2026-12-15T07:19:22Z
depth: standard
files_reviewed: 17
files_reviewed_list:
  - src/FloatingWatch.Core/ClockTime.cs
  - src/FloatingWatch.Core/FloatingWatch.Core.csproj
  - src/FloatingWatch/App.xaml
  - src/FloatingWatch/FloatingWatch.csproj
  - src/FloatingWatch/MainWindow.xaml
  - src/FloatingWatch/MainWindow.xaml.cs
  - src/FloatingWatch/SettingsWindow.xaml
  - src/FloatingWatch/SettingsWindow.xaml.cs
  - src/FloatingWatch/WindowInputHost.cs
  - src/FloatingWatch/WindowPlacement.cs
  - src/FloatingWatch/app.manifest
  - tests/FloatingWatch.Tests/ClockTimeTests.cs
  - tests/FloatingWatch.Tests/ClockWindowTests.cs
  - tests/FloatingWatch.Tests/FloatingWatch.Tests.csproj
  - tests/FloatingWatch.Tests/ReleaseReadinessTests.cs
  - tests/FloatingWatch.Tests/SettingsWindowTests.cs
  - tests/FloatingWatch.Tests/WindowPlacementTests.cs
findings:
  critical: 1
  warning: 2
  info: 0
  total: 3
status: issues_found
---

# Phase 1: Code Review Report

**Reviewed:** 2026-12-15T07:19:22Z
**Depth:** standard
**Files Reviewed:** 17
**Status:** issues_found

## Summary

При переносе на экран с меньшим масштабом курсор может оказаться за пределами часов. Вывод основан на расчёте координат по коду. Проверка на двух физических мониторах не проводилась.

## Narrative Findings (AI reviewer)

## Critical Issues

### CR-01: BLOCKER — При смене DPI часы уходят из-под курсора

**File:** `src/FloatingWatch/WindowInputHost.cs:228-232,283-309`
**Issue:** Смещение курсора сохраняется в физических пикселях один раз. При переходе с 200% на 100% ширина уменьшается с 360 до 180 px, а точка захвата в 340 px от левого края остаётся прежней. Теперь курсор правее часов на 160 px. Перемещение и отпускание используют эту ошибочную позицию до конца жеста (D-08).
**Fix:** Сохранить доли ширины и высоты в точке захвата. После изменения DPI пересчитать обе координаты от текущего курсора с учётом нового размера и установить итоговый прямоугольник. Проверить перенос в обе стороны с захватом у правого нижнего угла.

## Warnings

### WR-01: WARNING — Ошибки Win32 могут выйти за границу нативного обработчика

**File:** `src/FloatingWatch/WindowInputHost.cs:171-200,243-257,346-375`, `src/FloatingWatch/WindowPlacement.cs:38-42,48-61,73-82`
**Issue:** Вызов ProcessMouse из HostProc при перемещении и завершении захвата может выбросить Win32Exception. Например, при недоступности выбранного монитора между MonitorFromRect и GetMonitorInfoW исключение уйдёт из обратного вызова в comctl32 с риском завершения процесса.
**Fix:** Перехватить ошибки Win32 на границе обработки ввода, сбросить захват без повторного вызова ClampClock, записать ошибку и запланировать повторную синхронизацию через Dispatcher с проверкой HWND.

### WR-02: WARNING — Тест меню обходит обработку правой кнопки

**File:** `tests/FloatingWatch.Tests/SettingsWindowTests.cs:123-142,257-275`, `tests/FloatingWatch.Tests/ReleaseReadinessTests.cs:84-90`
**Issue:** Тест напрямую вызывает событие Click. Проверка вспомогательного окна устанавливает только его наличие и видимость. Даже если удалить обработку WM_RBUTTONUP на прозрачной части часов, обе проверки пройдут. Также не обнаружится потеря ввода после закрытия настроек (D-05, D-12).
**Fix:** Добавить STA-проверку, которая передаёт сообщения правой кнопки вспомогательному HWND до и после закрытия настроек и проверяет открытие меню. Для проверки попадания в прозрачную область отдельно использовать реальный клик на интерактивном рабочем столе.

---

_Reviewed: 2026-12-15T07:19:22Z_
_Reviewer: the agent (gsd-code-reviewer)_
_Depth: standard_
