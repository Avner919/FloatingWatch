---
phase: "01"
slug: rabochie-chasy
status: validated
nyquist_compliant: true
wave_0_complete: true
created: 2026-12-15
---
# Покрытие этапа 1

.NET 11.0.100, Microsoft.Testing.Platform, MSTest STA. После сборки выполнить `dotnet test --solution FloatingWatch.slnx --no-build --no-restore --output Detailed`.

| План | Задачи и проверки | Результат |
|---|---|---|
| 01-01 | 1. ClockWindowTests и запуск. 2. Сравнение OFL и чтение потока шрифта. | Пройдено |
| 01-02 | 1. ClockTimeTests, OnResume и проверка координат. 2. Отдельное решение по Logic. | Пройдено |
| 01-03 | 1. WindowPlacementTests и WindowFromPoint. 2. SettingsWindowTests. 3. Отдельное решение WPF. | Пройдено |
| 01-04 | 1. ReleaseReadinessTests. 2. Решение Tests. 3. Сравнение файлов и повторный прогон из main. | Пройдено |

## Ручные сценарии

Сон, обои, масштаб 100% и физические мониторы перечислены в docs/handoffs/01/wpf.md. Интерфейс одобрен пользователем без отчёта по каждому пункту.

## Итог

41 из 41 в снимках до и после интеграции. Результаты и команды в docs/handoffs/01/tests.md.
