---
phase: "03"
slug: vozvrat-k-nastroykam
status: validated
nyquist_compliant: true
wave_0_complete: true
created: 2026-12-22
---
# Проверки этапа 3

.NET 11.0.100, Microsoft.Testing.Platform, MSTest STA. Полные команды, SHA и отчёт о запуске — в [handoff Tests](../../../docs/handoffs/03/tests.md).

| План | Задачи и подтверждения | Результат |
|---|---|---|
| 03-01 | SettingsStoreTests: отсутствие и повреждение JSON, исправление отдельных полей, шаг 5 и границы непрозрачности, блокировка, атомарность; SettingsWindowTests: обе команды закрытия; решение Logic. | 90/90 |
| 03-02 | SettingsSaveRetriesLatestSnapshot, ExitWaitsForSettingsWrite, SettingsSaveWarningFollowsFailureEpisode; очередь последнего снимка, ожидание Exit и предупреждение без перехвата фокуса. | 98/98 |
| 03-03 | ReleasedDragPersistsClampedPlacement, RestoresPlacementUsingNearestEdges, RestoredPlacementFitsSmallerWorkAreaProportionally, SelectsNearestWorkAreaByDistanceThenPrimaryAndStableIdentity, MissingStartupMonitorIsReplacedImmediately, AppliesMonitorRemovalWhileSettingsOpen, NestedDisplayUpdateUsesLatestMonitorWithoutDuplicateWrite, PreservesRelativeGrabPointAcrossDpi; решение WPF. | 108/108 |
| 03-04 | BuiltClockStartsAndRepairsSettingsInChildProfile и все предыдущие группы; отдельное решение Tests; повтор в чистом 04-main после сверки SHA, манифестов и файлов. | 109/109 дважды |

## Ручные сценарии

В [handoff WPF](../../../docs/handoffs/03/wpf.md) приведён чеклист Windows 11. Оркестратор реально проверил два экрана с 125%: запуск и восстановление на основном мониторе, перенос с отпусканием за краем на второй экран, Exit, повторный запуск, а также сбой записи и повтор. Пункты, требующие живой смены топологии или масштаба, в том числе 200% ↔ 100% и отключение монитора при открытом Settings, подтверждены автоматическими STA-тестами с подменяемой топологией и оставлены в ручном чеклисте. Одобрения WPF и Tests получены по SHA без отдельной детализации каждого ручного пункта.
