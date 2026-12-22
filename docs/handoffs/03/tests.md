# Tests · этап 3 — план 03-04

**Статус — одобрено пользователем.**

## Задание и версия

Кандидат `60c5c00af5f67ff6eeafc33d35047e287e6e665a`. Ветка `worktree-agent-fw03-tests`, дерево `C:\Users\User\.codex\worktrees\fw03-tests\FloatingWatch`, база `793f77c84e108fbbeea73644317e393253221b33`. В область входят только `SettingsStoreTests.cs`, `SettingsWindowTests.cs`, `WindowPlacementTests.cs` и новый `SettingsProcessTests.cs`.

## Снимок и архивы

Чистый снимок 03-04-c: `C:\Users\User\AppData\Local\Temp\FloatingWatch-793f77c\03-04-c`

Точный exe: `C:\Users\User\AppData\Local\Temp\FloatingWatch-793f77c\03-04-c\publish\FloatingWatch.exe`

```text
base 793f77c84e108fbbeea73644317e393253221b33 20941F4F283AFA6E41FB50D58416FBD6D05885BEC2D39891A843729108554EFC
tests 60c5c00af5f67ff6eeafc33d35047e287e6e665a 87ECA4DAD44E99076B0DE7DF6F9019A38497B62273164DBB539338949A79818C
logic 3b87b17a7346fcd85e98f821a43b86608a3c7e2b 94EB0581E1A0D3CE0B0FE60CBCA44CE0A07C1E30D15E7B310E800322413D7907
wpf 3d3c6953411b1ef281485dcdd81805558c3e37db 532B4F4037B5317F978724781933825118AEA0CA483F58AC62E6FB9D2049DC45
```

## Что добавлено

`BuiltClockStartsAndRepairsSettingsInChildProfile` находит `FloatingWatch.exe` командной Debug-сборки относительно корня снимка с `FloatingWatch.slnx`. Для каждого из трёх входов создаётся отдельный временный каталог и в нём отдельный `profile`, который передаётся только дочернему `ProcessStartInfo.Environment["APPDATA"]`. Путь проверяется как абсолютный и отличный от профиля пользователя.

- отсутствующий файл — создаются стандартные Light, 100, `24-hour`, Always on top = true и полная фактическая привязка;
- оборванный JSON — документ восстановлен с теми же стандартными значениями;
- объект с корректными Dark, `12-hour`, false, неправильной непрозрачностью 33 и посторонними `size`, `width`, `height`, `preset` — сохранены корректные поля, непрозрачность стала 35, посторонние ключи удалены.

Для каждого входа тест с конечным таймаутом находит по PID оба видимых HWND, проверяет владельца и совпадение физических прямоугольников, читает JSON, сверяет точные списки ключей верхнего уровня и `placement`, закрывает процесс через `CloseMainWindow()`, ждёт код выхода 0 и убеждается, что после закрытия файл не переписан. Проверяется, что в выделенном каталоге есть только `profile\WinWatch\settings.json` и неизменный sentinel, то есть нет резервной копии, временного файла или записи вне изолированного профиля. В `finally` завершается только запущенный тестом процесс, а удаляется только созданный им временный каталог. Класс помечен `[DoNotParallelize]`; в сборке уже действует общий `[assembly: DoNotParallelize]` для STA UI-тестов.

## Команды и результаты

```powershell
dotnet --version
dotnet restore FloatingWatch.slnx --locked-mode --source https://api.nuget.org/v3/index.json
dotnet build FloatingWatch.slnx --no-restore -warnaserror
dotnet test --solution FloatingWatch.slnx --no-build --no-restore --output Detailed
dotnet publish src/FloatingWatch/FloatingWatch.csproj -c Debug --no-build --no-restore --output publish
```

SDK 11.0.100. Locked restore без ошибок и без NU1903/NU1904. Сборка: 0 предупреждений, 0 ошибок. Тесты: total 109, succeeded 109, failed 0, skipped 0, duration 29,182 с. `BuiltClockStartsAndRepairsSettingsInChildProfile` прошёл за 5,263 с. Повторно прошли все геометрические тесты: `ReleasedDragPersistsClampedPlacement`, `RestoresPlacementUsingNearestEdges`, `RestoredPlacementFitsSmallerWorkAreaProportionally`, `SelectsNearestWorkAreaByDistanceThenPrimaryAndStableIdentity`, `MissingStartupMonitorIsReplacedImmediately`, `AppliesMonitorRemovalWhileSettingsOpen` (обе строки), `NestedDisplayUpdateUsesLatestMonitorWithoutDuplicateWrite`, `PreservesRelativeGrabPointAcrossDpi` (1→2 и 2→1). SHA-256 `OFL.txt` в исходниках, `bin` и `publish` совпал: `ABC9CC1C5D7DC6005EBFFB703055380AD7B39A159F690E16233D80F78262F82B`.

## Интерактивный запуск снимка 03-04-c

Все действия выполнялись на exe из снимка с отдельным `APPDATA`; системный профиль не использовался. Фактические экраны те же, что в одобренном [handoff WPF](wpf.md): два экрана по 120 DPI (125%), основной 2560 × 1440 при (0, 0), второй 1920 × 1200 при (2560, 182).

