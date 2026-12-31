# Архитектура Luna 2.2.0

Настольное приложение Windows x64. C# компилируется штатным компилятором .NET Framework. WinForms создаёт окно, WebView2 отображает HTML, CSS и JavaScript. Для обычной сборки Node.js не нужен.

## Карта исходников

| Задача | Точка входа |
|---|---|
| Компиляция и зависимости | [Build.ps1](src/Build.ps1) проверяет SHA-256 PortableMC 5.0.6 и WebView2 SDK 1.0.4402.50 и встраивает ресурсы в EXE. |
| Начало работы | [Program.cs](src/native/Program.cs) контролирует один экземпляр, извлекает файлы и сверяет их с ресурсами. |
| Окно и команды | [Window.cs](src/native/Window.cs) и [Actions.cs](src/native/Actions.cs) обрабатывают запросы, диалоги, прогресс и отмену. |
| Данные | [Library.cs](src/native/Library.cs) управляет профилями и настройками. [Tools.cs](src/native/Tools.cs) копирует игровые папки, проверяет сборки и создаёт копии. |
| Запуск и версии | [Engine.cs](src/native/Engine.cs) вызывает PortableMC и обрабатывает события. [Versions.cs](src/native/Versions.cs) читает манифест Mojang и сведения о загрузчиках. |
| Контент | [Catalog.cs](src/native/Catalog.cs), [Content.cs](src/native/Content.cs), [Packs.cs](src/native/Packs.cs) отвечают за Modrinth, зависимости, проверку и импорт. |
| Внешние службы | [Avatar.cs](src/native/Avatar.cs) получает текстуры и коллекцию. [Integrations.cs](src/native/Integrations.cs) обслуживает Discord и ClickOnce. [ServerStatus.cs](src/native/ServerStatus.cs) проверяет сервер. |
| Интерфейс | [index.html](src/ui/index.html), [shell.js](src/ui/shell.js), [actions.js](src/ui/actions.js), [pages.js](src/ui/pages.js), [library.js](src/ui/library.js), [extras.js](src/ui/extras.js), [sky.js](src/ui/sky.js). |
| Профиль | [profile.js](src/ui/profile.js), [profile.css](src/ui/profile.css) и [Journal.cs](src/native/Journal.cs). Встроенные ресурсы извлекаются в web220. |

Установщик собирается через [BuildInstaller.ps1](src/BuildInstaller.ps1) и [Installer.wxs](src/Installer.wxs). WiX 3.14.1 загружается в локальный кеш и проверяется по SHA-256. Установка ограничена текущим пользователем. Каталог игровых данных отдельный.

## Контракты

WebView2 открывает внутренний адрес `https://luna.invalid/index.html` из локального каталога. Обмен идёт через `chrome.webview`. Поле `action` определяет команду, `serial` связывает ответ с запросом, `eventName` используется для уведомлений. Проверка источника и аргументов выполняется на стороне C#. Состояние библиотеки принадлежит нативной части. Долгие операции не должны мешать чтению и навигации.

Библиотека формата 1 содержит `library.json`, предыдущую запись `library.json.bak`, профили `instances/<id>`, общие файлы `runtime` и копии `backups`. По умолчанию используется `%LOCALAPPDATA%\LunaLauncher\Games`. Путь может быть изменён пользователем. Для переноса приложения не копируй данные входа и WebView. При изменении схемы сначала проверь открытие прежней библиотеки на одноразовых данных.

Journal.TrackPlay записывает только игровые сессии в luna-history.json. До 3000 записей, включая прежние события 2.1.0. Команда journal читает историю, clearStats сбрасывает статистику. Поле effect в library.json принадлежит сборке и по умолчанию равно auto. В localStorage WebView2 остаются громкость, пользовательские значки и недавние текстуры профиля. При переносе комплекта эти данные не копируются.

Запуск тестов описан в [DEVELOPMENT.md](src/DEVELOPMENT.md). [Tests.cs](src/tests/Tests.cs) проверяет логику, [Inspect.cs](src/tests/Inspect.cs) управляет изолированным окном. Оба файла исключены из обычной сборки.

[quick.js](src/ui/quick.js) и [quick.css](src/ui/quick.css) отвечают за быстрые действия. Необязательный словарь resume в настройках библиотеки связывает идентификатор сборки и последний мир или сервер. При запуске цель проверяется заново. Поле не входит в метаданные профиля в ZIP. [Releases.cs](src/native/Releases.cs) запрашивает последний выпуск фиксированного репозитория GitHub и принимает только стабильный тег vX.Y.Z. Открываются только заданные страницы репозитория.
