---
phase: 01-rabochie-chasy
plan: "01"
subsystem: ui
tags: [wpf, dotnet, mstest, comforter]
requires: []
provides: [ClockTime, MainWindow, OpensWithProviderTime]
affects: [01-02, 01-03, 01-04]
tech-stack:
  added: [.NET 11.0.100, MSTest.Sdk 4.5.3]
  patterns: [TimeProvider, STA, GlyphTypeface]
key-files:
  created: [global.json, FloatingWatch.slnx, src/FloatingWatch.Core/ClockTime.cs, src/FloatingWatch/MainWindow.xaml, tests/FloatingWatch.Tests/ClockWindowTests.cs]
  modified: []
requirements-completed: [CLOCK-01, TEAM-02]
coverage:
  - id: D1
    description: Отображение местного времени и загрузка упакованного шрифта
    requirement: CLOCK-01
    verification:
      - kind: automated_ui
        ref: tests/FloatingWatch.Tests/ClockWindowTests.cs#OpensWithProviderTime
        status: pass
    human_judgment: true
  - id: D2
    description: Три раздельных дерева и контекста
    requirement: TEAM-02
    verification:
      - kind: other
        ref: git worktree list --porcelain
        status: pass
    human_judgment: false
completed: 2026-12-15
---

# Phase 1 Plan 01 — первая сборка

## Accomplishments

Кандидат показывает системное время при запуске. Обновление минуты относится к 01-02. Изолированная сборка проверена до интеграции. Сводка не означает разрешения на слияние.

## Task Commits

Исходный коммит всех ролей `77ab1ee710fcb2d02d6e2076f51ea1edd1db7e1f`. Оркестратор создал решение и global.json в `e0037e23429cd2914a0d39517616638ea190b3fd`.

| Роль | Ветка и итоговый SHA | Область |
|---|---|---|
| Logic | worktree-agent-fw01-logic · bc36056437db9186a2da63de5270ccc0d67ffabd | src/FloatingWatch.Core/ |
| WPF | worktree-agent-fw01-wpf · 802f9e881ad293d6ac4507b0e016f9fca104cc37 | src/FloatingWatch/ и упаковка OFL |
| Tests | worktree-agent-fw01-tests · 51770227e32ad80084a4b0a6701a892d36e3231e | tests/FloatingWatch.Tests/ · тест e69e7a8 и lock-файл |

Деревья находятся в `~/.codex/worktrees/fw01-{logic,wpf,tests}/FloatingWatch`, манифесты phase01.json лежат рядом с деревьями. Сверены git diff --name-only и списки манифестов. Для следующей волны брать снимки по SHA через git archive, включая файлы решения. Не сливать до трёх раздельных решений пользователя.

## Verification

Снимок `%LOCALAPPDATA%/Temp/FloatingWatch-77ab1ee/01-01b`. Windows build 26300. На первом снимке восстановлены пакеты из NuGet.org, на втором успешно выполнены следующие проверки.

- dotnet restore FloatingWatch.slnx --locked-mode --source https://api.nuget.org/v3/index.json
- dotnet build FloatingWatch.slnx --no-restore -warnaserror — 3 проекта, 0 ошибок и предупреждений.
- dotnet test --solution FloatingWatch.slnx --no-build --no-restore --output Detailed — OpensWithProviderTime, 1 из 1. Проверены 07:05 в UTC+03, пять видимых геометрий и pack URI.
- dotnet run --project src/FloatingWatch/FloatingWatch.csproj --no-build — окно открывается и отвечает.
- dotnet publish src/FloatingWatch/FloatingWatch.csproj -c Debug --no-build --no-restore --output publish — EXE запущен, 09:56 совпало с часами Windows. При 120 DPI окно 225 × 95 px. Снимок clock-dpi.png. Первый снимок без учёта DPI обрезался. Обе программы закрыты.

Источник ресурсов [google/fonts](https://github.com/google/fonts/tree/99c71a05dd6b9e1224bd42d3ecef52ad91f72f65/ofl/comforter). SHA256 TTF `2852DA85B2FBFD37CCD87387F3578A251CB9A8814FBAB22C4487F792936A2267`. OFL.txt в публикации и в оригинале `ABC9CC1C5D7DC6005EBFFB703055380AD7B39A159F690E16233D80F78262F82B` при CRLF.

## Deviations from Plan

Служба песочницы дочернего CLI не дала записать файлы. Повторный запуск npm CLI отклонил модель. Исполнители Desktop CLI вернули исходники в JSON, оркестратор проверил ответы, применил их в соответствующих деревьях и зафиксировал коммиты. Тест и реализация получены до совместной сборки, отдельный красный прогон не проводился. Упаковка лицензии вошла в первый коммит WPF.

После уточнения пользователя одновременно запускать максимум две роли. В успешной попытке Tests и WPF работали вместе, затем Logic. Для LangWatch 1.19.0 временно добавить к PATH каталог ~/AppData/Local/npm-cache/_npx/83d1f087463a305b/node_modules/.bin. При неоднозначности передавать --agent codex --session-id с идентификатором соответствующей сессии из журнала. Записи отложены в очередь, полнота учёта токенов не подтверждена.

## Next Phase Readiness

В 01-02 продолжить CLOCK-02. TEAM-01 окончательно проверить на чистой интегрированной сборке. Все три решения по ролям ожидаются.
