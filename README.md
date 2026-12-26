# Расписной покер

ListPoker — электронный лист для очной партии на 3–6 игроков. Ведущий вводит заказы и взятки с клавиатуры. Приложение считает очки и места, хранит партии и статистику игроков, экспортирует таблицу в CSV и PNG. Правила описаны в [спецификации](specs/README.md).

## Запуск в Windows x64

Распакуйте архив целиком в отдельную папку и запустите `ListPokerApp.exe`. Оставьте библиотеки и папки ресурсов рядом с программой. В автономную сборку входят .NET и Windows App SDK. Запуск на чистой системе ещё предстоит проверить.

Начните новую игру, заполните имена по порядку рассадки и выберите первого раздающего. В таблице вводите числа, подтверждайте их клавишей Enter. Пробел переключает заказ в тёмную, F2 открывает правку закрытой раздачи, Ctrl+Z и Ctrl+Y отменяют и повторяют действие. [Полный список клавиш](specs/score-table.md#клавиши).

## Сборка и тесты

В Windows с .NET 10 SDK и инструментами сборки Windows запустите PowerShell в корне репозитория. Первая команда устанавливает недостающие рабочие нагрузки MAUI.

```powershell
dotnet workload restore ListPokerApp/ListPokerApp.csproj
dotnet build ListPoker.slnx
dotnet test ListPoker.slnx --no-build
dotnet run --project ListPokerApp/ListPokerApp.csproj -f net10.0-windows10.0.19041.0
```

Тесты логики можно запускать отдельно командой `dotnet test ListPoker.Core.Tests`.

Для автономной публикации без MSIX выполните

```powershell
dotnet publish ListPokerApp/ListPokerApp.csproj -f net10.0-windows10.0.19041.0 -c Release -r win-x64 --self-contained true -p:WindowsAppSDKSelfContained=true -o ListPokerApp/bin/Release/ListPoker-win-x64
```

После изменения иконки или заставки перед публикацией выполните `dotnet clean ListPoker.slnx -c Release`, чтобы MAUI заново создал изображения.

## Данные

В проверенной сборке Windows папка данных открывается через Win+R по пути `%LOCALAPPDATA%\User Name\ru.listpoker.app\Data`. Часть `User Name` — буквальное имя папки. Программа получает путь через `FileSystem.AppDataDirectory`.

- `games\<id>.json` — отдельный файл для каждой партии.
- `players.json` — справочник игроков.
- `settings.json` — окно, масштаб таблицы и фильтр статистики.
- `logs\` — журналы ошибок.

Принятые изменения записываются автоматически. Для резервной копии закройте программу и скопируйте папку данных целиком. Экспорт CSV и PNG предназначен для просмотра, восстановить игру из него нельзя.
