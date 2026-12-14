# Технологии FloatingWatch

14 декабря 2026 года · Windows 11 · Уверенность по всем разделам **MEDIUM**. Версии и API сверены с первоисточниками. Сборку, тесты и отображение шрифта ещё предстоит проверить на общей исходной версии.

## Выбор платформы

Рекомендуется **C# и WPF на .NET 11**. Локально обнаружены SDK 8.0.414 и 11.0.100, а также Windows Desktop Runtime 11.0.0. До сравнения установить [SDK 11.0.101](https://dotnet.microsoft.com/en-us/download/dotnet/11.0) с обновлением безопасности 11.0.1. Для измерения закрепить одну версию SDK в [global.json](https://learn.microsoft.com/en-us/dotnet/core/tools/global-json) через `sdk.version` и `rollForward = disable`.

По [календарю Microsoft](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core) поддержка .NET 8 завершилась 10 ноября 2026 года. .NET 10 LTS и .NET 11 STS поддерживаются до 14 ноября 2028 года. У .NET 10 здесь нет преимущества по сроку поддержки, а SDK 11 уже установлен. После эксперимента обновлять SDK вместе с исправлениями Windows. [Продлённая поддержка ветки SDK 11.0.1xx](https://learn.microsoft.com/en-us/dotnet/core/porting/versioning-sdk-msbuild-vs) распространяется только на Linux.

## Проекты и зависимости

| Каталог | Выбор | Обоснование и проверка |
|---|---|---|
| `src/FloatingWatch.Core/` | `net11.0`, [TimeProvider](https://learn.microsoft.com/en-us/dotnet/api/system.timeprovider.getlocalnow), [System.Text.Json](https://learn.microsoft.com/en-us/dotnet/standard/serialization/system-text-json/overview) | Передавать источник времени в логику. Проверять полночь и полдень без ожидания. Для одного файла `%APPDATA%\WinWatch\settings.json` достаточно встроенного сериализатора. При повреждении файла возвращать проверенные значения по умолчанию. |
| `src/FloatingWatch/` | `net11.0-windows`, [UseWPF=true](https://learn.microsoft.com/en-us/dotnet/core/project-sdk/msbuild-props-desktop), `WinExe` | Для [прозрачного окна](https://learn.microsoft.com/en-us/dotnet/api/system.windows.window.allowstransparency) задать `WindowStyle=None`, `AllowsTransparency=True`, `Background=Transparent`. При каждом срабатывании [DispatcherTimer](https://learn.microsoft.com/en-us/dotnet/api/system.windows.threading.dispatchertimer) перечитывать местное время, чтобы задержки интерфейса не накапливались. |
| `tests/FloatingWatch.Tests/` | `net11.0-windows`, `UseWPF=true`, [MSTest.Sdk/4.5.3](https://www.nuget.org/packages/MSTest.Sdk/4.5.3) | Один проект для логики и окон. Для WPF есть встроенные [STATestMethod и STATestClass](https://learn.microsoft.com/en-us/dotnet/core/testing/unit-testing-mstest-writing-tests-controlling-execution). Для асинхронных операций включать `UseSTASynchronizationContext`. Файловые тесты выполнять во временном каталоге. |

## Шрифт и лицензия

Включить [Comforter-Regular.ttf](https://raw.githubusercontent.com/google/fonts/main/ofl/comforter/METADATA.pb) как [ресурс WPF](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/advanced/packaging-fonts-with-applications) и указать семейство `./Fonts/#Comforter` при размещении в `Fonts/` относительно XAML. Вместе с каждой поставкой сохранять исходный [OFL.txt с уведомлением об авторских правах](https://raw.githubusercontent.com/google/fonts/main/ofl/comforter/OFL.txt). SIL OFL 1.1 разрешает такое распространение. На ПК без установленного Comforter проверить цифры, двоеточие и индикатор AM/PM в обеих темах.

## Воспроизводимая проверка

В общей версии задать `test.runner` равным `Microsoft.Testing.Platform` в `global.json`. Перед обоими запусками проверить [переопределение DOTNET_TEST_RUNNER](https://learn.microsoft.com/en-us/dotnet/core/testing/unit-testing-with-dotnet-test). Из корня решения выполнить одинаковые команды и сохранить вывод.

```powershell
dotnet --info
dotnet restore
dotnet build --no-restore
dotnet test --no-build
```

Фоновый процесс должен повторять сборку перед каждой проверкой изменённого кода, ограничивать число исправлений и учитывать все попытки. До начала замера проверить обнаружение тестов и учёт токенов через LangWatch. Восстановление размера оставить для сравниваемой задачи. После каждого запуска проверить размер окна при повторном открытии приложения.