- Через контекстное меню и UI Automation открыт Settings, установлены Dark, 35%, `12-hour`, Always on top = false и размер 270 × 114. Изменения применились сразу; часы и окно ввода совпали: (2222, 30)–(2560, 172), 338 × 142 px. Закрытие кнопкой `Close` записало Dark, 35, `12-hour`, false и привязку Right/Top 0/24 DIP (anchor 2560, 30). Затем обычный drag с пересечением границы мониторов: во время движения файл не менялся, после отпускания часы оказались целиком в рабочей области второго экрана, (2900, 1180)–(3238, 1322), и записалась привязка Left/Bottom 272/0 DIP. Выбор `Exit` в контекстном меню завершил процесс, файл не переписался.
- Повторный запуск с тем же профилем открыл часы на втором экране: (2900, 1227)–(3125, 1322), 225 × 95 px = 180 × 76 DIP; Topmost снят. Открытый Settings показал восстановленные Dark, 35, `12-hour`, Off и размер 180 × 76; закрытие системным `WindowPattern.Close` (путь ×) оставило процесс живым и позицию без изменений.
- Сбой записи проверен на отдельном профиле. После Dark и 55% файл был открыт для чтения без разрешения замены; закрытие Settings оставило на диске Light/100, процесс продолжил работу. Повторно открытый Settings показал выбранные Dark/55 и предупреждение «Settings couldn’t be saved. Changes are kept for this session.». После освобождения файла повторное закрытие Settings записало Dark/55; следующий открытый Settings показал Dark/55 без предупреждения.

Цвета и непрозрачность цифр визуально не оценивались; проверены состояния элементов Settings, Topmost по стилю окна и содержимое JSON. Ручные сценарии из [handoff WPF](wpf.md), включая живое отключение монитора и масштабы, отличные от 125%, остаются на проверку пользователя.

## История решений

- 2026-12-22 11:09 +03:00 · Оркестратор · Автоматические проверки, интерактивный запуск и сбой записи прошли на 03-04-c. Рекомендую принять `60c5c00af5f67ff6eeafc33d35047e287e6e665a`; ожидается отдельное явное решение пользователя.
- 2026-12-22 12:21 +03:00 · Пользователь · «Одобряю Tests 60c5c00af5f67ff6eeafc33d35047e287e6e665a». Вопрос закрыт.

## Интеграция в main

До слияний сверены полные SHA, чистые деревья и SHA-256 архивов из снимка 03-04-c. Все три роли интегрированы по своим манифестам через `worktree.cleanup-wave`: Logic — `b54f33f`, WPF — `79bda04`, Tests — `4a2ebd3`. Итоговый HEAD: `4a2ebd364a5a5c9aabd62d41565c92c9bf83017c`. Все три временных worktree удалены этим же адаптером.

Одобренные решения: Logic `3b87b17a7346fcd85e98f821a43b86608a3c7e2b`, WPF `3d3c6953411b1ef281485dcdd81805558c3e37db`, Tests `60c5c00af5f67ff6eeafc33d35047e287e6e665a`. Для каждой роли `git merge-base --is-ancestor <approvedSha> HEAD` и `git diff --exit-code <approvedSha> HEAD -- <rolePaths>` вернули 0; в истории целевой ветки присутствуют все три SHA, а файлы совпадают с принятыми кандидатами.

## Чистая проверка 04-main

Архив итогового HEAD: `C:\Users\User\AppData\Local\Temp\FloatingWatch-793f77c\04-main-4a2ebd364a5a5c9aabd62d41565c92c9bf83017c.zip`, SHA-256 `DBE69701C8A8B1B8E3B648CEF01EDBD4426264B1AAF6E5AD527F1214245205BB`. Он распакован в пустой каталог `C:\Users\User\AppData\Local\Temp\FloatingWatch-793f77c\04-main`, где повторены `dotnet --version` (11.0.100), locked restore, сборка с `-warnaserror`, полный тест и Debug publish.

Результат: restore без NU1903/NU1904, сборка 0 предупреждений и 0 ошибок, total 109, succeeded 109, failed 0, skipped 0, duration 31,163 с. SHA-256 `OFL.txt` в исходниках, `bin` и `publish` совпал: `ABC9CC1C5D7DC6005EBFFB703055380AD7B39A159F690E16233D80F78262F82B`.

Интерактивная проверка собранного exe из 04-main с новым изолированным `APPDATA` (`profile-final`):

```text
FINAL_START theme=Light opacity=100 format=24-hour topmost=True
FINAL_CHANGED theme=Dark opacity=35 format=12-hour (09:05) topmost=Off size=270 × 114
FINAL_SAVED theme=Dark opacity=35 format=12-hour topmost=False edge=Right/Top offsets=0/24 anchor=2560,30
FINAL_EXIT code=0 fileUnchanged=True
FINAL_RESTART rect=2335,30-2560,125 size=225x95 fileUnchanged=True
FINAL_RESTORED theme=Dark opacity=35 format=12-hour (09:05) topmost=Off size=180 × 76
```

Это повторяет смену параметров через Settings, сохранение при `Close`, выход через `Exit`, повторный запуск с восстановлением четырёх параметров и позиции, сброс размера к 180 × 76 DIP при 125% и отсутствие перезаписи файла при чистом выходе и запуске. Системный профиль не затрагивался.
