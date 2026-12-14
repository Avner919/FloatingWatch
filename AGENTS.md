<!-- >>> langwatch agent guidance begin >>> -->
<!-- Managed by 'langwatch'. Remove the marker pair to opt out. -->

LangWatch attributes this session's work and cost to the repository and branch it reports. When you start work in a different repository, branch or worktree (you cd into another checkout, run git checkout or git switch, or create a worktree), run `langwatch ingest context` from inside that directory. It prints one line, never interrupts the session, and is what attributes your work to the correct pull request.

<!-- <<< langwatch agent guidance end <<< -->

<!-- GSD:project-start source:PROJECT.md -->

## Project

**FloatingWatch**

FloatingWatch — цифровые часы для рабочего стола Windows 11. Пользователь видит время в прозрачном окне без рамки, перемещает его мышью и меняет оформление без перезапуска. Вторая цель проекта — на одной задаче измерить время и расход токенов при работе одного агента и команды.

**Core Value:** Часы всегда запускаются и показывают читаемое местное время там, где пользователь их оставил, если сохранённая позиция доступна.

### Constraints

- C# и WPF для Windows 11.
- Логика в src/FloatingWatch.Core/, интерфейс в src/FloatingWatch/, тесты в tests/FloatingWatch.Tests/, документация в docs/.
- Имя папки настроек WinWatch отличается от имени проекта FloatingWatch. Сохранить указанный путь.
- При начале работы в другой ветке или рабочем дереве выполнять langwatch ingest context из этого каталога. До замера проверить доступность команды и учёт токенов.

<!-- GSD:project-end -->

<!-- GSD:stack-start source:research/STACK.md -->

## Technology Stack

## Выбор платформы

Рекомендации ниже требуют проверки версий SDK и зависимостей при первой сборке. Согласованные [требования](.planning/REQUIREMENTS.md) имеют приоритет над исследованием.

## Проекты и зависимости

| Каталог | Выбор | Обоснование и проверка |
|---|---|---|
| `src/FloatingWatch.Core/` | `net11.0`, [TimeProvider](https://learn.microsoft.com/en-us/dotnet/api/system.timeprovider.getlocalnow), [System.Text.Json](https://learn.microsoft.com/en-us/dotnet/standard/serialization/system-text-json/overview) | Передавать источник времени в логику. Проверять полночь и полдень без ожидания. Для одного файла `%APPDATA%\WinWatch\settings.json` достаточно встроенного сериализатора. При повреждении файла возвращать проверенные значения по умолчанию. |
| `src/FloatingWatch/` | `net11.0-windows`, [UseWPF=true](https://learn.microsoft.com/en-us/dotnet/core/project-sdk/msbuild-props-desktop), `WinExe` | Для [прозрачного окна](https://learn.microsoft.com/en-us/dotnet/api/system.windows.window.allowstransparency) задать `WindowStyle=None`, `AllowsTransparency=True`, `Background=Transparent`. При каждом срабатывании [DispatcherTimer](https://learn.microsoft.com/en-us/dotnet/api/system.windows.threading.dispatchertimer) перечитывать местное время, чтобы задержки интерфейса не накапливались. |
| `tests/FloatingWatch.Tests/` | `net11.0-windows`, `UseWPF=true`, [MSTest.Sdk/4.5.3](https://www.nuget.org/packages/MSTest.Sdk/4.5.3) | Один проект для логики и окон. Для WPF есть встроенные [STATestMethod и STATestClass](https://learn.microsoft.com/en-us/dotnet/core/testing/unit-testing-mstest-writing-tests-controlling-execution). Для асинхронных операций включать `UseSTASynchronizationContext`. Файловые тесты выполнять во временном каталоге. |

## Шрифт и лицензия

Встроить Comforter вместе с лицензией и проверить на машине без установленного шрифта.

## Воспроизводимая проверка

Следовать [дорожной карте](.planning/ROADMAP.md). Сохранение размера оставить для двух независимых запусков. Запрет второго экземпляра реализовать после замеров.

<!-- GSD:stack-end -->

<!-- GSD:conventions-start source:CONVENTIONS.md -->

## Conventions

До начала реализации назначить Logic, WPF и Tests отдельные рабочие деревья, правила и контекст. Для каждого результата сохранить handoff и решение ревью до интеграции.
<!-- GSD:conventions-end -->

<!-- GSD:architecture-start source:ARCHITECTURE.md -->

## Architecture

См. [проект архитектуры](.planning/research/ARCHITECTURE.md). Форматирование и хранение настроек относятся к Core, работа с окнами и экранами — к WPF.
<!-- GSD:architecture-end -->

<!-- GSD:skills-start source:skills/ -->

## Project Skills

No project skills found. Add skills to any of: `.claude/skills/`, `.agents/skills/`, `.cursor/skills/`, `.github/skills/`, or `.codex/skills/` with a `SKILL.md` index file.
<!-- GSD:skills-end -->

<!-- GSD:workflow-start source:GSD defaults -->

## GSD Workflow Enforcement

Before using Edit, Write, or other file-changing tools, start work through a GSD command so planning artifacts and execution context stay in sync.

Use these entry points:
- `$gsd-fast` for a trivial task inline, with no subagents and no PLAN.md
- `$gsd-quick` for small fixes, doc updates, and ad-hoc tasks
- `$gsd-debug` for investigation and bug fixing
- `$gsd-execute-phase` for planned phase work

Do not make direct repo edits outside a GSD workflow unless the user explicitly asks to bypass it.
<!-- GSD:workflow-end -->

<!-- GSD:profile-start -->

## Developer Profile

> Profile not yet configured. Run `$gsd-profile-user` to generate your developer profile.
> This section is managed by `generate-claude-profile` -- do not edit manually.
<!-- GSD:profile-end -->
