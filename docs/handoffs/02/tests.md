# Tests · этап 2

**Статус — одобрено пользователем.**

## Задание и версия

Проверить CLOCK-03, LIVE-01–04 и повторяемость запуска без сохранения параметров. Ветка worktree-agent-fw02-tests, дерево ~/.codex/worktrees/fw02-tests/FloatingWatch, кандидат f4dd66b6594900ad69e5bd7647af42bf5b3cbd87. Финальная сессия 01a27ada-9374-79f2-b366-d1d180bcad70. LangWatch поставил привязку в очередь. Исполнители вернули правки, оркестратор проверил и зафиксировал их в дереве Tests.

Снимок %LOCALAPPDATA%/Temp/FloatingWatch-4bb4f0c/04-a. Архивы <роль>-<SHA>.zip созданы через git archive. Ниже роль, коммит и SHA-256 архива.

```text
base 4bb4f0c04a396146e56cd309bc0b8fd8795d4fbf FE72128413555EC12052FDF63211F5D0A1D37D78AB91562E500C6D0E6AA3D85E
tests f4dd66b6594900ad69e5bd7647af42bf5b3cbd87 11E49610662471A54E78C9CC375516A94C4D35498D6DC0AB1301CE3C6A4C7217
logic e066cc0f6bfeffd3645d37ff524c2e0925e420c5 0878ADDF89E52E8E9D13427674CA92840B6E4B88F0239D61719EDBA1499AE4D8
wpf af99145f8915682df0b78ebda20ee34498ea760c E553FACC5C333AAC6224634152C7DC85E0E6F4DD7DE7DA736BCEA2C29952B2E3
```

## Изменения и ревью

git cat-file подтвердил commit. Diff от базы ограничен четырьмя файлами в tests/FloatingWatch.Tests/. SettingsWindowTests открывает модальный диалог и проверяет пять настроек, смену минуты, состояния обоих HWND и возврат управления. ClockTimeTests проверяет три пары форматов для UTC+03. ClockWindowTests проверяет сохранение оформления при OnResume. WindowPlacementTests покрывает восемь комбинаций размера и рабочей области при масштабе 100% и 200%, включая отрицательные координаты и резерв места для настроек.

## Команды и результаты

```powershell
dotnet --version
dotnet restore FloatingWatch.slnx --locked-mode --source https://api.nuget.org/v3/index.json
dotnet build FloatingWatch.slnx --no-restore -warnaserror
dotnet test --solution FloatingWatch.slnx --no-build --no-restore --output Detailed
dotnet publish src/FloatingWatch/FloatingWatch.csproj -c Debug --no-build --no-restore --output publish
& ./publish/FloatingWatch.exe
```

SDK 11.0.100. Сборка без предупреждений и ошибок. Фрагмент tests.log

```text
passed OnResumeKeepsActiveClockPresentation (41ms)
passed ComforterResourceIsReadableFromApplicationAssembly (2ms)
total: 58
failed: 0
succeeded: 58
skipped: 0
```

SHA-256 OFL.txt в исходниках, bin и publish совпадает — ABC9CC1C5D7DC6005EBFFB703055380AD7B39A159F690E16233D80F78262F82B.

## Проверка двух процессов

Первичный поиск диалога в дереве UI Automation не обнаружил Settings. После ожидания HWND по PID скрипт check-ui.ps1 в каталоге снимка выполнил сценарий на той же сборке. Он открыл меню через окно ввода, изменил все пять контролов, сверил оба флага Topmost, закрыл окно и выбрал Exit. Второй процесс показал исходные значения. Состояние файла настроек проверено до и после.

```text
Light|100|180 × 76|On|24-hour (21:05)
Dark|35|270 × 114|Off|12-hour (09:05)
Exit 0
Light|100|180 × 76|On|24-hour (21:05)
Exit 0
settings.json unchanged
```

## Открытые вопросы

Замечаний по Tests нет. Ручной перенос между физическими мониторами и озвучивание Narrator не подтверждены оркестратором. См. [WPF](wpf.md).

## История решений

- 2026-12-15 21:03 +03:00 · Оркестратор · Рекомендую принять f4dd66b6594900ad69e5bd7647af42bf5b3cbd87. Запрошено решение пользователя перед интеграцией.
- 2026-12-15 21:04 +03:00 · Пользователь · «Одобряю Tests f4dd66b6594900ad69e5bd7647af42bf5b3cbd87».

## Повторная проверка в main

После одобрения Tests в 28368a7 выполнены три слияния через GSD cleanup-wave. Logic — ee26c35, WPF — 53183fe, Tests — 17d51b71c85e18bb2f59086ca6a1e07c3f8671d8. Сверены SHA из handoff, HEAD каждого дерева, контрольные суммы архивов и область манифеста. Для каждой роли git merge-base --is-ancestor и git diff --exit-code по её файлам прошли. Три дерева завершены штатно.

Архив %LOCALAPPDATA%/Temp/FloatingWatch-4bb4f0c/04-main/main.zip имеет SHA-256 1E0A21A044FAF192C793E011A8969CDCAB6A09B70B469BF4BB946CA7E29374CA. На чистом снимке повторены все команды выше с SDK 11.0.100. Получены 0 предупреждений, 0 ошибок, 58 из 58 тестов без пропусков. Контрольная сумма OFL совпала. Скрипт из 04-a повторил сценарий на публикации 04-main. Все пять настроек изменены, новый процесс открыл исходные значения, оба завершились через Exit с кодом 0. settings.json не изменился.
