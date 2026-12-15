# Tests · этап 1

**Статус — одобрено пользователем.**

## Задание и версия

Проверить часы, расположение и жизненный цикл окон. Ветка worktree-agent-fw01-tests в ~/.codex/worktrees/fw01-tests/FloatingWatch от 77ab1ee710fcb2d02d6e2076f51ea1edd1db7e1f. Финальная сессия Tests — 01a2788c-79b4-7833-ab72-1df0fbe2aba4.

Снимок %LOCALAPPDATA%/Temp/FloatingWatch-77ab1ee/01-04a собран через git archive без bin и obj.

- Tests — d3bb9080fbaef0ec6eee685934365c9b2d04676e
- WPF — c0a9d85348b40182eb57695d8e128ee327ad33a1
- Logic — bc36056437db9186a2da63de5270ccc0d67ffabd
- Решение и SDK — e0037e23429cd2914a0d39517616638ea190b3fd

## Изменения и ревью

Семь файлов в tests/FloatingWatch.Tests/ включают проект, закреплённые версии зависимостей и пять групп тестов. Проверяются локальное время, начертание и стабильность цифр, границы экрана, модальный диалог и ресурсы приложения. При ревью до коммита оркестратор исправил ошибку в направлении связи HWND. GetWindow(clock, GW_OWNER) возвращает окно ввода. Проверки через Close и Exit подтверждают уничтожение обоих HWND.

## Проверки 15 декабря 2026

```powershell
dotnet --version
dotnet restore FloatingWatch.slnx --locked-mode --source https://api.nuget.org/v3/index.json
dotnet build FloatingWatch.slnx --no-restore -warnaserror
dotnet test --solution FloatingWatch.slnx --no-build --no-restore --output Detailed
dotnet publish src/FloatingWatch/FloatingWatch.csproj -c Debug --no-build --no-restore --output publish
& ./publish/FloatingWatch.exe
```

SDK 11.0.100. Восстановлены три проекта. Сборка без предупреждений и ошибок. Прошёл 41 тест, без пропусков, включая три ReleaseReadinessTests. Поток Comforter прочитан. SHA-256 исходного OFL.txt, копии в bin и публикации совпал — ABC9CC1C5D7DC6005EBFFB703055380AD7B39A159F690E16233D80F78262F82B. Приложение запустилось на рабочем столе при 125%, границы и попадание в прозрачный угол подтверждены.

## Открытые вопросы

Замечаний к тестам после исправления нет. Физические мониторы и сон Windows не моделировались полностью, см. [WPF](wpf.md).

## История решений

- 2026-12-15 · Оркестратор · Рекомендую принять d3bb9080fbaef0ec6eee685934365c9b2d04676e.
- 2026-12-15 · Пользователь · «Одобряю Tests d3bb9080fbaef0ec6eee685934365c9b2d04676e».

## Интеграция в main

Перед слияниями сверены полные SHA в истории решений, HEAD каждого дерева и список файлов его манифеста. GSD cleanup-wave объединил Logic (80790a2), WPF (8437883) и Tests (1cf347da1b09dd8ed0142d4e7e1ef9cf27c911da). При очистке WPF адаптер сообщил worktree_remove_failed. В git worktree list после завершения остался только main, локальная ветка WPF сохранена.

Для каждого одобренного SHA прошли git merge-base --is-ancestor и git diff по файлам роли без отличий. Из git archive коммита 1cf347d создан новый каталог 01-04-main. Повторены все команды раздела проверок. Восстановлены три проекта, 0 предупреждений, 0 ошибок, 41 из 41 тестов, 0 пропусков. Контрольная сумма лицензии совпала. Опубликованные часы запустились с правильными границами при 125%, прозрачный угол доступен для ввода.
