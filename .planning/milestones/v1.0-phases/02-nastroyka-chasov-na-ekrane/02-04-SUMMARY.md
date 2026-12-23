---
phase: 02-nastroyka-chasov-na-ekrane
plan: "04"
subsystem: testing
requires: [02-03]
provides: [live-clock-settings]
affects: [03]
requirements-completed: [CLOCK-03, LIVE-01, LIVE-02, LIVE-03, LIVE-04]
completed: 2026-12-15
---
# 02-04 · Приёмка живых настроек

1. **Tests** — f4dd66b добавил 12 случаев для формата, смены времени и геометрии.
2. **Приёмка** — отдельные решения [Logic](../../../docs/handoffs/02/logic.md), [WPF](../../../docs/handoffs/02/wpf.md), [Tests](../../../docs/handoffs/02/tests.md) записаны до интеграции.
3. **Интеграция** — ee26c35, 53183fe, 17d51b71c85e18bb2f59086ca6a1e07c3f8671d8. Все три SHA входят в историю, файлы совпадают с проверенными.

Чистые сборки 04-a и 04-main прошли locked restore, сборку без предупреждений, 58 из 58 тестов и два запуска опубликованных часов через UI Automation. Хеши OFL совпали. При поиске Settings потребовалось дождаться HWND процесса. После изменения всех пяти значений и Exit новый процесс показал настройки по умолчанию. Состояние settings.json не изменилось.

Остаточный риск переноса при смене DPI описан в 02-REVIEW-DISPOSITION.md. Сохранение размера остаётся задачей замера на этапе 5.
