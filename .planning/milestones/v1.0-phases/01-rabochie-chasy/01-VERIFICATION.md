---
phase: 01-rabochie-chasy
verified: 2026-12-15T07:21:27.2180266Z
status: passed
source: orchestrator-and-user-reviews
covered_files: [".planning/phases/01-rabochie-chasy/01-01-PLAN.md",".planning/phases/01-rabochie-chasy/01-01-SUMMARY.md",".planning/phases/01-rabochie-chasy/01-02-PLAN.md",".planning/phases/01-rabochie-chasy/01-02-SUMMARY.md",".planning/phases/01-rabochie-chasy/01-03-PLAN.md",".planning/phases/01-rabochie-chasy/01-03-SUMMARY.md",".planning/phases/01-rabochie-chasy/01-04-PLAN.md",".planning/phases/01-rabochie-chasy/01-04-SUMMARY.md","FloatingWatch.slnx","docs/BUILD.md","global.json","src/FloatingWatch.Core/ClockTime.cs","src/FloatingWatch.Core/FloatingWatch.Core.csproj","src/FloatingWatch/App.xaml","src/FloatingWatch/FloatingWatch.csproj","src/FloatingWatch/Fonts/Comforter-Regular.ttf","src/FloatingWatch/Fonts/OFL.txt","src/FloatingWatch/MainWindow.xaml","src/FloatingWatch/MainWindow.xaml.cs","src/FloatingWatch/SettingsWindow.xaml","src/FloatingWatch/SettingsWindow.xaml.cs","src/FloatingWatch/WindowInputHost.cs","src/FloatingWatch/WindowPlacement.cs","src/FloatingWatch/app.manifest","tests/FloatingWatch.Tests/ClockTimeTests.cs","tests/FloatingWatch.Tests/ClockWindowTests.cs","tests/FloatingWatch.Tests/FloatingWatch.Tests.csproj","tests/FloatingWatch.Tests/ReleaseReadinessTests.cs","tests/FloatingWatch.Tests/SettingsWindowTests.cs","tests/FloatingWatch.Tests/WindowPlacementTests.cs","tests/FloatingWatch.Tests/packages.lock.json"]
covered_digest: "v3:sha256:485c832b1f9d7dcb96ae269c1fdf21b1004d9a348558bde2088c6876227ae81a"
---
# Результаты приёмки первой сборки

Сводка решений и выполненных проверок на 1cf347d. Отдельный агент проверки этапа отключён. Основание для приёмки составляют одобрения трёх ролей и повторный прогон без изменений исходников.

| Требования | Доказательства |
|---|---|
| CLOCK-01 | Встроенный ресурс читается, OFL совпадает с исходным, часы запущены. |
| CLOCK-02 | Подмена TimeProvider, смена минуты при ShowDialog и обработчик возобновления проверены. |
| CLOCK-04 | Ввод в прозрачной области проверен через WindowFromPoint, геометрия ограничена рабочей областью в тестах, WPF одобрен пользователем. |
| CLOCK-05 | Сообщения правой кнопки открыли меню. Проверены модальное окно и завершение через Exit. |
| TEAM-01 | Три проекта. В чистой копии пройден 41 тест без пропусков. |
| TEAM-02 | Разделение ролей и деревьев отражено в 01-01-SUMMARY.md. |
| TEAM-03, TEAM-04 | Три handoff в docs/handoffs/01, отдельные решения по SHA до слияний, содержимое файлов сверено. |

## Ограничения

Результаты физических переходов между разными DPI, сна Windows и масштаба 100% отдельно не подтверждены. В 01-REVIEW-DISPOSITION.md остаются CR-01 и два предупреждения. Принятие сборки не подтверждает устранение этих рисков. Для дальнейших замеров нужен работающий экспорт токенов.
