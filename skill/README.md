# umbrella-lua

Скилл для Codex и Claude Code. Помогает создавать и отлаживать Lua-скрипты Umbrella для Dota 2. В комплекте есть шаблон с русским и английским меню, справочник API и утилита для проверки кода.

Версия исходников **2.1.1**

## Установка

Для версии из ветки `main` сначала [собери утилиту](#сборка-из-исходников). Для [готового релиза](#опубликованные-версии) распакуй архив нужной версии.

Скопируй папку `umbrella-lua` целиком в каталог своего агента. Если скилл уже установлен в другом месте, обнови существующую копию. Два выпуска с одним именем могут дать разные инструкции.

| Агент | Каталог | Как вызвать |
| --- | --- | --- |
| Codex | `%USERPROFILE%\.agents\skills\` | `$umbrella-lua` |
| Claude Code | `%USERPROFILE%\.claude\skills\` | `/umbrella-lua` |

Перезапусти агента. Утилита рассчитана на Windows 10 или 11 с .NET Framework 4.x. Для работы со скиллом отдельно устанавливать Lua и Python не нужно.

## Первый запуск

Попроси агента найти Umbrella и показать путь к `scripts`. Имя папки в `%APPDATA%` может меняться. Утилита узнаёт установку по папкам и игровым данным. Если найдётся несколько копий, укажи нужную через `--root`.

В PowerShell для стандартной установки Codex можно выполнить эти команды.

```powershell
$tool = Join-Path $env:USERPROFILE '.agents\skills\umbrella-lua\scripts\luatool.exe'
& $tool version
& $tool locate
& $tool doctor
```

Для поиска по API устанавливать игру не нужно. Например, `& $tool api search XHelpers.Timers:CreateTimer` покажет варианты вызова и положение каждого объявления в исходниках.

## Как устроен скилл

| Путь | Что там лежит |
| --- | --- |
| [SKILL.md](umbrella-lua/SKILL.md) | Краткая инструкция для агента. С неё начинается работа. |
| [references/guides](umbrella-lua/references/guides/) | [Команды](umbrella-lua/references/guides/luatool.md), [колбэки](umbrella-lua/references/guides/runtime.md), [меню](umbrella-lua/references/guides/menu.md), [перевод](umbrella-lua/references/guides/localization.md), [оформление](umbrella-lua/references/guides/style.md) и [игровые данные](umbrella-lua/references/guides/game-data.md) |
| [references/api](umbrella-lua/references/api/) | Основной Umbrella API v2, включая [виджеты](umbrella-lua/references/api/Menu.md) и [хранилище db](umbrella-lua/references/api/db.md) |
| [references/extended](umbrella-lua/references/extended/README.md) | Дополнения из [kq7v/Umbrella-API](https://github.com/kq7v/Umbrella-API/tree/b768e793e7038574dce91313f58283147c3fa3c8). Пять разделов с сигнатурами и ссылками на исходники |
| `scripts/luatool.exe` | Создание файлов, поиск, статическая проверка, перенос локализации и чтение журнала |

Имена из основного API не дублируются в дополнениях. Для каждого вызова поиск показывает источник. Присутствие расширения в конкретной сборке проверяй в игре.

## Как поставить задачу

- «Проверь скрипт и покажи ошибки со строками. Пока ничего не меняй».
- «Добавь таймер с переключателем на русском и английском. Сохрани положение панели между запусками».
- «После смены языка сбрасывается выбор в Combo. Сравни путь пункта с прошлой версией».

Шаблон использует qLocalization автора qfun (qfun_g9s). Бинды и выбор в меню запоминает Umbrella. Для собственных данных укажи `new FILE --storage team_clock` с постоянным ID. Команда `migrate` переносит локализацию. Значения из Config переносятся отдельно по [инструкции для db](umbrella-lua/references/api/db.md).

## Проверка и обновления

`check FILE --strict --explain` показывает строки с ошибками. При предупреждениях и пропущенных проверках он возвращает код 1. Перед изменением меню сохрани исходник для сравнения через `--against`.

Проверка кода выполняется локально. Команды `new`, `migrate` и текстовый `check` проверяют обновления на GitHub не чаще раза в сутки, а `version` при каждом вызове. Агент сообщает о новой версии и устанавливает её только по просьбе. Чтобы отключить проверку обновлений, задай `UMBRELLA_LUA_NO_UPDATE=1`.

## Сборка из исходников

Выполни команду в каталоге `skill`. Сборка создаст `umbrella-lua\scripts\luatool.exe` и запустит тесты во временной папке.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/build.ps1 -Strict
```

Готовые справочники уже входят в пакет. Для их сверки с локальной копией kq7v нужны Git и Python 3.9 или новее. Импортёр читает зафиксированную версию `HEAD`, не исполняет Lua и не обращается к сети. Укажи путь к нужной копии.

```powershell
python tools/import_api.py C:\path\to\Umbrella-API --check
```

Для обновления выполни ту же команду без `--check`. Проверь изменения сигнатур и совместимость с основной базой, обнови ссылку на версию источника и повтори строгую сборку.

## Опубликованные версии

<!-- releases:start -->
[Скачать umbrella-lua.zip](https://github.com/But3rflys/umbrella-work/releases/download/umbrella-lua-v2.1.1/umbrella-lua.zip) (`umbrella-lua-v2.1.1`, 2026-12-20)

| версия | дата | файл | загрузок |
| --- | --- | --- | --- |
| [`umbrella-lua-v2.1.1`](https://github.com/But3rflys/umbrella-work/releases/tag/umbrella-lua-v2.1.1) | 2026-12-20 | [umbrella-lua.zip](https://github.com/But3rflys/umbrella-work/releases/download/umbrella-lua-v2.1.1/umbrella-lua.zip) | 132 |
| [`umbrella-lua-v1.0.4`](https://github.com/But3rflys/umbrella-work/releases/tag/umbrella-lua-v1.0.4) | 2026-09-27 | [umbrella-lua.zip](https://github.com/But3rflys/umbrella-work/releases/download/umbrella-lua-v1.0.4/umbrella-lua.zip) | 360 |
| [`umbrella-lua-v1.0.3`](https://github.com/But3rflys/umbrella-work/releases/tag/umbrella-lua-v1.0.3) | 2026-09-24 | [umbrella-lua.zip](https://github.com/But3rflys/umbrella-work/releases/download/umbrella-lua-v1.0.3/umbrella-lua.zip) | 72 |
| [`umbrella-lua-v1.0.2`](https://github.com/But3rflys/umbrella-work/releases/tag/umbrella-lua-v1.0.2) | 2026-09-24 | [umbrella-lua.zip](https://github.com/But3rflys/umbrella-work/releases/download/umbrella-lua-v1.0.2/umbrella-lua.zip) | 5 |
| [`umbrella-lua-v1.0.1`](https://github.com/But3rflys/umbrella-work/releases/tag/umbrella-lua-v1.0.1) | 2026-09-23 | [umbrella-lua.zip](https://github.com/But3rflys/umbrella-work/releases/download/umbrella-lua-v1.0.1/umbrella-lua.zip) | 26 |
| [`umbrella-lua-v1.0.0`](https://github.com/But3rflys/umbrella-work/releases/tag/umbrella-lua-v1.0.0) | 2026-09-23 | [umbrella-lua.zip](https://github.com/But3rflys/umbrella-work/releases/download/umbrella-lua-v1.0.0/umbrella-lua.zip) | 11 |

[Все релизы](https://github.com/But3rflys/umbrella-work/releases?q=umbrella-lua&expanded=true)
<!-- releases:end -->

## English

For a checkout of `main`, [build the tool](#сборка-из-исходников) first. For a published release, unpack the ZIP. Copy the `umbrella-lua` folder into your agent's skills directory and restart it. Use `luatool locate` to find Umbrella and `doctor` to check the installation. Use `api search` to look up a function offline. Extended entries depend on the target build. Run `check FILE --strict --explain` before and after changes. Keep persistent script data in a dedicated `db` subtree. The agent tells you when a new release is available and installs it on request. Set `UMBRELLA_LUA_NO_UPDATE=1` to disable release checks.
