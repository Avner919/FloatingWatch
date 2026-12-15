# Logic · этап 1

**Статус — одобрено пользователем.** Оркестратор рекомендует принять указанный коммит. Слияние пока запрещено.

## Задание и версия

Для CLOCK-02 предоставить WPF текущее местное время в формате HH:mm без секунд. Переход на 12-часовой формат запланирован на этап 2.

- Основа — `77ab1ee710fcb2d02d6e2076f51ea1edd1db7e1f`.
- Ветка — `worktree-agent-fw01-logic`, дерево — `~/.codex/worktrees/fw01-logic/FloatingWatch`.
- Кандидат — `bc36056437db9186a2da63de5270ccc0d67ffabd`.
- Сессия Logic — `01a27877-e931-77f2-8838-c4b6322804ad`. Оркестратор проверил и записал ответ роли в её дерево. LangWatch принял привязку в очередь.

## Изменения и ревью

В src/FloatingWatch.Core/ добавлены только FloatingWatch.Core.csproj (net11.0) и ClockTime.cs. ClockTime принимает TimeProvider, отклоняет null и при каждом вызове ReadLocalTime() заново читает GetLocalNow(). InvariantCulture сохраняет двоеточие и ведущий ноль. Нет накопления интервалов, зависимости от WPF или записи настроек.

## Проверки 15 декабря 2026

Снимок `%LOCALAPPDATA%/Temp/FloatingWatch-77ab1ee/01-02a` получен через git archive. Решение `e0037e23429cd2914a0d39517616638ea190b3fd`, WPF `bed60bf4401b39447b852d308a5aa3b601219a31`, Tests `613121b61532d91304a6522f3b39ec0e984a0b88`. Эти другие роли проверяются и утверждаются отдельно.

| Команда | Результат |
|---|---|
| git cat-file -t bc36056437db9186a2da63de5270ccc0d67ffabd | commit |
| git diff --name-status 77ab1ee bc36056 | Два новых файла в Core, иных изменений нет |
| dotnet restore FloatingWatch.slnx --locked-mode --source https://api.nuget.org/v3/index.json | Восстановлены три проекта |
| dotnet build FloatingWatch.slnx --no-restore -warnaserror | Успех |
| dotnet test --solution FloatingWatch.slnx --no-build --no-restore --output Detailed | total 11, failed 0, succeeded 11, skipped 0 |

Шесть проверок Core охватывают локальное время UTC+03, 00:00, 12:00, 21:05, переходы через полночь и полдень, скачок времени. Пять проверок WPF включают стабильность ячеек и вызов обработчика возобновления. На машине с 120 DPI размер 225 × 95, отступы 30 px. Реальный сон Windows и масштаб 100% отдельно не проверены.

## Открытые вопросы

По Logic замечаний нет. Проверки окружения остаются в приёмке WPF.

## История решений

- 2026-12-15 · Оркестратор · Рекомендую принять bc36056437db9186a2da63de5270ccc0d67ffabd. Ожидается явное решение пользователя по этому SHA.
- 2026-12-15 · Пользователь · «Одобряю Logic bc36056437db9186a2da63de5270ccc0d67ffabd».
