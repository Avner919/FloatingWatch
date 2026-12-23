---
phase: 02-nastroyka-chasov-na-ekrane
plan: "02"
subsystem: ui
completed: 2026-12-15
---
# 02-02 · Тема и непрозрачность

1. **Tests** — 4f7ad93, STA-проверки выбора темы и прозрачности при открытом диалоге.
2. **WPF** — c345ccd, переключение кистей, общий слой ClockGlyphs, процент с шагом 5 пунктов и сохранение значений во время сеанса.

Обе задачи проверены вместе. На чистом снимке сборка без предупреждений, 44 из 44 тестов. Отдельный красный прогон не проводился. Logic остался без изменений.

Снимок `%LOCALAPPDATA%/Temp/FloatingWatch-4bb4f0c/02-green`. Для каждого архива `<роль>-<SHA>.zip` приведены SHA коммита и SHA-256 файла.

```text
base 4bb4f0c04a396146e56cd309bc0b8fd8795d4fbf FE72128413555EC12052FDF63211F5D0A1D37D78AB91562E500C6D0E6AA3D85E
tests 4f7ad93792edac28eb2784e2590882283d31d53e FD354E87E8897B439C831F50807BB879A26248A235A061C1094E6F3F3DD766BA
logic e066cc0f6bfeffd3645d37ff524c2e0925e420c5 0878ADDF89E52E8E9D13427674CA92840B6E4B88F0239D61719EDBA1499AE4D8
wpf c345ccd6741c963f01e0cc0287c5c41e77241e6f 9F9C85DBB826AF5C850B2E3730EB6A49B74FD95F834CD5726CD4DDEF867651CD
```
