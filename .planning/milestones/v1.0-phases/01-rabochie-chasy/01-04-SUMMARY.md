---
phase: 01-rabochie-chasy
plan: "04"
subsystem: testing
requires: [01-03]
provides: [integrated-clock]
affects: [02]
key-files:
  created: [tests/FloatingWatch.Tests/ReleaseReadinessTests.cs, docs/handoffs/01/tests.md]
requirements-completed: [CLOCK-01, CLOCK-02, CLOCK-04, CLOCK-05, TEAM-01, TEAM-02, TEAM-03, TEAM-04]
completed: 2026-12-15
---
# 01-04 · Приёмка и интеграция

1. **Ресурсы и закрытие окон** — d3bb908. Оркестратор исправил направление связи HWND в тесте до фиксации.
2. **Решение Tests** — 7aff466. Три роли одобрены отдельно до интеграции.
3. **Слияния** — 80790a2, 8437883, 1cf347d. Содержимое файлов совпадает с одобренными версиями.

Оба чистых снимка прошли locked restore, сборку, 41 тест и запуск. [Отчёт и отклонение при очистке WPF](../../../docs/handoffs/01/tests.md). Одновременно работали до двух исполнителей. Перед экспериментом проверить учёт LangWatch после HTTP 402.
