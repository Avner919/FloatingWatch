---
phase: "02"
slug: nastroyka-chasov-na-ekrane
status: validated
nyquist_compliant: true
wave_0_complete: true
created: 2026-12-15
---
# Проверки этапа 2

.NET 11.0.100, Microsoft.Testing.Platform, MSTest STA. Полные команды и отчёт о запуске в docs/handoffs/02/tests.md.

| План | Задачи и подтверждения | Результат |
|---|---|---|
| 02-01 | 1. TimeFormatChangesImmediatelyInSettings сначала упал на исходном макете, затем прошёл. 2. Решение Logic. | 42/42 |
| 02-02 | 1. ThemeChangesOnlyClockGlyphs. 2. DigitOpacityRemainsIndependentOfThemeAndTicks. | 44/44 |
| 02-03 | 1. SizeChangesClockAndInputHostWhileSettingsIsOpen. 2. AlwaysOnTopChangesBothWindowsAndSurvivesDialogClose. 3. Решение WPF. | 46/46 |
| 02-04 | 1. Три регрессионные группы, два процесса. 2. Решение Tests. 3. Повтор из main после сверки SHA и файлов. | 58/58 дважды |

## Ручные сценарии

В docs/handoffs/02/wpf.md приведён список для Windows 11. Одобрение получено без детализации каждого пункта. Реальное переключение дисплеев, озвучивание и читаемость на обоях требуют ручной оценки.
