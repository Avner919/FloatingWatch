---
phase: 03-vozvrat-k-nastroykam
plan: "04"
subsystem: testing
requires: [03-03]
requirements-completed: [SAVE-01, SAVE-02, SAVE-03]
completed: 2026-12-22
---
# 03-04 · Приёмка восстановления настроек

1. **Tests** — `60c5c00` добавил `BuiltClockStartsAndRepairsSettingsInChildProfile`: реальный exe в трёх отдельных временных `APPDATA`, проверка видимых окон по PID, точного списка ключей JSON, отсутствия резервных и временных файлов, штатного закрытия и чистки только своего процесса.
2. **Приёмка** — отдельные решения [Logic](../../../docs/handoffs/03/logic.md), [WPF](../../../docs/handoffs/03/wpf.md), [Tests](../../../docs/handoffs/03/tests.md) записаны до интеграции.
3. **Интеграция** — `b54f33f` (Logic), `79bda04` (WPF), `4a2ebd364a5a5c9aabd62d41565c92c9bf83017c` (Tests). Все три одобренных SHA входят в историю, файлы совпадают с проверенными, worktree удалены.

Чистый архив 04-main прошёл locked restore, строгую сборку без предупреждений, 109 из 109 тестов и Debug publish; SHA-256 OFL совпал. Интерактивная проверка exe из 04-main через UI Automation: смена Dark, 35%, 12-hour, Always on top = false и размера 270 × 114, закрытие через Close, Exit, повторный запуск с восстановлением четырёх значений, позиции и размера 180 × 76 DIP. Сценарий сбоя записи и его повтора подтверждён на 03-04-c. Подробности, команды и SHA архивов — в [handoff Tests](../../../docs/handoffs/03/tests.md).

Открытые ручные ограничения перечислены в [03-VALIDATION.md](03-VALIDATION.md); сохранение размера остаётся задачей этапа 5.
