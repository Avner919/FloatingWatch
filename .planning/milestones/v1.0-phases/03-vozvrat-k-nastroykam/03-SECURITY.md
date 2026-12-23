---
phase: "03"
slug: vozvrat-k-nastroykam
status: secured
threats_open: 0
asvs_level: 1
created: 2026-12-22
---
# Границы и риски

Проверены переходы «JSON и события ОС → геометрия и настройки → дисковые операции», изоляция дочернего профиля, подмена кандидатов при интеграции и зависимости сборки.

| ID | Статус | Подтверждение |
|---|---|---|
| T-03-01 | CLOSED | SettingsStore валидирует поддерживаемые поля и берёт путь только из настроек процесса (`%APPDATA%\WinWatch\settings.json`); временный файл создаётся рядом, сбрасывается на диск и заменяет оригинал атомарно без резервной копии. Проверены отсутствие, порча, недоступность и границы/округление непрозрачности. |
| T-03-02 | CLOSED | SettingsSaveCoordinator держит один активный снимок; ожидающий заменяется более новым, `_unsaved` очищается только по успешной версии. Прошли SettingsSaveRetriesLatestSnapshot и сценарии очереди при Exit. |
| T-03-03 | CLOSED | Exit не блокирует Dispatcher, ждёт одну финальную попытку и завершает окно после успеха или ошибки. Прошли ExitWaitsForSettingsWrite, CleanExitDoesNotRewriteSettings; реальный сбой записи и повтор подтверждены. |
| T-03-04 | CLOSED | Конечные координаты проверяются по живому монитору и обоим HWND; выбор ближайшей области, ограничение размеров и поколения отложенных обновлений покрыты ReleasedDragPersistsClampedPlacement, RestoresPlacementUsingNearestEdges, AppliesMonitorRemovalWhileSettingsOpen, NestedDisplayUpdateUsesLatestMonitorWithoutDuplicateWrite, PreservesRelativeGrabPointAcrossDpi. |
| T-03-05 | CLOSED | При исчезновении экрана с открытым Settings диалог закрывается, выбор и итоговая привязка попадают в один снимок после ShowDialog; AppliesMonitorRemovalWhileSettingsOpen прошёл в обеих строках, включая задержанную старую запись. |
| T-03-06 | CLOSED | Перед слияниями сверены полные SHA, область манифестов и SHA-256 архивов; три слияния cleanup-wave, затем merge-base и diff по путям каждой роли вернули 0. |
| T-03-07 | CLOSED | Дочерний exe получает APPDATA только в своей ProcessStartInfo; тест проверяет абсолютный путь, отличие от профиля пользователя, единственный settings.json и неизменный sentinel, чистит только созданный каталог и процесс. Интерактивные запуски также шли на временных профилях. |
| T-03-SC | CLOSED | SDK 11.0.100 из global.json, locked restore без NU1903/NU1904, сборка с -warnaserror, повтор в чистом архиве 04-main; SHA-256 OFL совпал, новых пакетов нет. |

## Security Audit

2026-12-22 · 8 уникальных рисков из планов, закрыто 8. Исключений нет. Реальных high/critical замечаний в итоговом ревью нет.
